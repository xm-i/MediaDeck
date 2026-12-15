using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// 詳細ビューアでアーカイブ内の画像をページとしてめくるための読み取り処理。
/// </summary>
/// <remarks>
/// ファイルをロックし続けないよう、ページを読むたびにアーカイブを開き直します。
/// </remarks>
[Inject(InjectServiceLifetime.Transient)]
public class ArchivePageReader {
	private readonly IMediaItemTypeService _mediaItemTypeService;

	/// <summary>
	/// <see cref="ArchivePageReader"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="mediaItemTypeService">画像かどうかの判定に使うメディア種別サービス。</param>
	public ArchivePageReader(IMediaItemTypeService mediaItemTypeService) {
		this._mediaItemTypeService = mediaItemTypeService;
	}

	/// <summary>
	/// アーカイブ内の画像エントリ名（ページ）を自然順で取得します。
	/// </summary>
	/// <param name="filePath">アーカイブファイルのパス。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ページのエントリ名。</returns>
	public Task<List<string>> GetPagesAsync(string filePath, CancellationToken cancellationToken = default) {
		return Task.Run(() => {
			using var archive = ArchiveFileReader.Open(filePath);
			return archive.GetEntryNames(x => this._mediaItemTypeService.IsTargetPath(x, MediaType.Image));
		}, cancellationToken);
	}

	/// <summary>
	/// 指定したページの内容を読み出します。
	/// </summary>
	/// <param name="filePath">アーカイブファイルのパス。</param>
	/// <param name="entryName">ページのエントリ名。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>ページ画像のバイト列。</returns>
	public Task<byte[]> ReadPageAsync(string filePath, string entryName, CancellationToken cancellationToken = default) {
		return Task.Run(async () => {
			using var archive = ArchiveFileReader.Open(filePath);
			await using var stream = archive.OpenEntry(entryName);
			using var ms = new MemoryStream();
			await stream.CopyToAsync(ms, cancellationToken);
			return ms.ToArray();
		}, cancellationToken);
	}

	/// <summary>
	/// 今のページから指定数だけ進めた（負なら戻した）ページ番号を返します。先頭・末尾で止まります。
	/// </summary>
	/// <param name="currentIndex">今のページ番号（0 始まり）。</param>
	/// <param name="delta">進める数。</param>
	/// <param name="pageCount">ページ数。</param>
	/// <returns>移動後のページ番号。ページがない場合は 0。</returns>
	public static int MovePage(int currentIndex, int delta, int pageCount) {
		if (pageCount <= 0) {
			return 0;
		}
		return Math.Clamp(currentIndex + delta, 0, pageCount - 1);
	}

	/// <summary>
	/// リーダー一時保持・キャッシュ・排他アクセスを備えたアーカイブ閲覧セッションを生成します。
	/// </summary>
	/// <param name="filePath">アーカイブファイルのパス。</param>
	/// <returns>生成されたセッション。</returns>
	public ArchivePageSession CreateSession(string filePath) {
		return new ArchivePageSession(
			filePath,
			x => this._mediaItemTypeService.IsTargetPath(x, MediaType.Image));
	}

	/// <summary>
	/// 現在のページと直近の移動方向から、進行方向優先で先読みすべきページ番号の一覧を返します。
	/// </summary>
	/// <param name="currentIndex">現在のページ番号（0 始まり）。</param>
	/// <param name="lastDelta">直近のページ移動方向（正なら進む方向、負なら戻る方向）。</param>
	/// <param name="pageCount">総ページ数。</param>
	/// <returns>先読み対象のページ番号一覧。</returns>
	public static IReadOnlyList<int> GetPrefetchPageIndices(int currentIndex, int lastDelta, int pageCount) {
		if (pageCount <= 1 || currentIndex < 0 || currentIndex >= pageCount) {
			return [];
		}

		var primaryStep = lastDelta < 0 ? -1 : 1;
		var secondaryStep = -primaryStep;
		var result = new List<int>(2);

		var primary = currentIndex + primaryStep;
		if (primary >= 0 && primary < pageCount) {
			result.Add(primary);
		}

		var secondary = currentIndex + secondaryStep;
		if (secondary >= 0 && secondary < pageCount) {
			result.Add(secondary);
		}

		return result;
	}
}