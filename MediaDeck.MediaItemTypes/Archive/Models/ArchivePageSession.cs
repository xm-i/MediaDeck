using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// アーカイブの初回オープン結果（ページ一覧と 1 ページ目のバイト列）を表します。
/// </summary>
/// <param name="Pages">自然順で並んだ画像エントリ名の一覧。</param>
/// <param name="FirstPageBytes">1 ページ目のバイト列（画像が 0 件の場合は null）。</param>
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
					throw;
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
	public void ReleaseReader() {
		if (Volatile.Read(ref this._disposed) != 0) {
			return;
		}

		if (this._gate.Wait(0)) {
			try {
				this.CloseReaderCore();
			} finally {
				this._gate.Release();
			}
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
		await using var stream = reader.OpenEntry(entryName);
		using var ms = new MemoryStream();
		await stream.CopyToAsync(ms, cancellationToken).ConfigureAwait(false);
		return ms.ToArray();
	}
}