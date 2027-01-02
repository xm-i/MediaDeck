using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// 選択中のファイルのうち、クラウドのみのファイルの集計結果。
/// </summary>
/// <param name="Count">クラウドのみのファイルの件数</param>
/// <param name="TotalCount">すべてのファイルの件数</param>
/// <param name="IsUnread">1 件だけ選択していて、その中身をまだ読み込んでいないかどうか</param>
/// <param name="ErrorMessage">1 件だけ選択していて、前回ダウンロードできなかった場合の理由。それ以外は null</param>
public readonly record struct CloudOnlySummary(int Count, int TotalCount, bool IsUnread, string? ErrorMessage) {
	/// <summary>
	/// クラウドのみのファイルを集計します。見つからないファイルは含めません。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	/// <returns>集計結果</returns>
	public static CloudOnlySummary Create(IReadOnlyList<IMediaItemModel> files) {
		ArgumentNullException.ThrowIfNull(files);
		var count = files.Count(IsTarget);
		return files is [var file] && count == 1
			? new(count, files.Count, file.HealthStatus == FileHealthStatus.NotRead, file.HealthStatus == FileHealthStatus.ReadError ? null : file.ErrorMessage)
			: new(count, files.Count, false, null);
	}

	/// <summary>
	/// クラウドのみのファイルとして扱うかどうかを判定します。
	/// </summary>
	/// <param name="file">対象のファイル</param>
	/// <returns>見つかっていて、中身がクラウドにしかない場合は true</returns>
	public static bool IsTarget(IMediaItemModel file) {
		ArgumentNullException.ThrowIfNull(file);
		return file.Exists && file.IsCloudOnly;
	}
}