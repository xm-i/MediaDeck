using System.ComponentModel;

using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.Core.Models.Files.Sort;

/// <summary>
/// ソートキーおよびソート方向の表示文字列・アイコン・要約テキストを生成するヘルパークラス。
/// </summary>
public static class SortDisplayHelper {
	/// <summary>
	/// 作り付けのソートキーを、画面に並べる順で取得します。保存用の列挙値は末尾に追加していくため、表示の順序はここで決めます。
	/// </summary>
	public static IReadOnlyList<SortItemKey> KeyDisplayOrder {
		get;
	} = [
		SortItemKey.FilePath,
		SortItemKey.FileName,
		SortItemKey.Folder,
		SortItemKey.Extension,
		SortItemKey.MediaType,
		SortItemKey.CreationTime,
		SortItemKey.ModifiedTime,
		SortItemKey.LastAccessTime,
		SortItemKey.RegisteredTime,
		SortItemKey.TakenTime,
		SortItemKey.LastViewedTime,
		SortItemKey.FileSize,
		SortItemKey.Resolution,
		SortItemKey.Duration,
		SortItemKey.Rate,
		SortItemKey.Favorite,
		SortItemKey.UsageCount,
		SortItemKey.Location,
		SortItemKey.Random,
	];

	/// <summary>
	/// 指定されたソートキーに対応する多言語表示名を取得します。
	/// </summary>
	/// <param name="key">ソートキー。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>ソートキーの表示名。</returns>
	public static string GetKeyDisplayName(SortItemKey key, IStringProvider stringProvider) {
		return stringProvider.GetString($"SortItemKey_{key}");
	}

	/// <summary>
	/// 指定されたソートキーに対応する Segoe Fluent Icons グリフを取得します。
	/// </summary>
	/// <param name="key">ソートキー。</param>
	/// <returns>アイコングリフ文字列。</returns>
	public static string GetKeyIconGlyph(SortItemKey key) {
		return key switch {
			SortItemKey.FilePath => "\uE8A5",
			SortItemKey.CreationTime => "\uE787",
			SortItemKey.ModifiedTime => "\uE823",
			SortItemKey.LastAccessTime => "\uE81C",
			SortItemKey.RegisteredTime => "\uE8F1",
			SortItemKey.FileSize => "\uEDA2",
			SortItemKey.Location => "\uE707",
			SortItemKey.Rate => "\uE734",
			SortItemKey.Resolution => "\uE740",
			SortItemKey.UsageCount => "\uE9D2",
			SortItemKey.Duration => "\uE916",
			SortItemKey.TakenTime => "\uE722",
			SortItemKey.LastViewedTime => "\uE890",
			SortItemKey.Random => "\uE8B1",
			SortItemKey.FileName => "\uE8AC",
			SortItemKey.Favorite => "\uEB51",
			SortItemKey.MediaType => "\uE8B9",
			SortItemKey.Extension => "\uE8A5",
			SortItemKey.Folder => "\uE8B7",
			_ => "\uE8CB"
		};
	}

	/// <summary>
	/// ソート項目の表示名を取得します。カスタムプロパティの場合は、付けた名前になります。
	/// </summary>
	/// <param name="item">ソート項目。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	/// <returns>ソート項目の表示名。</returns>
	public static string GetItemDisplayName(SortItemObject item, IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		return FindCustomProperty(item, customProperties)?.Name ?? GetKeyDisplayName(item.SortItemKey, stringProvider);
	}

	/// <summary>
	/// ソート項目の Segoe Fluent Icons グリフを取得します。カスタムプロパティの場合は、値の種類を表すアイコンになります。
	/// </summary>
	/// <param name="item">ソート項目。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	/// <returns>アイコングリフ文字列。</returns>
	public static string GetItemIconGlyph(SortItemObject item, CustomPropertiesManager customProperties) {
		return FindCustomProperty(item, customProperties) is { } definition
			? CustomPropertyTypeDisplay.GetIconGlyph(definition.ValueType)
			: GetKeyIconGlyph(item.SortItemKey);
	}

	/// <summary>
	/// ソート項目が使うカスタムプロパティを探します。
	/// </summary>
	/// <param name="item">ソート項目。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	/// <returns>カスタムプロパティ。使わない場合と、見つからない場合は <see langword="null"/>。</returns>
	private static CustomPropertyDefinition? FindCustomProperty(SortItemObject item, CustomPropertiesManager customProperties) {
		return item.SortItemKey == SortItemKey.CustomProperty ? customProperties.Find(item.CustomPropertyId) : null;
	}

	/// <summary>
	/// 指定されたソート方向に対応する多言語表示名を取得します。
	/// </summary>
	/// <param name="direction">ソート方向。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>ソート方向の表示名。</returns>
	public static string GetDirectionDisplayName(ListSortDirection direction, IStringProvider stringProvider) {
		return direction == ListSortDirection.Ascending
			? stringProvider.GetString("Sort_Direction_Ascending")
			: stringProvider.GetString("Sort_Direction_Descending");
	}

	/// <summary>
	/// 指定されたソート方向に対応する Segoe Fluent Icons グリフを取得します。
	/// </summary>
	/// <param name="direction">ソート方向。</param>
	/// <returns>アイコングリフ文字列。</returns>
	public static string GetDirectionIconGlyph(ListSortDirection direction) {
		return direction == ListSortDirection.Ascending ? "\uF0AD" : "\uF0AE";
	}

	/// <summary>
	/// ソート項目一覧を簡潔な要約テキストにフォーマットします。
	/// </summary>
	/// <param name="items">ソート項目一覧。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	/// <returns>要約テキスト。</returns>
	public static string FormatSummary(IReadOnlyList<SortItemObject> items, IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		if (items.Count == 0) {
			return stringProvider.GetString("SortManager_NoSortItemsSummary");
		}

		var head = items
			.Take(2)
			.Select(item => stringProvider.FormatParenthesized(
				GetItemDisplayName(item, stringProvider, customProperties),
				GetDirectionDisplayName(item.Direction, stringProvider)));
		// 矢印は優先順位を表す記号で、言語によらず同じものを使う
		var text = string.Join(" → ", head);
		if (items.Count > 2) {
			text = stringProvider.GetString("Common_TextAndMoreCountFormat", text, items.Count - 2);
		}

		return text;
	}
}