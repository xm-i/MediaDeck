using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.IO.Compression;
using System.Threading;
using System.Threading.Tasks;
using SharpCompress.Archives;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// ZIP / 7z / RAR などのアーカイブを読み取り専用で開き、エントリの列挙と読み出しを提供します。
/// </summary>
/// <remarks>
/// 拡張子が <c>.zip</c> のファイルは従来どおり <see cref="ZipArchive"/> で開き、
/// それ以外（7z / RAR など）は SharpCompress で開きます。
/// </remarks>
public sealed class ArchiveFileReader : IDisposable {
	/// <summary>
	/// 1 つのエントリから読み出せる量の上限（バイト）。漫画や写真のページ 1 枚には十分大きく、
	/// 極端に圧縮率の高いエントリ（いわゆる zip 爆弾）でメモリを使い切らない値にする。
	/// </summary>
	public const long MaxEntryBytes = 1024L * 1024 * 1024;

	private readonly ZipArchive? _zipArchive;
	private readonly IArchive? _archive;
	private readonly Dictionary<string, ZipArchiveEntry> _zipEntries = new(StringComparer.Ordinal);
	private readonly Dictionary<string, IArchiveEntry> _archiveEntries = new(StringComparer.Ordinal);

	private ArchiveFileReader(ZipArchive zipArchive) {
		this._zipArchive = zipArchive;
		foreach (var entry in zipArchive.Entries) {
			if (!IsDirectoryName(entry.FullName) && !IsMacMetadataName(entry.FullName)) {
				this._zipEntries.TryAdd(entry.FullName, entry);
			}
		}
		this.EntryNames = SortEntryNames(this._zipEntries.Keys);
	}

	private ArchiveFileReader(IArchive archive) {
		this._archive = archive;
		foreach (var entry in archive.Entries) {
			if (!entry.IsDirectory && entry.Key is { } key && !IsMacMetadataName(key)) {
				this._archiveEntries.TryAdd(key, entry);
			}
		}
		this.EntryNames = SortEntryNames(this._archiveEntries.Keys);
	}

	/// <summary>
	/// アーカイブ内のファイルエントリ名（ディレクトリを除く）。自然順でソートされています。
	/// </summary>
	public IReadOnlyList<string> EntryNames {
		get;
	}

	/// <summary>
	/// アーカイブファイルを開きます。
	/// </summary>
	/// <param name="filePath">アーカイブファイルのパス。</param>
	/// <returns>開いたアーカイブ。</returns>
	public static ArchiveFileReader Open(string filePath) {
		if (IsZipPath(filePath)) {
			var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
			try {
				return new ArchiveFileReader(new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: false, ZipEntryNameEncoding.CreateForSystem()));
			} catch {
				stream.Dispose();
				throw;
			}
		}
		var archive = ArchiveFactory.OpenArchive(filePath);
		try {
			return new ArchiveFileReader(archive);
		} catch {
			// エントリ一覧の読み込みで形式エラーになった場合も、開いたファイルを閉じる
			archive.Dispose();
			throw;
		}
	}

	/// <summary>
	/// 指定した名前のエントリが存在するかどうかを返します。
	/// </summary>
	/// <param name="entryName">エントリ名。</param>
	/// <returns>存在する場合は true。</returns>
	public bool Contains(string entryName) {
		return this._zipArchive != null ? this._zipEntries.ContainsKey(entryName) : this._archiveEntries.ContainsKey(entryName);
	}

	/// <summary>
	/// 指定したエントリの内容を読み出すストリームを開きます。
	/// </summary>
	/// <remarks>
	/// 同期読み取り用です。非同期読み取り（<see cref="Stream.ReadAsync(Memory{byte}, CancellationToken)"/> や <see cref="Stream.CopyToAsync(Stream, CancellationToken)"/>）を行う場合は、
	/// <see cref="OpenEntryAsync"/> を使用してください。
	/// SharpCompress のソリッド 7z 等では、同期オープン時のシークと非同期読み取りを混在させると例外になります。
	/// </remarks>
	/// <param name="entryName">エントリ名。</param>
	/// <returns>読み取り用ストリーム。シークできません。読み出した量が <see cref="MaxEntryBytes"/> を超えると <see cref="InvalidDataException"/> を送出します。</returns>
	/// <exception cref="FileNotFoundException">エントリが存在しない場合。</exception>
	/// <exception cref="InvalidDataException">アーカイブに書かれたエントリのサイズが <see cref="MaxEntryBytes"/> を超える場合。</exception>
	public Stream OpenEntry(string entryName) {
		if (this._zipArchive != null) {
			if (this._zipEntries.TryGetValue(entryName, out var zipEntry)) {
				EnsureWithinLimit(zipEntry.Length, entryName);
				return new ArchiveEntryReadLimitStream(zipEntry.Open(), MaxEntryBytes, entryName);
			}
		} else if (this._archiveEntries.TryGetValue(entryName, out var entry)) {
			EnsureWithinLimit(entry.Size, entryName);
			return new ArchiveEntryReadLimitStream(entry.OpenEntryStream(), MaxEntryBytes, entryName);
		}
		throw new FileNotFoundException($"Archive entry not found: {entryName}", entryName);
	}

	/// <summary>
	/// 指定したエントリの内容を非同期で読み出すストリームを開きます。
	/// </summary>
	/// <remarks>
	/// 非同期読み取り（<see cref="Stream.ReadAsync(Memory{byte}, CancellationToken)"/> や <see cref="Stream.CopyToAsync(Stream, CancellationToken)"/>）を行う場合は、
	/// <see cref="OpenEntry"/> ではなく本メソッドを使用してください。
	/// SharpCompress のソリッド 7z 等では、同期オープン時のシークと非同期読み取りを混在させると例外になります。
	/// </remarks>
	/// <param name="entryName">エントリ名。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>読み取り用ストリーム。シークできません。読み出した量が <see cref="MaxEntryBytes"/> を超えると <see cref="InvalidDataException"/> を送出します。</returns>
	/// <exception cref="FileNotFoundException">エントリが存在しない場合。</exception>
	/// <exception cref="InvalidDataException">アーカイブに書かれたエントリのサイズが <see cref="MaxEntryBytes"/> を超える場合。</exception>
	public async ValueTask<Stream> OpenEntryAsync(string entryName, CancellationToken cancellationToken = default) {
		if (this._zipArchive != null) {
			if (this._zipEntries.TryGetValue(entryName, out var zipEntry)) {
				EnsureWithinLimit(zipEntry.Length, entryName);
				var stream = await zipEntry.OpenAsync(cancellationToken).ConfigureAwait(false);
				return new ArchiveEntryReadLimitStream(stream, MaxEntryBytes, entryName);
			}
		} else if (this._archiveEntries.TryGetValue(entryName, out var entry)) {
			EnsureWithinLimit(entry.Size, entryName);
			var stream = await entry.OpenEntryStreamAsync(cancellationToken).ConfigureAwait(false);
			return new ArchiveEntryReadLimitStream(stream, MaxEntryBytes, entryName);
		}
		throw new FileNotFoundException($"Archive entry not found: {entryName}", entryName);
	}

	/// <summary>
	/// アーカイブに書かれたエントリのサイズが上限以内かを確かめます。実際の展開量は <see cref="ArchiveEntryReadLimitStream"/> で確かめます。
	/// </summary>
	/// <param name="declaredSize">アーカイブに書かれたエントリのサイズ（バイト）。</param>
	/// <param name="entryName">エントリ名。</param>
	/// <exception cref="InvalidDataException">上限を超える場合。</exception>
	private static void EnsureWithinLimit(long declaredSize, string entryName) {
		if (declaredSize > MaxEntryBytes) {
			throw new InvalidDataException($"Archive entry exceeds the size limit ({MaxEntryBytes} bytes): {entryName}");
		}
	}

	/// <summary>
	/// エントリ名のうち、条件に合うものを自然順で返します。
	/// </summary>
	/// <param name="predicate">エントリのファイル名（ディレクトリ部分を除く）に対する条件。</param>
	/// <returns>条件に合うエントリ名。</returns>
	public List<string> GetEntryNames(Func<string, bool> predicate) {
		return [.. this.EntryNames.Where(x => predicate(GetFileName(x)))];
	}

	/// <summary>
	/// <see cref="ZipArchive"/> で開く対象のパスかどうかを返します。
	/// </summary>
	/// <param name="filePath">ファイルパス。</param>
	/// <returns>拡張子が <c>.zip</c> の場合は true。</returns>
	public static bool IsZipPath(string filePath) {
		return string.Equals(Path.GetExtension(filePath), ".zip", StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// エントリ名からディレクトリ部分を除いたファイル名を返します。区切りは <c>/</c> と <c>\</c> の両方を扱います。
	/// </summary>
	/// <param name="entryName">エントリ名。</param>
	/// <returns>ファイル名。</returns>
	public static string GetFileName(string entryName) {
		var index = entryName.LastIndexOfAny(['/', '\\']);
		return index < 0 ? entryName : entryName[(index + 1)..];
	}

	/// <summary>
	/// macOS で作ったアーカイブに入る付加情報のファイルかどうかを判定します。
	/// 写真 <c>001.jpg</c> に対して <c>__MACOSX/._001.jpg</c> のような名前で入り、拡張子は同じでも画像ではありません。
	/// </summary>
	/// <param name="entryName">エントリ名。</param>
	/// <returns>付加情報のファイルの場合は true。</returns>
	private static bool IsMacMetadataName(string entryName) {
		return entryName.StartsWith("__MACOSX/", StringComparison.Ordinal)
			|| GetFileName(entryName).StartsWith("._", StringComparison.Ordinal);
	}

	private static bool IsDirectoryName(string entryName) {
		return entryName.Length == 0 || entryName.EndsWith('/') || entryName.EndsWith('\\');
	}

	/// <summary>
	/// エントリ名の一覧を自然順でソートした読み取り専用リストを返します。
	/// </summary>
	/// <param name="entryNames">ソート対象のエントリ名。</param>
	/// <returns>自然順でソートされたエントリ名。</returns>
	private static ReadOnlyCollection<string> SortEntryNames(IEnumerable<string> entryNames) {
		var sorted = entryNames.ToArray();
		Array.Sort(sorted, ArchiveEntryNameComparer.Instance);
		return Array.AsReadOnly(sorted);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._zipArchive?.Dispose();
		this._archive?.Dispose();
	}
}