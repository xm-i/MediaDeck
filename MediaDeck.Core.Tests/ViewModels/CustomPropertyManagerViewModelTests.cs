using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.ViewModels.CustomProperties;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="CustomPropertyManagerViewModel"/> と、プロパティごとの <see cref="CustomPropertyEditorViewModel"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class CustomPropertyManagerViewModelTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly UiThreadSynchronizationContext _uiThread = new();
	private readonly CustomPropertiesManager _manager;
	private readonly CustomPropertyValueEditor _editor;

	/// <summary>
	/// <see cref="CustomPropertyManagerViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertyManagerViewModelTests() {
		this._manager = TestCustomProperties.CreateManager(this._dbFactory);
		this._editor = TestCustomProperties.CreateEditor(this._dbFactory);
	}

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._manager.Dispose();
		this._uiThread.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 追加したプロパティは、重複しない名前が付いて選ばれ、すぐ名前を入力できることを検証します。
	/// </summary>
	[Fact]
	public async Task AddCommand_AddsAndSelectsWithUniqueName() {
		await this._uiThread;
		using var sut = this.CreateSut();
		sut.ShowsEmptyMessage.Value.ShouldBeTrue();
		await TestCustomProperties.AddPropertyAsync(this._manager, "CustomPropertyManager_NewPropertyName", CustomPropertyValueType.Number);
		(sut.HasCurrentItem.Value, sut.ShowsEmptyMessage.Value, sut.ShowsSelectMessage.Value).ShouldBe((false, false, true));
		var added = sut.Added.FirstAsync().WaitAsync(TestTimeouts.Wait);

		sut.AddCommand.Execute(Unit.Default);
		await added;

		this._manager.Definitions.CurrentValue.Select(x => x.Name).ShouldBe(["CustomPropertyManager_NewPropertyName", "CustomPropertyManager_NewPropertyName (2)"]);
		sut.CurrentItem.Value.ShouldBeSameAs(GetItems(sut)[1]);
		(sut.ItemCount.Value, sut.HasCurrentItem.Value, sut.ShowsSelectMessage.Value, sut.SelectsName).ShouldBe((2, true, false, true));
	}

	/// <summary>
	/// 名前は入力が止まると保存し、空や重複の間は理由を示して保存しないことを検証します。
	/// </summary>
	[Fact]
	public async Task Name_IsSavedAfterTypingAndRejectsDuplicate() {
		await this._uiThread;
		await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		using var sut = this.CreateSut();
		var name = GetItems(sut)[1].Name;

		name.Text.Value = "作者";
		(name.ErrorMessage.Value, name.HasError.Value).ShouldBe(("CustomPropertyManager_NameDuplicateError", true));
		await name.CommitAsync();
		name.Text.Value = " ";
		name.ErrorMessage.Value.ShouldBe("CustomPropertyManager_NameEmptyError");
		await name.CommitAsync();
		this._manager.Find(price.Id)!.Name.ShouldBe("価格");

		// 確定の操作をしなくても、入力が止まれば保存される
		name.Text.Value = "購入価格";
		name.HasError.Value.ShouldBeFalse();
		await WaitUntilAsync(() => this._manager.Find(price.Id)!.Name == "購入価格");
		await WaitUntilAsync(() => GetItems(sut)[1].DisplayName.Value == "購入価格");
	}

	/// <summary>
	/// 画面を閉じるときに、入力の途中の名前と範囲を保存することを検証します。
	/// </summary>
	[Fact]
	public async Task CommitAsync_SavesPendingInput() {
		await this._uiThread;
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		using var sut = this.CreateSut();
		GetItems(sut)[0].Name.Text.Value = "購入価格";
		GetItems(sut)[0].MaxText.Value = "1000";

		await sut.CommitAsync();

		var saved = this._manager.Find(price.Id)!;
		(saved.Name, saved.MinValue, saved.MaxValue).ShouldBe(("購入価格", null, 1000d));
	}

	/// <summary>
	/// 値が入っているプロパティは種類を変えられず、理由と件数を示し、値がなくなると変えられることを検証します。
	/// </summary>
	[Fact]
	public async Task ValueType_IsLockedWhileFilesHaveValue() {
		await this._uiThread;
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await this._editor.SetAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		using var sut = this.CreateSut();
		var item = GetItems(sut)[0];
		await WaitUntilAsync(() => item.UsageText.Value.Length > 0);
		(item.CanChangeType.Value, item.TypeNote.Value, item.UsageText.Value).ShouldBe((false, "CustomPropertyManager_TypeLockedNote", "CustomPropertyManager_UsageFormat"));

		// 詳細ペインで値を消すと、開いたままの画面でも変えられるようになる
		await this._editor.ClearAsync([1], author.Id);
		await WaitUntilAsync(() => item.CanChangeType.Value);
		(item.TypeNote.Value, item.UsageText.Value).ShouldBe(("CustomPropertyManager_TypeNote", "CustomPropertyManager_NoUsage"));

		item.SelectedType.Value = item.TypeOptions.First(x => x.ValueType == CustomPropertyValueType.Number);
		await WaitUntilAsync(() => this._manager.Find(author.Id)!.ValueType == CustomPropertyValueType.Number && item.ShowsRange.Value);
		(item.ShowsChoices.Value, item.ShowsIsArray.Value).ShouldBe((false, true));
	}

	/// <summary>
	/// 画面の表示より先に値が入っていた場合、種類の変更は保存されず、表示を元に戻すことを検証します。
	/// </summary>
	[Fact]
	public async Task ValueType_RejectedChange_IsReverted() {
		await this._uiThread;
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await this._editor.SetAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		using var sut = this.CreateSut();
		var item = GetItems(sut)[0];

		item.SelectedType.Value = item.TypeOptions.First(x => x.ValueType == CustomPropertyValueType.Date);

		await WaitUntilAsync(() => item.SelectedType.Value?.ValueType == CustomPropertyValueType.Text);
		this._manager.Find(author.Id)!.ValueType.ShouldBe(CustomPropertyValueType.Text);
	}

	/// <summary>
	/// 2 つ以上の値が入ったファイルがある間は、複数の値をオフにできないことを検証します。
	/// </summary>
	[Fact]
	public async Task IsArray_IsLockedWhileFileHasMultipleValues() {
		await this._uiThread;
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text, isArray: true);
		await this._editor.AddAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		await this._editor.AddAsync([1], author.Id, CustomPropertyValue.FromText("佐藤"));
		using var sut = this.CreateSut();
		var item = GetItems(sut)[0];
		await WaitUntilAsync(() => item.IsArrayNote.Value == "CustomPropertyManager_IsArrayLockedNote");
		item.CanChangeIsArray.Value.ShouldBeFalse();

		await this._editor.RemoveAsync([1], author.Id, CustomPropertyValue.FromText("佐藤"));
		await WaitUntilAsync(() => item.CanChangeIsArray.Value);
		item.IsArray.Value = false;

		await WaitUntilAsync(() => !this._manager.Find(author.Id)!.IsArray);
	}

	/// <summary>
	/// 範囲は、数値でない入力と最小と最大が逆の入力で理由を示して保存せず、直すと保存することを検証します。
	/// </summary>
	[Fact]
	public async Task Range_ShowsReasonUntilValid() {
		await this._uiThread;
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		using var sut = this.CreateSut();
		var item = GetItems(sut)[0];

		item.MinText.Value = "abc";
		await WaitUntilAsync(() => item.RangeError.Value == "CustomPropertyManager_RangeNotNumberError");
		item.MinText.Value = "10";
		await WaitUntilAsync(() => this._manager.Find(price.Id)!.MinValue == 10 && !item.HasRangeError.Value);
		item.MaxText.Value = "5";
		await WaitUntilAsync(() => item.RangeError.Value == "CustomPropertyManager_RangeReversedError");
		this._manager.Find(price.Id)!.MaxValue.ShouldBeNull();
		(item.MinText.Value, item.MaxText.Value).ShouldBe(("10", "5"));

		item.MaxText.Value = "50";
		await WaitUntilAsync(() => this._manager.Find(price.Id)!.MaxValue == 50);
		item.MinText.Value = "";
		await WaitUntilAsync(() => this._manager.Find(price.Id)!.MinValue is null);
	}

	/// <summary>
	/// 入力欄をいつも表示する種類は、保存されている設定のとおりに選ばれていて、続けて変えるとすべて保存されることを検証します。
	/// </summary>
	[Fact]
	public async Task InputMediaTypes_ShowAndSaveSelection() {
		await this._uiThread;
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await this._manager.SetInputMediaTypeAsync(author.Id, MediaType.Pdf, true);
		using var sut = this.CreateSut();
		var item = GetItems(sut)[0];
		item.InputMediaTypes.Select(x => x.DisplayName).ShouldBe(["Group_MediaType_Image", "Group_MediaType_Video", "Group_MediaType_Pdf", "Group_MediaType_Archive", "Group_MediaType_FolderGroup"]);
		Selected().ShouldBe([MediaType.Pdf]);

		item.InputMediaTypes[0].IsSelected.Value = true;
		item.InputMediaTypes[1].IsSelected.Value = true;
		item.InputMediaTypes[2].IsSelected.Value = false;

		var expected = CustomPropertyMediaTypes.Image | CustomPropertyMediaTypes.Video;
		await WaitUntilAsync(() => this._manager.Find(author.Id)!.InputMediaTypes == expected);
		await WaitUntilAsync(() => Selected().SequenceEqual([MediaType.Image, MediaType.Video]));

		// 種類の選択は、値の種類の変更などでは変わらない
		await this._manager.SetValueTypeAsync(author.Id, CustomPropertyValueType.Number);
		this._manager.Find(author.Id)!.InputMediaTypes.ShouldBe(expected);

		IEnumerable<MediaType> Selected() {
			return item.InputMediaTypes.Where(x => x.IsSelected.Value).Select(x => x.MediaType);
		}
	}

	/// <summary>
	/// 値を入れられる種類は最初はすべて選ばれていて、外すと保存され、入力欄をいつも表示する種類は選んだ内容を残したまま選べなくなり、戻すとまた選べることを検証します。
	/// </summary>
	[Fact]
	public async Task AvailableMediaTypes_SaveSelectionAndDisableAlwaysShown() {
		await this._uiThread;
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await this._manager.SetInputMediaTypeAsync(author.Id, MediaType.Video, true);
		using var sut = this.CreateSut();
		var item = GetItems(sut)[0];
		item.AvailableMediaTypes.Select(x => x.MediaType).ShouldBe(CustomPropertyMediaTypeHelper.SelectableTypes);
		item.AvailableMediaTypes.ShouldAllBe(x => x.IsSelected.Value && x.IsEnabled.Value);
		item.InputMediaTypes.ShouldAllBe(x => x.IsEnabled.Value);

		item.AvailableMediaTypes[1].IsSelected.Value = false;
		item.AvailableMediaTypes[2].IsSelected.Value = false;

		await WaitUntilAsync(() => this._manager.Find(author.Id)!.UnavailableMediaTypes == (CustomPropertyMediaTypes.Video | CustomPropertyMediaTypes.Pdf));
		item.InputMediaTypes.Where(x => !x.IsEnabled.Value).Select(x => x.MediaType).ShouldBe([MediaType.Video, MediaType.Pdf]);
		item.InputMediaTypes[1].IsSelected.Value.ShouldBeTrue();
		this._manager.Find(author.Id)!.InputMediaTypes.ShouldBe(CustomPropertyMediaTypes.Video);

		// 開き直しても、外した種類は選べないまま
		using (var reopened = this.CreateSut()) {
			var reopenedItem = GetItems(reopened)[0];
			reopenedItem.AvailableMediaTypes.Where(x => !x.IsSelected.Value).Select(x => x.MediaType).ShouldBe([MediaType.Video, MediaType.Pdf]);
			reopenedItem.InputMediaTypes.Where(x => !x.IsEnabled.Value).Select(x => x.MediaType).ShouldBe([MediaType.Video, MediaType.Pdf]);
		}

		item.AvailableMediaTypes[1].IsSelected.Value = true;
		await WaitUntilAsync(() => this._manager.Find(author.Id)!.UnavailableMediaTypes == CustomPropertyMediaTypes.Pdf);
		(item.InputMediaTypes[1].IsEnabled.Value, item.InputMediaTypes[1].IsSelected.Value).ShouldBe((true, true));
	}

	/// <summary>
	/// 選択肢を追加すると重複しない名前が付き、使っているファイルの件数を示し、並べ替えと削除ができることを検証します。
	/// </summary>
	[Fact]
	public async Task Choices_CanBeAddedMovedAndDeleted() {
		await this._uiThread;
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, false, "壁紙", "印刷");
		await this._editor.SetAsync([1], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[0].Id));
		using var sut = this.CreateSut();
		var item = GetItems(sut)[0];
		await WaitUntilAsync(() => item.UsageText.Value.Length > 0);

		item.AddChoiceCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => GetChoices(item).Count == 3);
		var added = GetChoices(item)[2];
		(added.Name.Text.Value, added.IsNew).ShouldBe(("CustomPropertyManager_NewChoiceName", true));
		GetChoices(item)[0].IsNew.ShouldBeFalse();
		(added.MoveUpCommand.CanExecute(), added.MoveDownCommand.CanExecute()).ShouldBe((true, false));

		// 続けて押すと、押した回数だけ動く
		added.MoveUpCommand.Execute(Unit.Default);
		added.MoveUpCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => this.ChoiceNames(purpose.Id).SequenceEqual(["CustomPropertyManager_NewChoiceName", "壁紙", "印刷"]));

		var wallpaper = GetChoices(item).First(x => x.Id == purpose.Choices[0].Id);
		(await item.CreateDeleteChoiceMessageAsync(wallpaper)).ShouldBe("CustomPropertyManager_DeleteChoiceConfirmation_Content");
		(await item.CreateDeleteChoiceMessageAsync(added)).ShouldBe("CustomPropertyManager_DeleteUnusedConfirmation_Content");
		await item.DeleteChoiceAsync(wallpaper);
		await WaitUntilAsync(() => item.UsageText.Value == "CustomPropertyManager_NoUsage");
		this.ChoiceNames(purpose.Id).ShouldBe(["CustomPropertyManager_NewChoiceName", "印刷"]);
	}

	/// <summary>
	/// 並べ替えても選んでいるプロパティは変わらず、選んでいるプロパティを削除すると隣が選ばれることを検証します。
	/// </summary>
	[Fact]
	public async Task MoveAndDelete_KeepSelectionNearby() {
		await this._uiThread;
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var memo = await TestCustomProperties.AddPropertyAsync(this._manager, "メモ", CustomPropertyValueType.Text);
		using var sut = this.CreateSut();
		sut.CurrentItem.Value!.Id.ShouldBe(author.Id);
		var changingCount = 0;
		sut.BeforeItemsChanged += () => changingCount++;

		sut.CurrentItem.Value.MoveDownCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => this._manager.Definitions.CurrentValue[1].Id == author.Id);
		sut.MoveItem(1, 2);
		await WaitUntilAsync(() => this._manager.Definitions.CurrentValue[2].Id == author.Id);
		await WaitUntilAsync(() => !sut.CurrentItem.Value!.MoveDownCommand.CanExecute());
		sut.CurrentItem.Value.Id.ShouldBe(author.Id);
		changingCount.ShouldBeGreaterThan(0);

		(await sut.CurrentItem.Value.CreateDeleteMessageAsync()).ShouldBe("CustomPropertyManager_DeleteUnusedConfirmation_Content");
		await sut.DeleteAsync(sut.CurrentItem.Value);
		sut.CurrentItem.Value!.Id.ShouldBe(memo.Id);
		await sut.DeleteAsync(sut.CurrentItem.Value);
		sut.CurrentItem.Value!.Id.ShouldBe(price.Id);
		await sut.DeleteAsync(sut.CurrentItem.Value);
		sut.CurrentItem.Value.ShouldBeNull();
		sut.ShowsEmptyMessage.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 条件が成り立つまで待ちます。
	/// </summary>
	/// <param name="condition">条件</param>
	private static async Task WaitUntilAsync(Func<bool> condition) {
		var deadline = DateTime.UtcNow + TestTimeouts.Wait;
		while (!condition()) {
			(DateTime.UtcNow < deadline).ShouldBeTrue("時間内に条件が成り立ちませんでした。");
			await Task.Delay(5);
		}
	}

	/// <summary>
	/// 一覧に並ぶプロパティを取得します。
	/// </summary>
	/// <param name="sut">テスト対象</param>
	/// <returns>プロパティ</returns>
	private static IReadOnlyList<CustomPropertyEditorViewModel> GetItems(CustomPropertyManagerViewModel sut) {
		// 表示用の一覧は CopyTo に対応していないため、1 件ずつ取り出す
		return [.. sut.Items.Select(x => x)];
	}

	/// <summary>
	/// プロパティの選択肢を取得します。
	/// </summary>
	/// <param name="item">プロパティ</param>
	/// <returns>選択肢</returns>
	private static IReadOnlyList<CustomPropertyChoiceEditorViewModel> GetChoices(CustomPropertyEditorViewModel item) {
		return [.. item.Choices.Select(x => x)];
	}

	/// <summary>
	/// テスト対象を作ります。
	/// </summary>
	/// <returns>テスト対象</returns>
	private CustomPropertyManagerViewModel CreateSut() {
		return new CustomPropertyManagerViewModel(this._manager, new StubStringProvider());
	}

	/// <summary>
	/// 保存した選択肢の名前を、並び順に取得します。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティの ID</param>
	/// <returns>選択肢の名前</returns>
	private IEnumerable<string> ChoiceNames(int customPropertyId) {
		return this._manager.Find(customPropertyId)!.Choices.Select(x => x.Name);
	}
}