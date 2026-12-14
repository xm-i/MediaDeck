using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.Core.Models.Maps;

/// <summary>
/// 地図上に撮影順のルート（軌跡）を引くための計算を行うクラス。
/// </summary>
public static class MapRoute {
	/// <summary>
	/// 位置情報のあるメディアアイテムを、撮影日時の順（撮影日時が無い場合は作成日時）に並べます。
	/// </summary>
	/// <param name="models">メディアアイテムの一覧。</param>
	/// <returns>ルートの順に並べたメディアアイテム。位置情報の無いものは含みません。</returns>
	public static IReadOnlyList<IMediaItemModel> Order(IEnumerable<IMediaItemModel> models) {
		ArgumentNullException.ThrowIfNull(models);
		return models
			.Where(x => x.Location is not null)
			.OrderBy(x => x.TakenTime ?? x.CreationTime)
			.ThenBy(x => x.FilePath, StringComparer.OrdinalIgnoreCase)
			.ToArray();
	}
}