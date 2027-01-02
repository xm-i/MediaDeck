using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.Files.Sort;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Sort;

/// <summary>
/// <see cref="SortDisplayHelper"/> の単体テスト。
/// </summary>
public sealed class SortDisplayHelperTests {
	/// <summary>
	/// 作り付けのソートキーが 1 つずつすべて画面に並び、ランダムが最後になることを検証します。
	/// 列挙値を足して表示の順に入れ忘れると、画面で選べなくなる。
	/// </summary>
	[Fact]
	public void KeyDisplayOrder_ContainsEveryBuiltInKeyOnce() {
		SortDisplayHelper.KeyDisplayOrder.ShouldBe(
			Enum.GetValues<SortItemKey>().Where(x => x != SortItemKey.CustomProperty),
			ignoreOrder: true);
		SortDisplayHelper.KeyDisplayOrder[^1].ShouldBe(SortItemKey.Random);
	}

	/// <summary>
	/// 作り付けのソートキーのアイコンが、既定のアイコンのままになっていないことを検証します。
	/// </summary>
	[Fact]
	public void GetKeyIconGlyph_IsDefinedForEveryBuiltInKey() {
		var defaultGlyph = SortDisplayHelper.GetKeyIconGlyph((SortItemKey)9999);

		SortDisplayHelper.KeyDisplayOrder.ShouldAllBe(x => SortDisplayHelper.GetKeyIconGlyph(x) != defaultGlyph);
	}
}