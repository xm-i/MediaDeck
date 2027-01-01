using System.Reflection;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.DisplayItems;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.DisplayItems;

/// <summary>
/// <see cref="DisplayItemCatalog"/> と <see cref="DetailPaneSection"/> の単体テスト。
/// </summary>
public sealed class DisplayItemCatalogTests {
	/// <summary>
	/// 定義されているすべての項目の ID
	/// </summary>
	private static readonly string[] _allItemIds = [
		.. typeof(DisplayItemIds)
			.GetFields(BindingFlags.Public | BindingFlags.Static)
			.Select(x => x.GetRawConstantValue())
			.OfType<string>(),
	];

	/// <summary>
	/// すべての項目に重複のない名前とアイコンがあり、どこかの場所に表示できることを検証します。
	/// </summary>
	[Fact]
	public void AllItems_HaveNameAndIconAndPlace() {
		_allItemIds.Length.ShouldBe(24);
		_allItemIds.Distinct().Count().ShouldBe(24);
		_allItemIds.Select(x => DisplayItemCatalog.GetName(x, new StubStringProvider())).Distinct().Count().ShouldBe(24);
		_allItemIds.ShouldAllBe(x => DisplayItemCatalog.GetIconGlyph(x).Length == 1);
		DisplayItemCatalog.DetailPaneItems
			.Union(DisplayItemCatalog.OverlayItems)
			.Union(DisplayItemCatalog.InfoItems)
			.ShouldBe(_allItemIds, ignoreOrder: true);
	}

	/// <summary>
	/// 知らない項目の名前とアイコンは求められないことを検証します。
	/// </summary>
	[Fact]
	public void UnknownItem_Throws() {
		Should.Throw<ArgumentOutOfRangeException>(() => DisplayItemCatalog.GetName("Unknown", new StubStringProvider()));
		Should.Throw<ArgumentOutOfRangeException>(() => DisplayItemCatalog.GetIconGlyph("Unknown"));
	}

	/// <summary>
	/// 初期状態の項目は、その場所に表示できるものだけで重複がなく、保存した場合も同じ並びになることを検証します。
	/// </summary>
	[Fact]
	public void DefaultItems_AreValid() {
		DisplayItemCatalog.ResolveDetailPaneItems(ToEntries(DisplayItemCatalog.DefaultDetailPaneItems)).ShouldBe(DisplayItemCatalog.DefaultDetailPaneItems);
		DisplayItemCatalog.ResolveOverlayItems(DisplayItemCatalog.DefaultOverlayItems).ShouldBe(DisplayItemCatalog.DefaultOverlayItems);
		ToText(DisplayItemCatalog.ResolveInfoRows([.. DisplayItemCatalog.DefaultInfoRows.Select(ToEntries)])).ShouldBe("FileName,Favorite/DisplayTime,Resolution");
		DisplayItemCatalog.ResolveToolTipItems(ToEntries(DisplayItemCatalog.DefaultToolTipItems)).ShouldBe([DisplayItemIds.FilePath, DisplayItemIds.DisplayTime, DisplayItemIds.Resolution]);
		DisplayItemCatalog.ResolveStatusBarItems(ToEntries(DisplayItemCatalog.DefaultStatusBarItems))
			.ShouldBe([DisplayItemIds.FileName, DisplayItemIds.DisplayTime, DisplayItemIds.Resolution, DisplayItemIds.Duration, DisplayItemIds.FileSize]);
	}

	/// <summary>
	/// 設定がないときは初期状態になり、すべて外したときは空のままになることを検証します。
	/// </summary>
	[Fact]
	public void Resolve_DistinguishesDefaultFromEmpty() {
		DisplayItemCatalog.ResolveDetailPaneItems(null).ShouldBe(DisplayItemCatalog.DefaultDetailPaneItems);
		DisplayItemCatalog.ResolveOverlayItems(null).ShouldBe(DisplayItemCatalog.DefaultOverlayItems);
		DisplayItemCatalog.ResolveInfoRows(null).ShouldBe(DisplayItemCatalog.DefaultInfoRows);
		DisplayItemCatalog.ResolveToolTipItems(null).ShouldBe(DisplayItemCatalog.DefaultToolTipItems);
		DisplayItemCatalog.ResolveStatusBarItems(null).ShouldBe(DisplayItemCatalog.DefaultStatusBarItems);

		DisplayItemCatalog.ResolveDetailPaneItems([]).ShouldBeEmpty();
		DisplayItemCatalog.ResolveOverlayItems([]).ShouldBeEmpty();
		DisplayItemCatalog.ResolveInfoRows([]).ShouldBeEmpty();
		DisplayItemCatalog.ResolveToolTipItems([]).ShouldBeEmpty();
		DisplayItemCatalog.ResolveStatusBarItems([]).ShouldBeEmpty();
	}

	/// <summary>
	/// 詳細ペインでは、知らない項目・その場所に表示できない項目・重複を除き、タグを最後に置くことを検証します。
	/// </summary>
	[Fact]
	public void ResolveDetailPaneItems_RemovesInvalidItemsAndKeepsTagsLast() {
		DisplayItemCatalog
			.ResolveDetailPaneItems([null, .. ToEntries([DisplayItemIds.Tags, DisplayItemIds.Rate, "Unknown", null, DisplayItemIds.MediaType, DisplayItemIds.Favorite, DisplayItemIds.Rate, DisplayItemIds.FileName])])
			.ShouldBe([DisplayItemIds.Rate, DisplayItemIds.FileName, DisplayItemIds.Tags]);
	}

	/// <summary>
	/// サムネイルの上では、表示できない項目と重複を除き、知らない位置は右上にすることを検証します。
	/// </summary>
	[Fact]
	public void ResolveOverlayItems_RemovesInvalidItemsAndFixesCorner() {
		DisplayItemCatalog
			.ResolveOverlayItems([
				new(DisplayItemIds.Rate, OverlayCorner.BottomLeft),
				null,
				new(DisplayItemIds.Tags, OverlayCorner.TopLeft),
				new(DisplayItemIds.Rate, OverlayCorner.TopLeft),
				new(DisplayItemIds.FileSize, (OverlayCorner)99),
			])
			.ShouldBe([
				new OverlayItemPlacement(DisplayItemIds.Rate, OverlayCorner.BottomLeft),
				new OverlayItemPlacement(DisplayItemIds.FileSize, OverlayCorner.TopRight),
			]);
	}

	/// <summary>
	/// サムネイルの下では、行をまたいだ重複も除き、表示できる項目のない行を取り除くことを検証します。
	/// </summary>
	[Fact]
	public void ResolveInfoRows_RemovesInvalidItemsAndEmptyRows() {
		ToText(DisplayItemCatalog.ResolveInfoRows([
			ToEntries([DisplayItemIds.FileName, "Unknown", DisplayItemIds.FileSize]),
			null,
			ToEntries([DisplayItemIds.FileName, DisplayItemIds.Metadata]),
			[null, .. ToEntries([null, DisplayItemIds.Tags, DisplayItemIds.FileSize])],
		])).ShouldBe("FileName,FileSize/Tags");
	}

	/// <summary>
	/// ツールチップとステータスバーでは、知らない項目・表示できない項目・重複を除き、保存した順に並べることを検証します。
	/// </summary>
	[Fact]
	public void ResolveToolTipAndStatusBarItems_RemovesInvalidItems() {
		DisplayItemEntry?[] saved = [null, .. ToEntries([DisplayItemIds.Tags, "Unknown", null, DisplayItemIds.Metadata, DisplayItemIds.Favorite, DisplayItemIds.Tags, DisplayItemIds.FileName])];
		string[] expected = [DisplayItemIds.Tags, DisplayItemIds.Favorite, DisplayItemIds.FileName];

		DisplayItemCatalog.ResolveToolTipItems(saved).ShouldBe(expected);
		DisplayItemCatalog.ResolveStatusBarItems(saved).ShouldBe(expected);
	}

	/// <summary>
	/// 続けて並ぶ同じ見た目の項目だけをまとめ、専用の領域に表示するタグは含めないことを検証します。
	/// </summary>
	[Fact]
	public void DetailPaneSection_GroupsConsecutiveItems() {
		var sections = DetailPaneSection.Create([
			DisplayItemIds.Preview,
			DisplayItemIds.FileName,
			DisplayItemIds.Rate,
			DisplayItemIds.FileSize,
			DisplayItemIds.TakenTime,
			DisplayItemIds.Description,
			DisplayItemIds.Camera,
			DisplayItemIds.Metadata,
			DisplayItemIds.Tags,
		]);

		sections.Select(x => $"{x.Kind}:{string.Join(',', x.Items)}").ShouldBe([
			"Preview:Preview",
			"Heading:FileName,Rate",
			"Properties:FileSize,TakenTime",
			"Description:Description",
			"Properties:Camera",
			"Metadata:Metadata",
		]);
		DetailPaneSection.Create([DisplayItemIds.Tags]).ShouldBeEmpty();
	}

	/// <summary>
	/// 項目の ID を、設定に保存する形にします。
	/// </summary>
	/// <param name="itemIds">項目の ID（設定ファイルに値がない場合は <see langword="null"/>）</param>
	/// <returns>設定に保存する項目</returns>
	private static DisplayItemEntry[] ToEntries(IEnumerable<string?> itemIds) {
		return [.. itemIds.Select(x => new DisplayItemEntry(x!))];
	}

	/// <summary>
	/// 行ごとの項目を、比べやすい「項目,項目/項目」の形にします。
	/// </summary>
	/// <param name="rows">行ごとの項目の ID</param>
	/// <returns>つなげた文字列</returns>
	private static string ToText(IReadOnlyList<IReadOnlyList<string>> rows) {
		return string.Join('/', rows.Select(x => string.Join(',', x)));
	}
}