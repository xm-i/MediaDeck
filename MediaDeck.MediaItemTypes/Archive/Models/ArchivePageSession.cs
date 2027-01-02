using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// アーカイブの初回オープン結果（ページ一覧と 1 ページ目のバイト列）を表します。
/// </summary>
/// <param name="Pages">自然順で並んだ画像エントリ名の一覧。</param>
/// <param name="FirstPageBytes">1 ページ目のバイト列（画像が 0 件の場合と、1 ページ目を読めなかった場合は null）。</param>
public sealed record ArchiveOpenResult(IReadOnlyList<string> Pages, byte[]? FirstPageBytes);

/// <summary>
/// 詳細ビューアでアーカイブを閲覧する間のリーダー一時保持・LRU キャッシュ・排他アクセスを管理するセッション。
/// ページ一覧取得と 1 ページ目読み込みを 1 回のアーカイブオープンで行い、閲覧中はリーダーを再利用してページめくりを高速化します。
/// </summary>
public sealed class ArchivePageSession : IDisposable {
	private readonly string _filePath;
	private readonly Func<string, bool> _isImageEntry;
	private readonly Func<string, ArchiveFileReader> _readerFactory;
	private readonly ArchivePageCache _cache;
	private readonly SemaphoreSlim _gate = new(1, 1);
	private readonly SemaphoreSlim _conversionGate = new(1, 1);
	private ArchiveFileReader? _reader;
	private List<string>? _pages;
	private int _disposed;

	/// <summary>
	/// <see cref="ArchivePageSession"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filePath">アーカイブファイルのパス。</param>
	/// <param name="isImageEntry">エントリ名が画像ページ対象かどうかを判定する述語。</param>
	/// <param name="readerFactory">アーカイブリーダーを生成するファクトリ（省略時は <see cref="ArchiveFileReader.Open"/>）。</param>
	/// <param name="maxCachedPages">LRU キャッシュの最大ページ数。</param>
	/// <param name="maxCachedBytes">LRU キャッシュの最大合計バイト数。</param>
	public ArchivePageSession(
		string filePath,
		Func<string, bool> isImageEntry,
		Func<string, ArchiveFileReader>? readerFactory = null,
		int maxCachedPages = ArchivePageCache.DefaultMaxEntries,
		long maxCachedBytes = ArchivePageCache.DefaultMaxTotalBytes) {
		ArgumentException.ThrowIfNullOrEmpty(filePath);
		ArgumentNullException.ThrowIfNull(isImageEntry);

		this._filePath = filePath;
		this._isImageEntry = isImageEntry;
		this._readerFactory = readerFactory ?? ArchiveFileReader.Open;
		this._cache = new ArchivePageCache(maxCachedPages, maxCachedBytes);
	}

	/// <summary>
	/// 対象のアーカイブファイルパスを取得します。
	/// </summary>
	public string FilePath {
		get {
			return this._filePath;
		}
	}

	/// <summary>
	/// 現在アーカイブリーダーを開いた状態で保持しているかどうかを取得します。
	/// </summary>
	public bool IsReaderOpen {
		get {
			return Volatile.Read(ref this._reader) != null;
		}
	}

	/// <summary>
	/// 画像ページの一覧を取得します。ページの中身は読まないため、壊れたページがあっても取得できます。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ページ（画像エントリ）の一覧。</returns>
	public Task<IReadOnlyList<string>> GetPagesAsync(CancellationToken cancellationToken = default) {
		ObjectDisposedException.ThrowIf(Volatile.Read(ref this._disposed) != 0, this);

		if (Volatile.Read(ref this._pages) is { } knownPages) {
			return Task.FromResult<IReadOnlyList<string>>(knownPages);
		}

		return Task.Run<IReadOnlyList<string>>(async () => {
			await this._gate.WaitAsync(cancellationToken).ConfigureAwait(false);
			try {
				ObjectDisposedException.ThrowIf(Volatile.Read(ref this._disposed) != 0, this);
				return this.GetPagesCore();
			} finally {
				this.CleanupIfDisposedCore();
				this._gate.Release();
			}
		}, cancellationToken);
	}

	/// <summary>
	/// 1 回のアーカイブオープンで画像ページ一覧と 1 ページ目のバイト列をまとめて取得します。
	/// 1 ページ目だけが壊れているときも、ほかのページを読めるように一覧は返します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ページ一覧と 1 ページ目のバイト列。</returns>
	public Task<ArchiveOpenResult> OpenAndReadFirstPageAsync(CancellationToken cancellationToken = default) {
		ObjectDisposedException.ThrowIf(Volatile.Read(ref this._disposed) != 0, this);

		return Task.Run(async () => {
			await this._gate.WaitAsync(cancellationToken).ConfigureAwait(false);
			try {
				ObjectDisposedException.ThrowIf(Volatile.Read(ref this._disposed) != 0, this);

				var pages = this.GetPagesCore();
				if (pages.Count == 0) {
					return new ArchiveOpenResult(pages, null);
				}

				if (this._cache.TryGet(0, out var cached)) {
					return new ArchiveOpenResult(pages, cached);
				}

				try {
					var reader = this.EnsureReaderOpen();
					var firstBytes = await ReadEntryBytesAsync(reader, pages[0], cancellationToken).ConfigureAwait(false);
					this._cache.Set(0, firstBytes);
					return new ArchiveOpenResult(pages, firstBytes);
				} catch (Exception ex) when (ex is not OperationCanceledException) {
					this.CloseReaderCore();
					return new ArchiveOpenResult(pages, null);
				}
			} finally {
				this.CleanupIfDisposedCore();
				this._gate.Release();
			}
		}, cancellationToken);
	}

	/// <summary>
	/// 指定されたページ番号の画像バイト列を取得します。キャッシュにヒットした場合はリーダーを開かずに即座に返却します。
	/// </summary>
	/// <param name="pageIndex">ページ番号（0 始まり）。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ページ画像のバイト列。</returns>
	public Task<byte[]> ReadPageAsync(int pageIndex, CancellationToken cancellationToken = default) {
		ObjectDisposedException.ThrowIf(Volatile.Read(ref this._disposed) != 0, this);

		if (this._cache.TryGet(pageIndex, out var fastCached)) {
			return Task.FromResult(fastCached);
		}

		return Task.Run(async () => {
			await this._gate.WaitAsync(cancellationToken).ConfigureAwait(false);
			try {
				ObjectDisposedException.ThrowIf(Volatile.Read(ref this._disposed) != 0, this);

				if (this._cache.TryGet(pageIndex, out var cached)) {
					return cached;
				}

				var pages = this.GetPagesCore();
				if ((uint)pageIndex >= (uint)pages.Count) {
					throw new ArgumentOutOfRangeException(nameof(pageIndex));
				}

				try {
					var reader = this.EnsureReaderOpen();
					var bytes = await ReadEntryBytesAsync(reader, pages[pageIndex], cancellationToken).ConfigureAwait(false);
					this._cache.Set(pageIndex, bytes);
					return bytes;
				} catch (Exception ex) when (ex is not OperationCanceledException) {
					this.CloseReaderCore();
					throw;
				}
			} finally {
				this.CleanupIfDisposedCore();
				this._gate.Release();
			}
		}, cancellationToken);
	}

	/// <summary>
	/// 画面にそのまま表示できなかったページを JPEG に変換します。結果はキャッシュの元の内容と置き換え、次に読んだときに変換し直さないようにします。
	/// </summary>
	/// <param name="pageIndex">ページ番号（0 始まり）。</param>
	/// <param name="bytes"><see cref="ReadPageAsync"/> で読んだページの内容。</param>
	/// <param name="cancellationToken">キャンセルトークン。順番を待っている間のみ有効で、始まった変換は続けます。</param>
	/// <returns>JPEG に変換したページの内容。</returns>
	public async Task<byte[]> ConvertPageToJpegAsync(int pageIndex, byte[] bytes, CancellationToken cancellationToken = default) {
		var entryName = (await this.GetPagesAsync(cancellationToken).ConfigureAwait(false))[pageIndex];
		// 続けてめくったときに変換が重ならないように 1 ページずつ変換し、通り過ぎたページは変換しない
		await this._conversionGate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try {
			var jpeg = await Task.Run(() => DisplayableJpegConverter.Convert(bytes, entryName), cancellationToken).ConfigureAwait(false);
			if (Volatile.Read(ref this._disposed) == 0) {
				this._cache.Set(pageIndex, jpeg, isConverted: true);
			}
			return jpeg;
		} finally {
			this._conversionGate.Release();
		}
	}

	/// <summary>
	/// 指定されたページの情報（ファイル名・大きさ・メタデータ）を読み取ります。表示用に JPEG へ変換したページでも、アーカイブに入っている元の画像から読み取ります。
	/// </summary>
	/// <param name="pageIndex">ページ番号（0 始まり）。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ページの情報。</returns>
	public Task<PreviewPageInfo> ReadPageInfoAsync(int pageIndex, CancellationToken cancellationToken = default) {
		ObjectDisposedException.ThrowIf(Volatile.Read(ref this._disposed) != 0, this);

		return Task.Run(async () => {
			var pages = await this.GetPagesAsync(cancellationToken).ConfigureAwait(false);
			ArgumentOutOfRangeException.ThrowIfNegative(pageIndex);
			ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pageIndex, pages.Count);
			var content = await this.ReadOriginalPageAsync(pageIndex, pages[pageIndex], cancellationToken).ConfigureAwait(false);
			cancellationToken.ThrowIfCancellationRequested();
			return ArchivePageInfoReader.Read(pages[pageIndex], content);
		}, cancellationToken);
	}

	/// <summary>
	/// 指定されたページ番号の画像バイト列をバックグラウンドで先読みしてキャッシュへ格納します。
	/// </summary>
	/// <param name="pageIndex">ページ番号（0 始まり）。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	public Task PrefetchPageAsync(int pageIndex, CancellationToken cancellationToken = default) {
		if (Volatile.Read(ref this._disposed) != 0
			|| pageIndex < 0
			|| (this._pages is { } knownPages && pageIndex >= knownPages.Count)
			|| this._cache.Contains(pageIndex)) {
			return Task.CompletedTask;
		}

		return Task.Run(async () => {
			await this._gate.WaitAsync(cancellationToken).ConfigureAwait(false);
			try {
				if (Volatile.Read(ref this._disposed) != 0 || cancellationToken.IsCancellationRequested) {
					return;
				}

				if (this._cache.Contains(pageIndex)) {
					return;
				}

				var pages = this.GetPagesCore();
				if ((uint)pageIndex >= (uint)pages.Count) {
					return;
				}

				try {
					var reader = this.EnsureReaderOpen();
					var bytes = await ReadEntryBytesAsync(reader, pages[pageIndex], cancellationToken).ConfigureAwait(false);
					this._cache.Set(pageIndex, bytes);
				} catch (Exception ex) when (ex is not OperationCanceledException) {
					this.CloseReaderCore();
					throw;
				}
			} finally {
				this.CleanupIfDisposedCore();
				this._gate.Release();
			}
		}, cancellationToken);
	}

	/// <summary>
	/// 指定されたページ番号のバイト列がキャッシュに存在する場合のみ取得します。
	/// </summary>
	/// <param name="pageIndex">ページ番号（0 始まり）。</param>
	/// <param name="bytes">取得されたバイト列。</param>
	/// <returns>キャッシュに存在した場合は <c>true</c>。</returns>
	public bool TryGetCachedPage(int pageIndex, [NotNullWhen(true)] out byte[]? bytes) {
		if (Volatile.Read(ref this._disposed) != 0) {
			bytes = null;
			return false;
		}
		return this._cache.TryGet(pageIndex, out bytes);
	}

	/// <summary>
	/// ページ一覧とキャッシュは保持したまま、開いているアーカイブリーダーのファイルハンドルだけを解放します。
	/// 排他ゲートを取得できない（処理中）場合は安全のため何もしません。
	/// </summary>
	/// <returns>解放した場合は <c>true</c>。処理中のため解放できなかった場合は <c>false</c>。</returns>
	public bool ReleaseReader() {
		if (Volatile.Read(ref this._disposed) != 0) {
			return true;
		}
		if (!this._gate.Wait(0)) {
			return false;
		}
		try {
			this.CloseReaderCore();
			return true;
		} finally {
			this._gate.Release();
		}
	}

	/// <inheritdoc />
	public void Dispose() {
		if (Interlocked.Exchange(ref this._disposed, 1) != 0) {
			return;
		}

		if (this._gate.Wait(0)) {
			try {
				this.CloseReaderCore();
				this._cache.Clear();
			} finally {
				this._gate.Release();
			}
		}
	}

	/// <summary>
	/// アーカイブに入っているままのページの内容を取得します。キャッシュにない場合と、表示用に変換した内容だけがある場合は、アーカイブから読みます。
	/// </summary>
	/// <param name="pageIndex">ページ番号（0 始まり）。</param>
	/// <param name="entryName">ページのエントリ名。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ページの内容。</returns>
	private async Task<byte[]> ReadOriginalPageAsync(int pageIndex, string entryName, CancellationToken cancellationToken) {
		if (this._cache.TryGetOriginal(pageIndex, out var fastCached)) {
			return fastCached;
		}

		await this._gate.WaitAsync(cancellationToken).ConfigureAwait(false);
		try {
			ObjectDisposedException.ThrowIf(Volatile.Read(ref this._disposed) != 0, this);

			if (this._cache.TryGetOriginal(pageIndex, out var cached)) {
				return cached;
			}

			var wasReaderOpen = this.IsReaderOpen;
			try {
				var bytes = await ReadEntryBytesAsync(this.EnsureReaderOpen(), entryName, cancellationToken).ConfigureAwait(false);
				// 変換した内容を元の内容に戻すと、表示するたびに変換し直すことになるため、ないときだけ入れる
				if (!this._cache.Contains(pageIndex)) {
					this._cache.Set(pageIndex, bytes);
				}
				return bytes;
			} catch (Exception ex) when (ex is not OperationCanceledException) {
				this.CloseReaderCore();
				throw;
			} finally {
				// 閉じてあったリーダーを開いたままにすると、ファイルの名前の変更や移動ができなくなる
				if (!wasReaderOpen) {
					this.CloseReaderCore();
				}
			}
		} finally {
			this.CleanupIfDisposedCore();
			this._gate.Release();
		}
	}

	/// <summary>
	/// 画像ページの一覧を取得します。読み込み済みであれば、アーカイブを開かずに返します。<see cref="_gate"/> を取得した状態で呼び出します。
	/// </summary>
	/// <returns>ページの一覧</returns>
	private List<string> GetPagesCore() {
		if (this._pages is { } knownPages) {
			return knownPages;
		}
		var pages = this.EnsureReaderOpen().GetEntryNames(this._isImageEntry);
		Volatile.Write(ref this._pages, pages);
		return pages;
	}

	private ArchiveFileReader EnsureReaderOpen() {
		var existing = Volatile.Read(ref this._reader);
		if (existing != null) {
			return existing;
		}

		var created = this._readerFactory(this._filePath);
		Volatile.Write(ref this._reader, created);
		return created;
	}

	private void CloseReaderCore() {
		var reader = Interlocked.Exchange(ref this._reader, null);
		reader?.Dispose();
	}

	private void CleanupIfDisposedCore() {
		if (Volatile.Read(ref this._disposed) != 0) {
			this.CloseReaderCore();
			this._cache.Clear();
		}
	}

	private static async Task<byte[]> ReadEntryBytesAsync(ArchiveFileReader reader, string entryName, CancellationToken cancellationToken) {
		await using var stream = await reader.OpenEntryAsync(entryName, cancellationToken).ConfigureAwait(false);
		using var ms = new MemoryStream();
		await stream.CopyToAsync(ms, cancellationToken).ConfigureAwait(false);
		return ms.ToArray();
	}
}