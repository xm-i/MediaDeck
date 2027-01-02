using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.CustomProperties;
using MediaDeck.ViewModels.Panes.FilterPanes;
using MediaDeck.ViewModels.Panes.GroupPanes;
using MediaDeck.ViewModels.Panes.SortPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.ViewModels.Preferences.Config;
using MediaDeck.ViewModels.Tools;
using Microsoft.Extensions.DependencyInjection;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// スクリーンリーダーが読み上げる名前を検証するテスト。
/// 一覧の項目は、名前を指定していないと ViewModel の <c>ToString</c> が読み上げられます（#389）。
/// </summary>
public class AccessibleNameTests {
	private readonly StubStringProvider _strings = new();

	/// <summary>
	/// 検索条件は、画面で省略している部分も含めた内容になることを検証します。
	/// </summary>
	[Fact]
	public void SearchCondition_ReturnsFullText() {
		using var vm = new SearchConditionViewModel(new FolderSearchCondition { FolderPath = Path.Combine("photos", "2026", "summer") }, this._strings);

		vm.ToolTip.Value.ShouldNotBeEmpty();
		vm.ToString().ShouldBe(vm.ToolTip.Value);
	}

	/// <summary>
	/// 絞り込みの条件は、名前がないときは画面と同じ「無題」の文言になることを検証します。
	/// </summary>
	[Fact]
	public void FilteringCondition_ReturnsNameOrUntitled() {
		var filter = new FilterObject();
		using var model = new FilteringCondition(filter);
		using var vm = new FilteringConditionViewModel(model, Observable.Return(false), () => { }, this._strings, TestCustomProperties.CreateManager());

		vm.ToString().ShouldBe("FilterManager_Untitled");

		filter.DisplayName.Value = "旅行";
		vm.ToString().ShouldBe("旅行");
	}

	/// <summary>
	/// 並べ替えの条件は、名前がないときは画面と同じ「無題」の文言になることを検証します。
	/// </summary>
	[Fact]
	public void SortCondition_ReturnsNameOrUntitled() {
		using var services = new ServiceCollection().BuildServiceProvider();
		var sort = new SortObject(services);
		using var vm = new SortConditionViewModel(sort, this._strings, TestCustomProperties.CreateManager());

		vm.ToString().ShouldBe("SortManager_Untitled");

		sort.DisplayName.Value = "撮影日時";
		vm.ToString().ShouldBe("撮影日時");
	}

	/// <summary>
	/// グループの選択肢とグループの見出しは、表示している名前になることを検証します。
	/// </summary>
	[Fact]
	public void Group_ReturnsDisplayedName() {
		new GroupOptionViewModel(GroupKey.Rate, "評価", string.Empty).ToString().ShouldBe("評価");

		using var group = new MediaItemGroupViewModel("5", "2026年12月");
		group.ToString().ShouldBe("2026年12月");
	}

	/// <summary>
	/// カスタムプロパティの画面の一覧と選択肢は、表示している名前になることを検証します。
	/// </summary>
	[Fact]
	public void CustomProperty_ReturnsDisplayedName() {
		var choice = new CustomPropertyChoiceDefinition(1, "壁紙");
		var definition = new CustomPropertyDefinition(1, "用途", CustomPropertyValueType.Choice, false, null, null, CustomPropertyMediaTypes.None, CustomPropertyMediaTypes.None, [choice]);
		var typeOptions = CustomPropertyTypeOption.CreateAll(this._strings);
		using var vm = new CustomPropertyEditorViewModel(definition, typeOptions, TestCustomProperties.CreateManager(), this._strings, (_, _) => { });

		choice.ToString().ShouldBe("壁紙");
		typeOptions[0].ToString().ShouldBe(typeOptions[0].DisplayName);
		vm.ToString().ShouldBe("用途");
		vm.Choices.Select(x => x.ToString()).ShouldBe(["壁紙"]);
	}

	/// <summary>
	/// 既定の開き方の選択肢は、表示している名前になることを検証します。
	/// </summary>
	[Fact]
	public void ExecutionOpenMethod_ReturnsDisplayedName() {
		using var vm = new ExecutionOpenMethodViewModel("VLC");

		vm.ToString().ShouldBe("VLC");
	}

	/// <summary>
	/// 統計の行は、項目名に件数と補足が続き、補足がないときは余分な空白が付かないことを検証します。
	/// </summary>
	/// <param name="detail">補足。</param>
	/// <param name="expected">読み上げる名前。</param>
	[Theory]
	[InlineData("1.5 GB", "画像 120 1.5 GB")]
	[InlineData("", "画像 120")]
	public void StatisticsRow_ReturnsLabelCountAndDetail(string detail, string expected) {
		new StatisticsRow("画像", "120", detail, 1, []).AccessibleName.ShouldBe(expected);
	}
}