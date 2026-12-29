using System.ComponentModel;
using MediaDeck.Composition.Enum;
using MediaDeck.WebViewer.Media;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerSortCatalog"/> の単体テスト。
/// </summary>
public sealed class WebViewerSortCatalogTests {
	/// <summary>
	/// アプリ本体のソート条件をその並び順で返し、キーのない条件と、まだ対応していないカスタムプロパティを使う条件は除くことを検証します。
	/// </summary>
	[Fact]
	public void GetOptions_ReturnsAppSortConditionsWithKeys() {
		var definitions = TestConfigModelFactory.Create().SearchDefinitions;
		var custom = definitions.AddSortCondition();
		custom.DisplayName.Value = "custom";
		custom.AddSortItemObject(SortItemKey.Rate, ListSortDirection.Descending);
		custom.AddSortItemObject(SortItemKey.FileSize, ListSortDirection.Ascending);
		var empty = definitions.AddSortCondition();
		var customProperty = definitions.AddSortCondition();
		customProperty.AddSortItemObject(SortItemKey.Rate, ListSortDirection.Descending);
		customProperty.AddSortItemObject(SortItemKey.CustomProperty, ListSortDirection.Descending, 1);
		var sut = new WebViewerSortCatalog(definitions);

		var options = sut.GetOptions();

		options.Select(x => x.Id).ShouldBe(definitions.SortConditions.Where(x => x != empty && x != customProperty).Select(x => x.Id));
		sut.FindKeys(custom.Id).ShouldBe([new WebViewerSortKey(SortItemKey.Rate, ListSortDirection.Descending), new WebViewerSortKey(SortItemKey.FileSize, ListSortDirection.Ascending)]);
		sut.FindKeys(empty.Id).ShouldBeEmpty();
		sut.FindKeys(Guid.NewGuid()).ShouldBeEmpty();
	}
}