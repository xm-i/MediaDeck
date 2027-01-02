using System.ComponentModel;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using Microsoft.EntityFrameworkCore;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.CustomProperties;

/// <summary>
/// <see cref="CustomPropertiesManager"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class CustomPropertiesManagerTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly SearchDefinitionsConfigModel _searchDefinitions = TestCustomProperties.CreateSearchDefinitions();
	private readonly DisplayItemsConfigModel _displayItems = new();
	private readonly CustomPropertiesManager _sut;

	/// <summary>
	/// <see cref="CustomPropertiesManagerTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertiesManagerTests() {
		this._sut = TestCustomProperties.CreateManager(this._dbFactory, this._searchDefinitions, this._displayItems);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._sut.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 追加した順に並び、名前の前後の空白を除いて保存し、読み直しても同じ設定になることを検証します。
	/// </summary>
	[Fact]
	public async Task AddAsync_AppendsAndPersists() {
		var notified = new List<int>();
		using var subscription = this._sut.Definitions.Subscribe(x => notified.Add(x.Count));

		var author = (await this._sut.AddAsync(" 作者 ", CustomPropertyValueType.Text)).ShouldNotBeNull();
		await this._sut.AddAsync("価格", CustomPropertyValueType.Number);

		author.Name.ShouldBe("作者");
		author.IsArray.ShouldBeFalse();
		notified.ShouldBe([0, 1, 2]);
		using var reloaded = TestCustomProperties.CreateManager(this._dbFactory);
		await reloaded.InitializeAsync();
		reloaded.Definitions.CurrentValue.Select(x => (x.Name, x.ValueType)).ShouldBe([("作者", CustomPropertyValueType.Text), ("価格", CustomPropertyValueType.Number)]);
	}

	/// <summary>
	/// 空の名前と、英字の大文字小文字だけが違う同じ名前は使えず、設定が変わらないことを検証します。
	/// </summary>
	[Fact]
	public async Task Names_MustBeUniqueAndNotEmpty() {
		var author = await TestCustomProperties.AddPropertyAsync(this._sut, "Author", CustomPropertyValueType.Text);
		await TestCustomProperties.AddPropertyAsync(this._sut, "Price", CustomPropertyValueType.Number);

		(await this._sut.AddAsync("author", CustomPropertyValueType.Text)).ShouldBeNull();
		(await this._sut.AddAsync("  ", CustomPropertyValueType.Text)).ShouldBeNull();
		(await this._sut.RenameAsync(author.Id, "price")).ShouldBe(CustomPropertyNameValidationResult.Duplicate);
		(await this._sut.RenameAsync(author.Id, string.Empty)).ShouldBe(CustomPropertyNameValidationResult.Empty);
		(await this._sut.RenameAsync(author.Id, "AUTHOR")).ShouldBe(CustomPropertyNameValidationResult.Valid);

		this._sut.Definitions.CurrentValue.Select(x => x.Name).ShouldBe(["AUTHOR", "Price"]);
		CustomPropertiesManager.CreateUniqueName("price", ["Price", "price (2)"]).ShouldBe("price (3)");
		CustomPropertiesManager.CreateUniqueName("新規", []).ShouldBe("新規");
	}

	/// <summary>
	/// 値の入ったファイルがある間は種類を変えられず、値がなければ変えられることを検証します。
	/// 種類を戻したときのために、選択肢と範囲は残ります。
	/// </summary>
	[Fact]
	public async Task SetValueTypeAsync_IsRejectedOnlyWhileValuesExist() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var editor = TestCustomProperties.CreateEditor(this._dbFactory);
		var purpose = await TestCustomProperties.AddPropertyAsync(this._sut, "用途", CustomPropertyValueType.Choice, isArray: true, "壁紙", "印刷");
		await editor.SetAsync([1], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[0].Id));

		(await this._sut.SetValueTypeAsync(purpose.Id, CustomPropertyValueType.Boolean)).ShouldBeFalse();
		this._sut.Find(purpose.Id)!.ValueType.ShouldBe(CustomPropertyValueType.Choice);

		await editor.ClearAsync([1], purpose.Id);
		(await this._sut.SetValueTypeAsync(purpose.Id, CustomPropertyValueType.Boolean)).ShouldBeTrue();
		// はい・いいえは、複数の値を入れられない
		this._sut.Find(purpose.Id)!.IsArray.ShouldBeFalse();
		(await this._sut.SetIsArrayAsync(purpose.Id, true)).ShouldBeFalse();

		(await this._sut.SetValueTypeAsync(purpose.Id, CustomPropertyValueType.Choice)).ShouldBeTrue();
		this._sut.Find(purpose.Id)!.Choices.Select(x => x.Name).ShouldBe(["壁紙", "印刷"]);
	}

	/// <summary>
	/// 2 つ以上の値が入ったファイルがある間だけ、複数の値をオフにできないことを検証します。
	/// </summary>
	[Fact]
	public async Task SetIsArrayAsync_IsRejectedWhileFileHasMultipleValues() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var editor = TestCustomProperties.CreateEditor(this._dbFactory);
		var author = await TestCustomProperties.AddPropertyAsync(this._sut, "作者", CustomPropertyValueType.Text, isArray: true);
		await editor.AddAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		await editor.AddAsync([1], author.Id, CustomPropertyValue.FromText("佐藤"));

		(await this._sut.SetIsArrayAsync(author.Id, false)).ShouldBeFalse();
		this._sut.Find(author.Id)!.IsArray.ShouldBeTrue();

		await editor.RemoveAsync([1], author.Id, CustomPropertyValue.FromText("佐藤"));
		(await this._sut.SetIsArrayAsync(author.Id, false)).ShouldBeTrue();
		this._sut.Find(author.Id)!.IsArray.ShouldBeFalse();
	}

	/// <summary>
	/// 範囲は片方だけでも決められ、最小と最大が逆の範囲は保存しないことを検証します。
	/// </summary>
	[Fact]
	public async Task SetRangeAsync_RejectsReversedRange() {
		var price = await TestCustomProperties.AddPropertyAsync(this._sut, "価格", CustomPropertyValueType.Number);

		(await this._sut.SetRangeAsync(price.Id, 0, null)).ShouldBeTrue();
		this._sut.Find(price.Id)!.IsInRange(-1).ShouldBeFalse();
		this._sut.Find(price.Id)!.IsInRange(1e9).ShouldBeTrue();
		(await this._sut.SetRangeAsync(price.Id, 10, 5)).ShouldBeFalse();
		this._sut.Find(price.Id)!.MinValue.ShouldBe(0);
		(await this._sut.SetRangeAsync(price.Id, 5, 5)).ShouldBeTrue();
		this._sut.Find(price.Id)!.IsInRange(5).ShouldBeTrue();
	}

	/// <summary>
	/// 値がなくても入力欄を表示する種類は、最初は 1 つも選ばれておらず、1 つずつ変えてもほかの種類は変わらず、読み直しても残ることを検証します。
	/// </summary>
	[Fact]
	public async Task SetInputMediaTypeAsync_ChangesOnlyThatType() {
		var author = await TestCustomProperties.AddPropertyAsync(this._sut, "作者", CustomPropertyValueType.Text);
		var price = await TestCustomProperties.AddPropertyAsync(this._sut, "価格", CustomPropertyValueType.Number);
		author.InputMediaTypes.ShouldBe(CustomPropertyMediaTypes.None);

		(await this._sut.SetInputMediaTypeAsync(author.Id, MediaType.Video, true)).ShouldBeTrue();
		(await this._sut.SetInputMediaTypeAsync(author.Id, MediaType.FolderGroup, true)).ShouldBeTrue();
		(await this._sut.SetInputMediaTypeAsync(author.Id, MediaType.Pdf, true)).ShouldBeTrue();
		(await this._sut.SetInputMediaTypeAsync(author.Id, MediaType.Video, false)).ShouldBeTrue();

		using var reloaded = TestCustomProperties.CreateManager(this._dbFactory);
		await reloaded.InitializeAsync();
		foreach (var manager in new[] { this._sut, reloaded }) {
			manager.Find(author.Id)!.InputMediaTypes.ShouldBe(CustomPropertyMediaTypes.Pdf | CustomPropertyMediaTypes.FolderGroup);
			manager.Find(price.Id)!.InputMediaTypes.ShouldBe(CustomPropertyMediaTypes.None);
		}
	}

	/// <summary>
	/// 値を入れられる種類は、最初はすべてで、1 つずつ変えてもほかの種類と入力欄をいつも表示する種類は変わらず、読み直しても残ることを検証します。
	/// </summary>
	[Fact]
	public async Task SetAvailableMediaTypeAsync_ChangesOnlyThatType() {
		var author = await TestCustomProperties.AddPropertyAsync(this._sut, "作者", CustomPropertyValueType.Text);
		var price = await TestCustomProperties.AddPropertyAsync(this._sut, "価格", CustomPropertyValueType.Number);
		await this._sut.SetInputMediaTypeAsync(author.Id, MediaType.Video, true);
		author.UnavailableMediaTypes.ShouldBe(CustomPropertyMediaTypes.None);

		(await this._sut.SetAvailableMediaTypeAsync(author.Id, MediaType.Video, false)).ShouldBeTrue();
		(await this._sut.SetAvailableMediaTypeAsync(author.Id, MediaType.Pdf, false)).ShouldBeTrue();
		(await this._sut.SetAvailableMediaTypeAsync(author.Id, MediaType.FolderGroup, false)).ShouldBeTrue();
		(await this._sut.SetAvailableMediaTypeAsync(author.Id, MediaType.Pdf, true)).ShouldBeTrue();

		using var reloaded = TestCustomProperties.CreateManager(this._dbFactory);
		await reloaded.InitializeAsync();
		foreach (var manager in new[] { this._sut, reloaded }) {
			manager.Find(author.Id)!.UnavailableMediaTypes.ShouldBe(CustomPropertyMediaTypes.Video | CustomPropertyMediaTypes.FolderGroup);
			manager.Find(author.Id)!.InputMediaTypes.ShouldBe(CustomPropertyMediaTypes.Video);
			manager.Find(price.Id)!.UnavailableMediaTypes.ShouldBe(CustomPropertyMediaTypes.None);
		}
	}

	/// <summary>
	/// プロパティと選択肢の並び替えが保存され、範囲の外への移動は無視されることを検証します。
	/// </summary>
	[Fact]
	public async Task Move_ReordersPropertiesAndChoices() {
		var a = await TestCustomProperties.AddPropertyAsync(this._sut, "A", CustomPropertyValueType.Choice, isArray: false, "1", "2", "3");
		await TestCustomProperties.AddPropertyAsync(this._sut, "B", CustomPropertyValueType.Text);
		await TestCustomProperties.AddPropertyAsync(this._sut, "C", CustomPropertyValueType.Text);

		await this._sut.MoveAsync(a.Id, 2);
		await this._sut.MoveAsync(a.Id, 3);
		await this._sut.MoveAsync(a.Id, -1);
		await this._sut.MoveChoiceAsync(a.Id, a.Choices[2].Id, 0);

		using var reloaded = TestCustomProperties.CreateManager(this._dbFactory);
		await reloaded.InitializeAsync();
		reloaded.Definitions.CurrentValue.Select(x => x.Name).ShouldBe(["B", "C", "A"]);
		reloaded.Find(a.Id)!.Choices.Select(x => x.Name).ShouldBe(["3", "1", "2"]);
	}

	/// <summary>
	/// 選択肢の名前を変えても、選んだファイルの値はそのままで、削除するとその選択肢だけが外れることを検証します。
	/// </summary>
	[Fact]
	public async Task Choices_RenameKeepsValues_DeleteRemovesOnlyThatChoice() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		var editor = TestCustomProperties.CreateEditor(this._dbFactory);
		var purpose = await TestCustomProperties.AddPropertyAsync(this._sut, "用途", CustomPropertyValueType.Choice, isArray: true, "壁紙", "印刷");
		var (wallpaper, print) = (purpose.Choices[0].Id, purpose.Choices[1].Id);
		await editor.AddAsync([1, 2], purpose.Id, CustomPropertyValue.FromChoice(wallpaper));
		await editor.AddAsync([1], purpose.Id, CustomPropertyValue.FromChoice(print));

		(await this._sut.AddChoiceAsync(purpose.Id, "壁紙")).ShouldBeNull();
		(await this._sut.RenameChoiceAsync(purpose.Id, print, "壁紙")).ShouldBe(CustomPropertyNameValidationResult.Duplicate);
		(await this._sut.RenameChoiceAsync(purpose.Id, print, "プリント")).ShouldBe(CustomPropertyNameValidationResult.Valid);
		var usage = await this._sut.GetUsageAsync(purpose.Id);
		usage.FileCount.ShouldBe(2);
		usage.MultipleValueFileCount.ShouldBe(1);
		usage.ChoiceFileCounts.ShouldBe(new Dictionary<int, int> { [wallpaper] = 2, [print] = 1 }, ignoreOrder: true);

		await this._sut.DeleteChoiceAsync(wallpaper);

		this._sut.Find(purpose.Id)!.Choices.ShouldHaveSingleItem().Name.ShouldBe("プリント");
		(await this._sut.GetUsageAsync(purpose.Id)).FileCount.ShouldBe(1);
	}

	/// <summary>
	/// 削除すると値と選択肢も消え、並べ替え条件と、表示する項目の 5 つの場所のうち使っていた場所から取り除かれることを検証します。
	/// </summary>
	[Fact]
	public async Task DeleteAsync_RemovesValuesAndSettings() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var price = await TestCustomProperties.AddPropertyAsync(this._sut, "価格", CustomPropertyValueType.Number);
		var other = await TestCustomProperties.AddPropertyAsync(this._sut, "作者", CustomPropertyValueType.Text);
		await TestCustomProperties.CreateEditor(this._dbFactory).SetAsync([1], price.Id, CustomPropertyValue.FromNumber(100));
		var priceItem = DisplayItemIds.CreateCustomPropertyItemId(price.Id);
		var otherItem = DisplayItemIds.CreateCustomPropertyItemId(other.Id);
		this._displayItems.OverlayItems.Value = [new(priceItem, OverlayCorner.TopLeft), new(DisplayItemIds.Rate, OverlayCorner.TopRight)];
		this._displayItems.InfoRows.Value = [[new(priceItem)], [new(priceItem), new(otherItem)]];
		this._displayItems.ToolTipItems.Value = [new(DisplayItemIds.FilePath), new(priceItem)];
		this._displayItems.StatusBarItems.Value = [new(priceItem), new(DisplayItemIds.FileName), new(otherItem)];
		var condition = this._searchDefinitions.AddSortCondition();
		condition.AddSortItemObject(SortItemKey.CustomProperty, ListSortDirection.Ascending, price.Id);
		condition.AddSortItemObject(SortItemKey.CustomProperty, ListSortDirection.Ascending, other.Id);
		condition.AddSortItemObject(SortItemKey.Rate, ListSortDirection.Descending);

		await this._sut.DeleteAsync(price.Id);

		this._sut.Definitions.CurrentValue.ShouldHaveSingleItem().Id.ShouldBe(other.Id);
		await using var db = this._dbFactory.CreateDbContext();
		(await db.MediaItemCustomProperties.CountAsync()).ShouldBe(0);
		this._displayItems.OverlayItems.Value.ShouldNotBeNull().Select(x => x.Item).ShouldBe([DisplayItemIds.Rate]);
		this._displayItems.InfoRows.Value.ShouldNotBeNull().Select(x => string.Join(',', x.Select(y => y.Item))).ShouldBe([otherItem]);
		this._displayItems.ToolTipItems.Value.ShouldNotBeNull().Select(x => x.Item).ShouldBe([DisplayItemIds.FilePath]);
		this._displayItems.StatusBarItems.Value.ShouldNotBeNull().Select(x => x.Item).ShouldBe([DisplayItemIds.FileName, otherItem]);
		condition.SortItemObjects.Select(x => (x.SortItemKey, x.CustomPropertyId)).ShouldBe([(SortItemKey.CustomProperty, other.Id), (SortItemKey.Rate, null)]);
	}

	/// <summary>
	/// 詳細ペインの並びを変えている人が最初のプロパティを作ったときだけ、タグの上に欄を足すことを検証します。
	/// </summary>
	[Fact]
	public async Task AddAsync_FirstProperty_AddsDetailPaneItemOnce() {
		this._displayItems.DetailPaneItems.Value = [new DisplayItemEntry(DisplayItemIds.FileName), new DisplayItemEntry(DisplayItemIds.Tags), new DisplayItemEntry(DisplayItemIds.FileSize)];

		await this._sut.AddAsync("作者", CustomPropertyValueType.Text);
		this._displayItems.DetailPaneItems.Value.Select(x => x.Item).ShouldBe([DisplayItemIds.FileName, DisplayItemIds.FileSize, DisplayItemIds.CustomProperties, DisplayItemIds.Tags]);

		// 自分で外したあとに 2 つ目を作っても、勝手に戻さない
		this._displayItems.DetailPaneItems.Value = [new DisplayItemEntry(DisplayItemIds.FileName)];
		await this._sut.AddAsync("価格", CustomPropertyValueType.Number);
		this._displayItems.DetailPaneItems.Value.ShouldHaveSingleItem();
	}

	/// <summary>
	/// 並びを変えていない場合は、既定の並びに欄が含まれるため、設定を書き換えないことを検証します。
	/// </summary>
	[Fact]
	public async Task AddAsync_DefaultDetailPane_KeepsSettingUnset() {
		await this._sut.AddAsync("作者", CustomPropertyValueType.Text);

		this._displayItems.DetailPaneItems.Value.ShouldBeNull();
	}

	/// <summary>
	/// すでに削除されたプロパティを変えようとしても、例外にならず何も起きないことを検証します。
	/// </summary>
	[Fact]
	public async Task DeletedProperty_ChangesAreIgnored() {
		var author = await TestCustomProperties.AddPropertyAsync(this._sut, "作者", CustomPropertyValueType.Text);
		await this._sut.DeleteAsync(author.Id);

		(await this._sut.RenameAsync(author.Id, "著者")).ShouldBe(CustomPropertyNameValidationResult.Valid);
		(await this._sut.SetValueTypeAsync(author.Id, CustomPropertyValueType.Number)).ShouldBeFalse();
		(await this._sut.SetIsArrayAsync(author.Id, true)).ShouldBeFalse();
		(await this._sut.SetRangeAsync(author.Id, 0, 1)).ShouldBeFalse();
		(await this._sut.SetInputMediaTypeAsync(author.Id, MediaType.Image, true)).ShouldBeFalse();
		(await this._sut.SetAvailableMediaTypeAsync(author.Id, MediaType.Image, false)).ShouldBeFalse();
		(await this._sut.AddChoiceAsync(author.Id, "壁紙")).ShouldBeNull();
		await this._sut.MoveAsync(author.Id, 0);
		await this._sut.DeleteAsync(author.Id);
		await this._sut.DeleteChoiceAsync(1);

		this._sut.Definitions.CurrentValue.ShouldBeEmpty();
		(await this._sut.GetUsageAsync(author.Id)).FileCount.ShouldBe(0);
	}
}