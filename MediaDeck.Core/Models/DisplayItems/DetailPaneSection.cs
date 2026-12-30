using MediaDeck.Composition.Constants;

namespace MediaDeck.Core.Models.DisplayItems;

/// <summary>
/// 詳細ペインで、続けて並ぶ同じ見た目の項目のまとまり。
/// </summary>
/// <param name="Kind">まとまりの種類</param>
/// <param name="Items">まとまりに含まれる項目の ID（上から表示する順）</param>
public sealed record DetailPaneSection(DetailPaneSectionKind Kind, IReadOnlyList<string> Items) {
	/// <summary>
	/// 詳細ペインに表示する項目を、続けて並ぶ同じ見た目の項目ごとにまとめます。タグは専用の領域に表示するため含めません。
	/// </summary>
	/// <param name="itemIds">詳細ペインに表示する項目の ID（上から表示する順）</param>
	/// <returns>項目のまとまり（上から表示する順）</returns>
	public static IReadOnlyList<DetailPaneSection> Create(IEnumerable<string> itemIds) {
		var sections = new List<DetailPaneSection>();
		foreach (var itemId in itemIds.Where(x => x != DisplayItemIds.Tags)) {
			var kind = GetKind(itemId);
			if (sections is [.., var last] && last.Kind == kind) {
				sections[^1] = last with {
					Items = [.. last.Items, itemId]
				};
			} else {
				sections.Add(new DetailPaneSection(kind, [itemId]));
			}
		}
		return sections;
	}

	/// <summary>
	/// 項目が属するまとまりの種類を取得します。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <returns>まとまりの種類</returns>
	private static DetailPaneSectionKind GetKind(string itemId) {
		return itemId switch {
			DisplayItemIds.Preview => DetailPaneSectionKind.Preview,
			DisplayItemIds.FileName or DisplayItemIds.Rate or DisplayItemIds.FilePath => DetailPaneSectionKind.Heading,
			DisplayItemIds.Metadata => DetailPaneSectionKind.Metadata,
			DisplayItemIds.Description => DetailPaneSectionKind.Description,
			DisplayItemIds.CustomProperties => DetailPaneSectionKind.CustomProperties,
			_ => DetailPaneSectionKind.Properties,
		};
	}
}