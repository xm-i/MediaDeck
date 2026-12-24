using System.Globalization;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// アプリ内のドラッグ＆ドロップで受け渡すメディアアイテム ID 一覧のシリアライズ・パースを行うヘルパークラス。
/// </summary>
public static class MediaItemDragPayload {
	/// <summary>
	/// メディアアイテム ID 一覧を受け渡す際のデータフォーマット ID およびプロパティキー。
	/// </summary>
	public const string FormatId = "MediaDeck.MediaItemIds";

	/// <summary>
	/// メディアアイテム ID 一覧を重複除去した上でカンマ区切りの文字列へ変換します。
	/// </summary>
	/// <param name="mediaItemIds">変換対象のメディアアイテム ID 一覧。</param>
	/// <returns>カンマ区切りのメディアアイテム ID 文字列。</returns>
	public static string SerializeIds(IEnumerable<long> mediaItemIds) {
		return string.Join(',', mediaItemIds.Distinct().Select(x => x.ToString(CultureInfo.InvariantCulture)));
	}

	/// <summary>
	/// カンマ区切りのメディアアイテム ID 文字列をパースし、重複のない ID 一覧を返します。
	/// </summary>
	/// <param name="payload">パース対象の文字列。</param>
	/// <returns>有効なメディアアイテム ID 一覧。空または不正な値のみの場合は空配列。</returns>
	public static IReadOnlyList<long> ParseIds(string? payload) {
		if (string.IsNullOrWhiteSpace(payload)) {
			return [];
		}

		return payload
			.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
			.Select(x => long.TryParse(x, NumberStyles.Integer, CultureInfo.InvariantCulture, out var id) ? id : (long?)null)
			.OfType<long>()
			.Distinct()
			.ToArray();
	}
}