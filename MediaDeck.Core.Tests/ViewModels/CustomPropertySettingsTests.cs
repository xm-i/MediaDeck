using System.ComponentModel;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Models.Files.Sort;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.ViewModels.Preferences.Config;
using MediaDeck.ViewModels.Sort;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// 「表示する項目」と並べ替えの設定で、カスタムプロパティを選べることを検証するテスト。
/// </summary>
public sealed class CustomPropertySettingsTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly DisplayItemsConfigModel _displayItems = new();
	private readonly SearchDefinitionsConfigModel _searchDefinitions = TestCustomProperties.CreateSearchDefinitions();
	private readonly CustomPropertiesManager _manager;
	private readonly StubStringProvider _strings = new();

	/// <summary>
	/// <see cref="CustomPropertySettingsTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertySettingsTests() {
		this._manager = TestCustomProperties.CreateManager(this._dbFactory, this._searchDefinitions, this._displayItems);
	}

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._manager.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 「表示する項目」の候補に、詳細ペイン以外ではプロパティごとの項目が出て、設定の変更に開いたまま追従することを検証します。
	/// </summary>
	[Fact]
	public async Task DisplayItems_FollowDefinitions() {
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var itemId = DisplayItemIds.CreateCustomPropertyItemId(price.Id);
		using var sut = new DisplayItemsConfigPageViewModel(this._displayItems, this._strings, this._manager);
		sut.Places[0].AvailableItems.ShouldAllBe(x => x.ItemId != itemId);

		var toolTip = sut.Places[3];
		var available = toolTip.AvailableItems.Single(x => x.ItemId == itemId);
		(available.Name, available.Caption).ShouldBe(("価格", "DisplayItem_CustomProperties"));
		toolTip.AvailableItems.First(x => x.ItemId != itemId).Caption.ShouldBeEmpty();
		available.AddCommand.Execute(Unit.Default);
		this._displayItems.ToolTipItems.Value.ShouldNotBeNull()[^1].Item.ShouldBe(itemId);

		await this._manager.RenameAsync(price.Id, "購入価格");
		toolTip.Items.Single(x => x.ItemId == itemId).Name.ShouldBe("購入価格");
		sut.Places[1].AvailableItems.Single(x => x.ItemId == itemId).Name.ShouldBe("購入価格");
		sut.Places[4].AvailableItems.Single(x => x.ItemId == itemId).Name.ShouldBe("購入価格");

		await this._manager.DeleteAsync(price.Id);
		toolTip.Items.ShouldAllBe(x => x.ItemId != itemId);
		sut.Places[1].AvailableItems.ShouldAllBe(x => x.ItemId != itemId);
		this._displayItems.ToolTipItems.Value.ShouldNotBeNull().ShouldAllBe(x => x.Item != itemId);
	}

	/// <summary>
	/// プロパティの設定の変更は、カードにカスタムプロパティを出しているときだけ、カードの作り直しとして伝えることを検証します。
	/// </summary>
	[Fact]
	public async Task CardLayout_IsUpdatedOnlyWhenCustomPropertyIsShown() {
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var layouts = new List<MediaCardLayout>();
		var tagsManager = Mock.Of<ITagsManager>(x => x.Tags == new ObservableList<ITagModel>() && x.TagChanged == Observable.Empty<ITagModel>() && x.UsageCountChanged == Observable.Empty<Unit>());
		using var subscription = WrapViewerViewModel
			.CreateCardLayoutSource(this._displayItems, new MediaCardItemFormatter(this._strings, this._manager), tagsManager, this._manager)
			.Subscribe(layouts.Add);
		layouts.Clear();

		await this._manager.RenameAsync(price.Id, "購入価格");
		layouts.ShouldBeEmpty();

		this._displayItems.InfoRows.Value = [[new DisplayItemEntry(DisplayItemIds.CreateCustomPropertyItemId(price.Id))]];
		layouts.Clear();
		await this._manager.RenameAsync(price.Id, "価格");
		layouts.ShouldHaveSingleItem().ShowsCustomProperties.ShouldBeTrue();
	}

	/// <summary>
	/// 並べ替えの項目にカスタムプロパティを選べ、同じプロパティは 2 回追加できず、名前の変更が要約にも出ることを検証します。
	/// </summary>
	[Fact]
	public async Task SortKeys_IncludeCustomProperties() {
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		var keys = SortConditionEditorViewModel.CreateCandidateSortKeys(this._strings, this._manager.Definitions.CurrentValue).ToArray();
		keys[^2..].Select(x => (x.Key, x.CustomPropertyId, x.DisplayName)).ShouldBe([
			(SortItemKey.CustomProperty, price.Id, "価格"),
			(SortItemKey.CustomProperty, author.Id, "作者"),
		]);
		keys[..^2].ShouldAllBe(x => x.Key != SortItemKey.CustomProperty && x.CustomPropertyId == null && x.Caption == string.Empty);
		keys[^1].Caption.ShouldNotBeEmpty();

		using var candidates = new BindableReactiveProperty<IReadOnlyList<SortKeyOption>>(keys);
		var condition = this._searchDefinitions.AddSortCondition();
		using var sut = new SortConditionEditorViewModel(condition, this._strings, this._manager, candidates, SortConditionEditorViewModel.CreateDirectionOptions(this._strings), _ => { }, _ => { });
		sut.SelectedSortKey.Value = keys[^2];
		sut.AddSortItemCommand.CanExecute().ShouldBeTrue();
		sut.AddSortItemCommand.Execute(Unit.Default);
		sut.AddSortItemCommand.CanExecute().ShouldBeFalse();
		sut.SelectedSortKey.Value = keys[^1];
		sut.AddSortItemCommand.CanExecute().ShouldBeTrue();
		sut.AddSortItemCommand.Execute(Unit.Default);
		condition.SortItemObjects.Select(x => x.CustomPropertyId).ShouldBe([price.Id, author.Id]);

		// 向きを変えても、どのプロパティかは変わらない
		var direction = condition.SortItemObjects[0].Direction;
		sut.ToggleSortItemDirection(condition.SortItemObjects[0]);
		condition.SortItemObjects[0].Direction.ShouldNotBe(direction);
		condition.SortItemObjects[0].CustomPropertyId.ShouldBe(price.Id);

		await this._manager.RenameAsync(price.Id, "購入価格");
		IEnumerable<SortItemEditorViewModel> items = sut.SortItems;
		items.Select(x => x.KeyDisplayName.Value).ShouldBe(["購入価格", "作者"]);

		await this._manager.DeleteAsync(price.Id);
		condition.SortItemObjects.ShouldHaveSingleItem().CustomPropertyId.ShouldBe(author.Id);
	}

	/// <summary>
	/// 並べ替えの項目の名前とアイコンが、設定したプロパティのものになることを検証します。
	/// </summary>
	[Fact]
	public async Task SortDisplay_UsesDefinition() {
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var item = new SortItemObject { SortItemKey = SortItemKey.CustomProperty, Direction = ListSortDirection.Ascending, CustomPropertyId = price.Id };

		SortDisplayHelper.GetItemDisplayName(item, this._strings, this._manager).ShouldBe("価格");
		SortDisplayHelper.GetItemIconGlyph(item, this._manager).ShouldBe(CustomPropertyTypeDisplay.GetIconGlyph(CustomPropertyValueType.Number));
		item.CustomPropertyId = null;
		SortDisplayHelper.GetItemDisplayName(item, this._strings, this._manager).ShouldNotBeEmpty();
	}
}