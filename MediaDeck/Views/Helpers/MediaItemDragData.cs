using System.Collections.Generic;
using System.Threading.Tasks;
using MediaDeck.Common.Utilities;
using Windows.ApplicationModel.DataTransfer;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// アプリ内のドラッグ＆ドロップで、ドラッグしたメディアアイテムの ID を受け渡すためのヘルパークラス。
/// </summary>
public static class MediaItemDragData {
	/// <summary>
	/// ドラッグするメディアアイテムの ID 一覧をデータパッケージに入れます。
	/// </summary>
	/// <param name="data">データパッケージ。</param>
	/// <param name="mediaItemIds">メディアアイテム ID 一覧。</param>
	public static void SetMediaItemIds(DataPackage data, IEnumerable<long> mediaItemIds) {
		var serialized = MediaItemDragPayload.SerializeIds(mediaItemIds);
		if (string.IsNullOrEmpty(serialized)) {
			return;
		}
		data.Properties[MediaItemDragPayload.FormatId] = serialized;
		data.SetData(MediaItemDragPayload.FormatId, serialized);
	}

	/// <summary>
	/// アプリ内からドラッグされたメディアアイテムかどうかを判定します。
	/// </summary>
	/// <param name="data">ドラッグされているデータ。</param>
	/// <returns>アプリ内からドラッグされたメディアアイテムの場合は <c>true</c>。</returns>
	public static bool HasMediaItemIds(DataPackageView? data) {
		if (data is null) {
			return false;
		}
		return data.Properties.ContainsKey(MediaItemDragPayload.FormatId) || data.Contains(MediaItemDragPayload.FormatId);
	}

	/// <summary>
	/// ドラッグされたメディアアイテムの ID 一覧を同期的に取り出します（プロパティ参照のみ）。
	/// </summary>
	/// <param name="data">ドラッグされているデータ。</param>
	/// <returns>メディアアイテム ID 一覧。アプリ内からのドラッグでない場合は空。</returns>
	public static IReadOnlyList<long> GetMediaItemIds(DataPackageView? data) {
		if (data is null || !data.Properties.TryGetValue(MediaItemDragPayload.FormatId, out var value) || value is not string text) {
			return [];
		}
		return MediaItemDragPayload.ParseIds(text);
	}

	/// <summary>
	/// ドラッグされたメディアアイテムの ID 一覧を非同期に取り出します。
	/// プロパティに存在しない場合はカスタムデータフォーマットから取得します。
	/// </summary>
	/// <param name="data">ドラッグされているデータ。</param>
	/// <returns>メディアアイテム ID 一覧。アプリ内からのドラッグでない場合は空。</returns>
	public static async Task<IReadOnlyList<long>> GetMediaItemIdsAsync(DataPackageView? data) {
		if (data is null) {
			return [];
		}
		if (data.Properties.TryGetValue(MediaItemDragPayload.FormatId, out var value) && value is string text) {
			return MediaItemDragPayload.ParseIds(text);
		}
		if (data.Contains(MediaItemDragPayload.FormatId)) {
			var raw = await data.GetDataAsync(MediaItemDragPayload.FormatId);
			if (raw is string formatText) {
				return MediaItemDragPayload.ParseIds(formatText);
			}
		}
		return [];
	}
}