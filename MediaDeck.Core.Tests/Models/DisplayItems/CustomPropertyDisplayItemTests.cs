using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.DisplayItems;

/// <summary>
/// カスタムプロパティを「表示する項目」として出す処理（<see cref="DisplayItemCatalog"/> と <see cref="MediaCardItemFormatter"/>）の単体テスト。
/// </summary>
public sealed class CustomPropertyDisplayItemTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly CustomPropertiesManager _manager;
	private readonly StubStringProvider _strings = new();

	/// <summary>
	/// <see cref="CustomPropertyDisplayItemTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertyDisplayItemTests() {
		this._manager = TestCustomProperties.CreateManager(this._dbFactory);
	}

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._manager.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 設定に保存する項目の ID から、カスタムプロパティの ID だけを読み取れることを検証します。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <param name="expected">カスタムプロパティの ID</param>
	[Theory]
	[InlineData("CustomProperty:12", 12)]
	[InlineData("CustomProperty:", null)]
	[InlineData("CustomProperty:abc", null)]
	[InlineData("CustomProperty:-1", null)]
	[InlineData("CustomProperties", null)]
	[InlineData("FileName", null)]
	public void GetCustomPropertyId_ParsesOnlyCustomPropertyItems(string itemId, int? expected) {
		DisplayItemIds.GetCustomPropertyId(itemId).ShouldBe(expected);
		if (expected is { } id) {
			DisplayItemIds.CreateCustomPropertyItemId(id).ShouldBe(itemId);
		}
	}

	/// <summary>
	/// プロパティごとの項目は、カード・ツールチップ・ステータスバーでは使え、まとまりで出す詳細ペインでは無視することを検証します。
	/// </summary>
	[Fact]
	public void Resolve_AllowsCustomPropertyExceptOnDetailPane() {
		var itemId = DisplayItemIds.CreateCustomPropertyItemId(1);
		DisplayItemEntry[] saved = [new(itemId), new(DisplayItemIds.FileName), new(itemId)];

		DisplayItemCatalog.ResolveToolTipItems(saved).ShouldBe([itemId, DisplayItemIds.FileName]);
		DisplayItemCatalog.ResolveStatusBarItems(saved).ShouldBe([itemId, DisplayItemIds.FileName]);
		DisplayItemCatalog.ResolveInfoRows([saved]).ShouldHaveSingleItem().ShouldBe([itemId, DisplayItemIds.FileName]);
		DisplayItemCatalog.ResolveOverlayItems([new(itemId, OverlayCorner.TopLeft)]).ShouldHaveSingleItem().Item.ShouldBe(itemId);
		DisplayItemCatalog.ResolveDetailPaneItems(saved).ShouldBe([DisplayItemIds.FileName]);
	}

	/// <summary>
	/// カード・ツールチップ・ステータスバーのどこかに出しているときだけ、値を読み込む必要があると判定することを検証します。
	/// </summary>
	[Fact]
	public void UsesCustomProperties_ChecksEveryPlace() {
		DisplayItemEntry entry = new(DisplayItemIds.CreateCustomPropertyItemId(1));
		DisplayItemCatalog.UsesCustomProperties(new DisplayItemsConfigModel()).ShouldBeFalse();

		var config = new DisplayItemsConfigModel();
		config.DetailPaneItems.Value = [new(DisplayItemIds.CustomProperties)];
		DisplayItemCatalog.UsesCustomProperties(config).ShouldBeFalse();
		config.ToolTipItems.Value = [entry];
		DisplayItemCatalog.UsesCustomProperties(config).ShouldBeTrue();

		config = new DisplayItemsConfigModel();
		config.InfoRows.Value = [[entry]];
		DisplayItemCatalog.UsesCustomProperties(config).ShouldBeTrue();

		config = new DisplayItemsConfigModel();
		config.OverlayItems.Value = [new(entry.Item, OverlayCorner.TopLeft)];
		DisplayItemCatalog.UsesCustomProperties(config).ShouldBeTrue();

		config = new DisplayItemsConfigModel();
		config.StatusBarItems.Value = [entry];
		DisplayItemCatalog.UsesCustomProperties(config).ShouldBeTrue();
	}

	/// <summary>
	/// 設定画面には、付けた名前と種類のアイコンを出すことを検証します。
	/// </summary>
	[Fact]
	public async Task NameAndIcon_ComeFromDefinition() {
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var itemId = DisplayItemIds.CreateCustomPropertyItemId(price.Id);

		DisplayItemCatalog.GetName(itemId, this._strings, this._manager).ShouldBe("価格");
		DisplayItemCatalog.GetIconGlyph(itemId, this._manager).ShouldBe(CustomPropertyTypeDisplay.GetIconGlyph(CustomPropertyValueType.Number));
		DisplayItemCatalog.GetName(DisplayItemIds.FileName, this._strings, this._manager).ShouldBe("DisplayItem_FileName");

		// 削除された直後に描画されても、例外にしない
		await this._manager.DeleteAsync(price.Id);
		DisplayItemCatalog.GetName(itemId, this._strings, this._manager).ShouldBe("DisplayItem_CustomProperties");
		DisplayItemCatalog.GetIconGlyph(itemId, this._manager).ShouldBe(DisplayItemCatalog.GetIconGlyph(DisplayItemIds.CustomProperties));
	}

	/// <summary>
	/// カードとツールチップには「名前: 値」で出し、値のないファイルと削除したプロパティでは何も出さないことを検証します。
	/// </summary>
	[Fact]
	public async Task Format_ShowsNameAndValues() {
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text, isArray: true);
		var purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, false, "壁紙");
		var strings = new Mock<IStringProvider>();
		strings.Setup(x => x.GetString("SearchToken_ToolTipFormat", It.IsAny<object?[]>())).Returns((string _, object?[] args) => $"{args[0]}: {args[1]}");
		strings.Setup(x => x.GetString("Common_ListSeparator")).Returns(", ");
		var sut = new MediaCardItemFormatter(strings.Object, this._manager);
		var authorItem = DisplayItemIds.CreateCustomPropertyItemId(author.Id);
		var purposeItem = DisplayItemIds.CreateCustomPropertyItemId(purpose.Id);
		var file = Mock.Of<IMediaItemModel>(x => x.CustomPropertyValues == new CustomPropertyValueSet(new[] {
			new ValueTuple<int, CustomPropertyValue>(author.Id, CustomPropertyValue.FromText("山田")),
			new ValueTuple<int, CustomPropertyValue>(author.Id, CustomPropertyValue.FromText("佐藤")),
		}));

		sut.Format(authorItem, file).Text.ShouldBe("作者: 山田, 佐藤");
		sut.Format(purposeItem, file).Text.ShouldBeEmpty();
		sut.FormatToolTip([purposeItem, authorItem], file).ShouldBe("作者: 山田, 佐藤");
		sut.Format(authorItem, Mock.Of<IMediaItemModel>()).Text.ShouldBeEmpty();

		await this._manager.DeleteAsync(author.Id);
		sut.Format(authorItem, file).Text.ShouldBeEmpty();
	}
}