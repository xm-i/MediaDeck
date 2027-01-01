using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.Core.Models.DisplayItems;

/// <summary>
/// 詳細ペイン・グリッドのカード・ファイルのツールチップ・ステータスバーに表示できる項目の一覧と初期状態を持ち、保存した設定を表示できる形に整えるクラス。
/// </summary>
/// <remarks>
/// 設定ファイルには、別のバージョンのアプリが保存した知らない項目や、手で書き換えた値が入っていることがあるため、
/// 表示できない項目と重複を取り除いてから使う。
/// </remarks>
public static class DisplayItemCatalog {
	/// <summary>
	/// 詳細ペインに表示できる項目の ID（設定画面の「追加できる項目」に並べる順）
	/// </summary>
	/// <remarks>
	/// お気に入りは、いつも評価の横に表示するため、単独の項目には含めない。
	/// </remarks>
	public static IReadOnlyList<string> DetailPaneItems {
		get;
	} = [
		DisplayItemIds.Preview,
		DisplayItemIds.FileName,
		DisplayItemIds.Rate,
		DisplayItemIds.FilePath,
		DisplayItemIds.CustomProperties,
		DisplayItemIds.TakenTime,
		DisplayItemIds.Camera,
		DisplayItemIds.Lens,
		DisplayItemIds.CreationTime,
		DisplayItemIds.ModifiedTime,
		DisplayItemIds.LastAccessTime,
		DisplayItemIds.LastViewedTime,
		DisplayItemIds.RegisteredTime,
		DisplayItemIds.FileSize,
		DisplayItemIds.Resolution,
		DisplayItemIds.Duration,
		DisplayItemIds.FileCount,
		DisplayItemIds.UsageCount,
		DisplayItemIds.Metadata,
		DisplayItemIds.Description,
		DisplayItemIds.Tags,
	];

	/// <summary>
	/// サムネイルの上に重ねられる項目の ID（設定画面の「追加できる項目」に並べる順）
	/// </summary>
	public static IReadOnlyList<string> OverlayItems {
		get;
	} = [
		DisplayItemIds.MediaType,
		DisplayItemIds.Duration,
		DisplayItemIds.FileCount,
		DisplayItemIds.Rate,
		DisplayItemIds.Favorite,
		DisplayItemIds.FileName,
		DisplayItemIds.DisplayTime,
		DisplayItemIds.Resolution,
		DisplayItemIds.FileSize,
		DisplayItemIds.UsageCount,
	];

	/// <summary>
	/// サムネイルの下に表示できる項目の ID（設定画面の「追加できる項目」に並べる順）
	/// </summary>
	public static IReadOnlyList<string> InfoItems {
		get;
	} = [
		DisplayItemIds.FileName,
		DisplayItemIds.Favorite,
		DisplayItemIds.DisplayTime,
		DisplayItemIds.Resolution,
		DisplayItemIds.Rate,
		DisplayItemIds.MediaType,
		DisplayItemIds.FileSize,
		DisplayItemIds.Duration,
		DisplayItemIds.FileCount,
		DisplayItemIds.UsageCount,
		DisplayItemIds.Tags,
		DisplayItemIds.Description,
		DisplayItemIds.FilePath,
		DisplayItemIds.TakenTime,
		DisplayItemIds.Camera,
		DisplayItemIds.Lens,
		DisplayItemIds.CreationTime,
		DisplayItemIds.ModifiedTime,
		DisplayItemIds.LastAccessTime,
		DisplayItemIds.LastViewedTime,
		DisplayItemIds.RegisteredTime,
	];

	/// <summary>
	/// ファイルのツールチップに表示できる項目の ID（設定画面の「追加できる項目」に並べる順）
	/// </summary>
	/// <remarks>
	/// 一覧の読み込みで取得済みの値だけで作れるように、サムネイルの下と同じ項目にする。
	/// </remarks>
	public static IReadOnlyList<string> ToolTipItems {
		get;
	} = InfoItems;

	/// <summary>
	/// ステータスバーに表示できる項目の ID（設定画面の「追加できる項目」に並べる順）
	/// </summary>
	/// <remarks>
	/// 一覧の読み込みで取得済みの値だけで作れるように、ツールチップと同じ項目にする。
	/// </remarks>
	public static IReadOnlyList<string> StatusBarItems {
		get;
	} = ToolTipItems;

	/// <summary>
	/// 詳細ペインに初期状態で表示する項目の ID（上から表示する順）
	/// </summary>
	public static IReadOnlyList<string> DefaultDetailPaneItems {
		get;
	} = [
		DisplayItemIds.Preview,
		DisplayItemIds.FileName,
		DisplayItemIds.Rate,
		DisplayItemIds.FilePath,
		DisplayItemIds.CustomProperties,
		DisplayItemIds.TakenTime,
		DisplayItemIds.Camera,
		DisplayItemIds.Lens,
		DisplayItemIds.CreationTime,
		DisplayItemIds.ModifiedTime,
		DisplayItemIds.LastAccessTime,
		DisplayItemIds.LastViewedTime,
		DisplayItemIds.RegisteredTime,
		DisplayItemIds.FileSize,
		DisplayItemIds.Resolution,
		DisplayItemIds.UsageCount,
		DisplayItemIds.Metadata,
		DisplayItemIds.Description,
		DisplayItemIds.Tags,
	];

	/// <summary>
	/// サムネイルの上に初期状態で重ねる項目と位置
	/// </summary>
	public static IReadOnlyList<OverlayItemPlacement> DefaultOverlayItems {
		get;
	} = [
		new(DisplayItemIds.MediaType, OverlayCorner.TopRight),
		new(DisplayItemIds.Duration, OverlayCorner.BottomRight),
		new(DisplayItemIds.FileCount, OverlayCorner.BottomRight),
	];

	/// <summary>
	/// サムネイルの下に初期状態で表示する項目の ID（行ごとに、左から表示する順）
	/// </summary>
	public static IReadOnlyList<IReadOnlyList<string>> DefaultInfoRows {
		get;
	} = [
		[DisplayItemIds.FileName, DisplayItemIds.Favorite],
		[DisplayItemIds.DisplayTime, DisplayItemIds.Resolution],
	];

	/// <summary>
	/// ファイルのツールチップに初期状態で表示する項目の ID（上から表示する順）
	/// </summary>
	public static IReadOnlyList<string> DefaultToolTipItems {
		get;
	} = [
		DisplayItemIds.FilePath,
		DisplayItemIds.DisplayTime,
		DisplayItemIds.Resolution,
	];

	/// <summary>
	/// ステータスバーに初期状態で表示する項目の ID（左から表示する順）
	/// </summary>
	public static IReadOnlyList<string> DefaultStatusBarItems {
		get;
	} = [
		DisplayItemIds.FileName,
		DisplayItemIds.DisplayTime,
		DisplayItemIds.Resolution,
		DisplayItemIds.Duration,
		DisplayItemIds.FileSize,
	];

	/// <summary>
	/// 保存した設定から、詳細ペインに表示する項目を決めます。タグは専用の領域に表示するため、常に最後に置きます。
	/// </summary>
	/// <param name="saved">保存した設定（初期状態の場合は <see langword="null"/>）</param>
	/// <returns>表示する項目の ID（上から表示する順）</returns>
	public static IReadOnlyList<string> ResolveDetailPaneItems(IReadOnlyList<DisplayItemEntry?>? saved) {
		if (saved is null) {
			return DefaultDetailPaneItems;
		}
		var items = SelectKnownItems(saved.Select(x => x?.Item), DetailPaneItems, [], allowsCustomProperty: false).ToArray();
		return [
			.. items.Where(x => x != DisplayItemIds.Tags),
			.. items.Where(x => x == DisplayItemIds.Tags),
		];
	}

	/// <summary>
	/// 保存した設定から、サムネイルの上に重ねる項目を決めます。知らない位置が保存されている項目は、初期状態と同じ右上に置きます。
	/// </summary>
	/// <param name="saved">保存した設定（初期状態の場合は <see langword="null"/>）</param>
	/// <returns>重ねる項目と位置（同じ位置の項目は上から表示する順）</returns>
	public static IReadOnlyList<OverlayItemPlacement> ResolveOverlayItems(IReadOnlyList<OverlayItemPlacement?>? saved) {
		if (saved is null) {
			return DefaultOverlayItems;
		}
		var usedItems = new HashSet<string>(StringComparer.Ordinal);
		return [
			.. saved
				.OfType<OverlayItemPlacement>()
				.Where(x => SelectKnownItems([x.Item], OverlayItems, usedItems, allowsCustomProperty: true).Any())
				.Select(x => Enum.IsDefined(x.Corner) ? x : x with { Corner = OverlayCorner.TopRight }),
		];
	}

	/// <summary>
	/// 保存した設定から、サムネイルの下に表示する項目を決めます。表示できる項目のない行は取り除きます。
	/// </summary>
	/// <param name="saved">保存した設定（初期状態の場合は <see langword="null"/>）</param>
	/// <returns>表示する項目の ID（行ごとに、左から表示する順）</returns>
	public static IReadOnlyList<IReadOnlyList<string>> ResolveInfoRows(IReadOnlyList<IReadOnlyList<DisplayItemEntry?>?>? saved) {
		if (saved is null) {
			return DefaultInfoRows;
		}
		var usedItems = new HashSet<string>(StringComparer.Ordinal);
		return [
			.. saved
				.Select(x => SelectKnownItems((x ?? []).Select(y => y?.Item), InfoItems, usedItems, allowsCustomProperty: true).ToArray())
				.Where(x => x.Length > 0),
		];
	}

	/// <summary>
	/// 保存した設定から、ファイルのツールチップに表示する項目を決めます。
	/// </summary>
	/// <param name="saved">保存した設定（初期状態の場合は <see langword="null"/>）</param>
	/// <returns>表示する項目の ID（上から表示する順）</returns>
	public static IReadOnlyList<string> ResolveToolTipItems(IReadOnlyList<DisplayItemEntry?>? saved) {
		return saved is null ? DefaultToolTipItems : [.. SelectKnownItems(saved.Select(x => x?.Item), ToolTipItems, [], allowsCustomProperty: true)];
	}

	/// <summary>
	/// 保存した設定から、ステータスバーに表示する項目を決めます。
	/// </summary>
	/// <param name="saved">保存した設定（初期状態の場合は <see langword="null"/>）</param>
	/// <returns>表示する項目の ID（左から表示する順）</returns>
	public static IReadOnlyList<string> ResolveStatusBarItems(IReadOnlyList<DisplayItemEntry?>? saved) {
		return saved is null ? DefaultStatusBarItems : [.. SelectKnownItems(saved.Select(x => x?.Item), StatusBarItems, [], allowsCustomProperty: true)];
	}

	/// <summary>
	/// 項目の表示名を取得します。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>表示名</returns>
	public static string GetName(string itemId, IStringProvider stringProvider) {
		return stringProvider.GetString(itemId switch {
			DisplayItemIds.Preview => "DisplayItem_Preview",
			DisplayItemIds.FileName => "DisplayItem_FileName",
			DisplayItemIds.Favorite => "SearchProperty_IsFavorite",
			DisplayItemIds.Rate => "SearchProperty_Rate",
			DisplayItemIds.FilePath => "DisplayItem_FilePath",
			DisplayItemIds.MediaType => "DisplayItem_MediaType",
			DisplayItemIds.DisplayTime => "DisplayItem_DisplayTime",
			DisplayItemIds.TakenTime => "Details_Property_TakenTime",
			DisplayItemIds.Camera => "Details_Property_Camera",
			DisplayItemIds.Lens => "Details_Property_Lens",
			DisplayItemIds.CreationTime => "Details_Property_CreationTime",
			DisplayItemIds.ModifiedTime => "Details_Property_ModifiedTime",
			DisplayItemIds.LastAccessTime => "Details_Property_LastAccessTime",
			DisplayItemIds.LastViewedTime => "Details_Property_LastViewedTime",
			DisplayItemIds.RegisteredTime => "Details_Property_RegisteredTime",
			DisplayItemIds.FileSize => "Details_Property_FileSize",
			DisplayItemIds.Resolution => "Details_Property_Resolution",
			DisplayItemIds.Duration => "SearchProperty_Duration",
			DisplayItemIds.FileCount => "DisplayItem_FileCount",
			DisplayItemIds.UsageCount => "Details_Property_UsageCount",
			DisplayItemIds.Metadata => "SearchToken_Kind_Metadata",
			DisplayItemIds.Description => "SearchProperty_Description",
			DisplayItemIds.Tags => "SearchToken_Kind_Tag",
			DisplayItemIds.CustomProperties => "DisplayItem_CustomProperties",
			_ => throw new ArgumentOutOfRangeException(nameof(itemId), itemId, "Unknown display item."),
		});
	}

	/// <summary>
	/// 項目の表示名を取得します。カスタムプロパティの項目の場合は、付けた名前になります。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	/// <returns>表示名</returns>
	public static string GetName(string itemId, IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		return DisplayItemIds.GetCustomPropertyId(itemId) is { } customPropertyId
			? customProperties.Find(customPropertyId)?.Name ?? GetName(DisplayItemIds.CustomProperties, stringProvider)
			: GetName(itemId, stringProvider);
	}

	/// <summary>
	/// 項目に対応する Segoe Fluent Icons のグリフを取得します。カスタムプロパティの項目の場合は、値の種類を表すアイコンになります。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	/// <returns>グリフ</returns>
	public static string GetIconGlyph(string itemId, CustomPropertiesManager customProperties) {
		if (DisplayItemIds.GetCustomPropertyId(itemId) is not { } customPropertyId) {
			return GetIconGlyph(itemId);
		}
		return customProperties.Find(customPropertyId) is { } definition
			? CustomPropertyTypeDisplay.GetIconGlyph(definition.ValueType)
			: GetIconGlyph(DisplayItemIds.CustomProperties);
	}

	/// <summary>
	/// 一覧のカード・ツールチップ・ステータスバーのどれかに、カスタムプロパティを表示する設定かどうかを判定します。
	/// </summary>
	/// <param name="config">表示する項目の設定</param>
	/// <returns>1 つでも表示する場合は <see langword="true"/></returns>
	public static bool UsesCustomProperties(DisplayItemsConfigModel config) {
		ArgumentNullException.ThrowIfNull(config);
		return ResolveOverlayItems(config.OverlayItems.Value).Any(x => DisplayItemIds.GetCustomPropertyId(x.Item) is not null)
			|| ResolveInfoRows(config.InfoRows.Value).Any(row => row.Any(x => DisplayItemIds.GetCustomPropertyId(x) is not null))
			|| ResolveToolTipItems(config.ToolTipItems.Value).Any(x => DisplayItemIds.GetCustomPropertyId(x) is not null)
			|| ResolveStatusBarItems(config.StatusBarItems.Value).Any(x => DisplayItemIds.GetCustomPropertyId(x) is not null);
	}

	/// <summary>
	/// 項目に対応する Segoe Fluent Icons のグリフを取得します。並べ替えとグループ化の同じ項目とそろえます。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <returns>グリフ</returns>
	public static string GetIconGlyph(string itemId) {
		return itemId switch {
			DisplayItemIds.Preview => "\uE8FF",
			DisplayItemIds.FileName => "\uE8AC",
			DisplayItemIds.Favorite => "\uEB51",
			DisplayItemIds.Rate => "\uE734",
			DisplayItemIds.FilePath => "\uE71B",
			DisplayItemIds.MediaType => "\uE8B9",
			DisplayItemIds.DisplayTime => "\uEC92",
			DisplayItemIds.TakenTime => "\uE722",
			DisplayItemIds.Camera => "\uE722",
			DisplayItemIds.Lens => "\uEE6F",
			DisplayItemIds.CreationTime => "\uE787",
			DisplayItemIds.ModifiedTime => "\uE823",
			DisplayItemIds.LastAccessTime => "\uE81C",
			DisplayItemIds.LastViewedTime => "\uE890",
			DisplayItemIds.RegisteredTime => "\uE8F1",
			DisplayItemIds.FileSize => "\uEDA2",
			DisplayItemIds.Resolution => "\uE740",
			DisplayItemIds.Duration => "\uE916",
			DisplayItemIds.FileCount => "\uE7C3",
			DisplayItemIds.UsageCount => "\uE9D2",
			DisplayItemIds.Metadata => "\uEA37",
			DisplayItemIds.Description => "\uE8E4",
			DisplayItemIds.Tags => "\uE8EC",
			DisplayItemIds.CustomProperties => "\uE9E9",
			_ => throw new ArgumentOutOfRangeException(nameof(itemId), itemId, "Unknown display item."),
		};
	}

	/// <summary>
	/// 保存した項目の中から、表示できるものだけを、重複を除いて元の順に取り出します。
	/// </summary>
	/// <param name="saved">保存した項目の ID</param>
	/// <param name="knownItems">表示できる項目の ID</param>
	/// <param name="usedItems">すでに使った項目の ID。取り出した項目を加える</param>
	/// <param name="allowsCustomProperty">1 つのカスタムプロパティを表す項目も表示できる場所かどうか</param>
	/// <returns>表示できる項目の ID</returns>
	private static IEnumerable<string> SelectKnownItems(IEnumerable<string?> saved, IReadOnlyList<string> knownItems, HashSet<string> usedItems, bool allowsCustomProperty) {
		foreach (var item in saved) {
			if (item is not null
				&& (knownItems.Contains(item) || (allowsCustomProperty && DisplayItemIds.GetCustomPropertyId(item) is not null))
				&& usedItems.Add(item)) {
				yield return item;
			}
		}
	}
}