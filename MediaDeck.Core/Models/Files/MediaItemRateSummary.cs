using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// 選択中のファイルの評価の集計結果。
/// </summary>
/// <param name="Average">評価済みのファイルだけの平均。すべて未評価の場合は <see cref="Unrated"/>、ファイルが無い場合は 0</param>
/// <param name="UnratedCount">未評価のファイルの件数</param>
/// <param name="IsMixed">評価が異なるファイルが混ざっているかどうか</param>
public readonly record struct MediaItemRateSummary(double Average, int UnratedCount, bool IsMixed) {
	/// <summary>
	/// 未評価を表す値
	/// </summary>
	public const int Unrated = -1;

	/// <summary>
	/// ファイルの評価を集計します。
	/// </summary>
	/// <param name="files">対象ファイル群</param>
	/// <returns>集計結果</returns>
	public static MediaItemRateSummary Create(IReadOnlyCollection<IMediaItemModel> files) {
		if (files.Count == 0) {
			return default;
		}
		// 未評価は負の値で保存されるため、平均に含めると実際より低くなる
		var rated = files.Select(x => x.Rate).Where(x => !RateDisplayUtility.IsUnrated(x)).ToArray();
		var unratedCount = files.Count - rated.Length;
		if (rated.Length == 0) {
			return new(Unrated, unratedCount, false);
		}
		return new(rated.Average(), unratedCount, unratedCount > 0 || rated.Any(x => x != rated[0]));
	}
}