using System.Collections.Generic;
using System.Globalization;
using Windows.ApplicationModel.DataTransfer;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// アプリ内のドラッグ＆ドロップで、ドラッグしたメディアアイテムの ID を受け渡すためのヘルパークラス。
/// </summary>
public static class MediaItemDragData {
	/// <summary>
	/// メディアアイテム ID 一覧を入れるデータパッケージのプロパティ名。
	/// </summary>
	private const string MediaItemIdsPropertyKey = "MediaDeck.MediaItemIds";

	/// <summary>
	/// ドラッグするメディアアイテムの ID 一覧をデータパッケージに入れます。
	/// </summary>
	/// <param name="data">データパッケージ。</param>
	/// <param name="mediaItemIds">メディアアイテム ID 一覧。</param>
	public static void SetMediaItemIds(DataPackage data, IEnumerable<long> mediaItemIds) {
		data.Properties[MediaItemIdsPropertyKey] = string.Join(',', mediaItemIds.Select(x => x.ToString(CultureInfo.InvariantCulture)));
	}

	/// <summary>
	/// アプリ内からドラッグされたメディアアイテムかどうかを判定します。
	/// </summary>
	/// <param name="data">ドラッグされているデータ。</param>
	/// <returns>アプリ内からドラッグされたメディアアイテムの場合は <c>true</c>。</returns>
	public static bool HasMediaItemIds(DataPackageView data) {
		return data.Properties.ContainsKey(MediaItemIdsPropertyKey);
	}

	/// <summary>
	/// ドラッグされたメディアアイテムの ID 一覧を取り出します。
	/// </summary>
	/// <param name="data">ドラッグされているデータ。</param>
	/// <returns>メディアアイテム ID 一覧。アプリ内からのドラッグでない場合は空。</returns>
	public static IReadOnlyList<long> GetMediaItemIds(DataPackageView data) {
		if (!data.Properties.TryGetValue(MediaItemIdsPropertyKey, out var value) || value is not string text) {
			return [];
		}
		return text
			.Split(',', StringSplitOptions.RemoveEmptyEntries)
			.Select(x => long.TryParse(x, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : (long?)null)
			.OfType<long>()
			.Distinct()
			.ToArray();
	}
}