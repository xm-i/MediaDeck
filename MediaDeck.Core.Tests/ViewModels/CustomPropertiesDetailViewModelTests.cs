using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.Panes.DetailPanes;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="CustomPropertiesDetailViewModel"/> と、プロパティごとの <see cref="CustomPropertyDetailItemViewModel"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class CustomPropertiesDetailViewModelTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly UiThreadSynchronizationContext _uiThread = new();
	private readonly CustomPropertiesManager _manager;
	private readonly CustomPropertyValueEditor _editor;
	private readonly CustomPropertiesDetailModel _model;
	private readonly Subject<Action<ObservableList<ISearchCondition>>> _updateRequest = new();
	private readonly ObservableList<ISearchCondition> _searchConditions = [];
	private readonly IDisposable _updateRequestSubscription;
	private readonly Mock<IClipboardService> _clipboardMock = new();
	private readonly CustomPropertiesDetailViewModel _sut;
	private TaskCompletionSource? _nextSearchUpdate;

	/// <summary>
	/// <see cref="CustomPropertiesDetailViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertiesDetailViewModelTests() {
		this._manager = TestCustomProperties.CreateManager(this._dbFactory);
		this._editor = TestCustomProperties.CreateEditor(this._dbFactory);
		this._model = new CustomPropertiesDetailModel(this._manager, this._editor, NullLogger<CustomPropertiesDetailModel>.Instance);
		var dispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcherMock.SetupGet(x => x.UpdateRequest).Returns(this._updateRequest);
		this._updateRequestSubscription = this._updateRequest.Subscribe(update => {
			update(this._searchConditions);
			this._nextSearchUpdate?.TrySetResult();
		});
		this._sut = new CustomPropertiesDetailViewModel(
			this._model,
			this._manager,
			this._editor,
			dispatcherMock.Object,
			this._clipboardMock.Object,
			new StubStringProvider());
	}

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._sut.Dispose();
		this._updateRequestSubscription.Dispose();
		this._updateRequest.Dispose();
		this._manager.Dispose();
		this._uiThread.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 表示中のプロパティの欄
	/// </summary>
	private IReadOnlyList<CustomPropertyDetailItemViewModel> Items {
		get {
			// 表示用の一覧は CopyTo に対応していないため、1 件ずつ取り出す
			return [.. this._sut.Items.Select(x => x)];
		}
	}

	/// <summary>
	/// 読み取り専用表示中のプロパティ一覧
	/// </summary>
	private IReadOnlyList<CustomPropertyDetailItemViewModel> DisplayItems {
		get {
			return [.. this._sut.DisplayItems.Select(x => x)];
		}
	}

	/// <summary>
	/// 値の入っているプロパティだけを並べ、残りは「追加」の候補に出すことを検証します。
	/// </summary>
	[Fact]
	public async Task SetTargetFiles_ShowsOnlyPropertiesWithValue() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		this._sut.IsVisible.Value.ShouldBeFalse();
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._editor.SetAsync([1], author.Id, CustomPropertyValue.FromText("山田"));

		await this.SelectAsync(1);

		this._sut.IsVisible.Value.ShouldBeTrue();
		var item = this.Items.ShouldHaveSingleItem();
		(item.Name.Value, item.Text.Value, item.IsNew).ShouldBe(("作者", "山田", false));
		this._sut.Candidates.Value.Select(x => x.Id).ShouldBe([price.Id]);
	}

	/// <summary>
	/// 「追加」で選んだプロパティは値がなくても入力欄を出し、別のファイルを選ぶと消えることを検証します。
	/// </summary>
	[Fact]
	public async Task AddProperty_KeepsEmptyItemUntilSelectionChanges() {
		await this._uiThread;
		await this.SeedFilesAsync(1, 2);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await this.SelectAsync(1);

		this._sut.AddProperty(author.Id);
		var item = this.Items.ShouldHaveSingleItem();
		item.IsNew.ShouldBeTrue();
		this._sut.Candidates.Value.ShouldBeEmpty();

		await this.SelectAsync(2);
		this.Items.ShouldBeEmpty();
		this._sut.Candidates.Value.ShouldHaveSingleItem();
	}

	/// <summary>
	/// いつも入力欄を表示する設定のプロパティは、選んだ種類のファイルだけを選んでいる間は値がなくても入力欄を出し、フォーカスを取らず、設定を変えるとすぐに反映することを検証します。
	/// </summary>
	[Fact]
	public async Task AlwaysShownProperty_IsShownOnlyForSelectedMediaTypes() {
		await this._uiThread;
		await this.SeedFilesAsync(1, 2, 3);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._manager.SetInputMediaTypeAsync(author.Id, MediaType.Video, true);

		await this.SelectAsync((1, MediaType.Video), (2, MediaType.Video));
		var item = this.Items.ShouldHaveSingleItem();
		(item.Id, item.Text.Value, item.IsNew).ShouldBe((author.Id, string.Empty, false));
		this._sut.Candidates.Value.Select(x => x.Id).ShouldBe([price.Id]);

		// 選んでいない種類が混ざると出さず、「追加」の候補に戻す
		await this.SelectAsync((1, MediaType.Video), (3, MediaType.Image));
		this.Items.ShouldBeEmpty();
		this._sut.Candidates.Value.Select(x => x.Id).ShouldBe([author.Id, price.Id]);

		await this._manager.SetInputMediaTypeAsync(author.Id, MediaType.Image, true);
		await WaitUntilAsync(() => this.Items.Count == 1);
		await this._manager.SetInputMediaTypeAsync(author.Id, MediaType.Video, false);
		await WaitUntilAsync(() => this.Items.Count == 0);
	}

	/// <summary>
	/// 値を入れられない種類のファイルが 1 つでも選ばれている間は、いつも入力欄を表示する設定でも出さず、「追加」の候補にも出さず、設定を戻すとすぐに出すことを検証します。
	/// </summary>
	[Fact]
	public async Task UnavailableProperty_IsNotOffered() {
		await this._uiThread;
		await this.SeedFilesAsync(1, 2);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		foreach (var id in new[] { author.Id, price.Id }) {
			await this._manager.SetAvailableMediaTypeAsync(id, MediaType.Video, false);
		}
		await this._manager.SetInputMediaTypeAsync(author.Id, MediaType.Video, true);

		await this.SelectAsync((1, MediaType.Image));
		this._sut.Candidates.Value.Select(x => x.Id).ShouldBe([author.Id, price.Id]);

		await this.SelectAsync((2, MediaType.Video));
		this.Items.ShouldBeEmpty();
		this._sut.HasCandidates.Value.ShouldBeFalse();
		await this.SelectAsync((1, MediaType.Image), (2, MediaType.Video));
		this.Items.ShouldBeEmpty();
		this._sut.HasCandidates.Value.ShouldBeFalse();

		await this._manager.SetAvailableMediaTypeAsync(price.Id, MediaType.Video, true);
		await WaitUntilAsync(() => this._sut.Candidates.Value.Select(x => x.Id).SequenceEqual([price.Id]));
	}

	/// <summary>
	/// 値を入れられない種類のファイルに残っている値は、入力欄を出さずに表示し、外すと欄も候補も残らないことを検証します。
	/// </summary>
	/// <param name="valueType">値の種類</param>
	[Theory]
	[InlineData(CustomPropertyValueType.Text)]
	[InlineData(CustomPropertyValueType.Number)]
	[InlineData(CustomPropertyValueType.Date)]
	[InlineData(CustomPropertyValueType.Boolean)]
	[InlineData(CustomPropertyValueType.Choice)]
	public async Task UnavailableProperty_ShowsRemainingValueWithoutInput(CustomPropertyValueType valueType) {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var property = await TestCustomProperties.AddPropertyAsync(this._manager, "項目", valueType, false, "壁紙");
		var value = valueType switch {
			CustomPropertyValueType.Number => CustomPropertyValue.FromNumber(5),
			CustomPropertyValueType.Date => CustomPropertyValue.FromDate(new DateOnly(2026, 1, 10)),
			CustomPropertyValueType.Boolean => CustomPropertyValue.FromBoolean(true),
			CustomPropertyValueType.Choice => CustomPropertyValue.FromChoice(property.Choices[0].Id),
			_ => CustomPropertyValue.FromText("山田"),
		};
		await this._editor.SetAsync([1], property.Id, value);
		await this.SelectAsync(1);
		var editable = this.Items.ShouldHaveSingleItem();
		(editable.CanInput, editable.ShowsReadOnlyValue.Value, editable.ShowsUnavailableNote).ShouldBe((true, false, false));

		// 表示している間に外しても、すぐに入力欄が消える
		await this._manager.SetAvailableMediaTypeAsync(property.Id, MediaType.Image, false);
		await WaitUntilAsync(() => this.Items is [{ CanInput: false }]);

		var item = this.Items[0];
		new[] { item.ShowsTextInput, item.ShowsDateInput, item.ShowsBooleanInput, item.ShowsChoiceInput }.ShouldAllBe(x => !x);
		(item.ShowsReadOnlyValue.Value, item.ShowsUnavailableNote, item.HasValue.Value).ShouldBe((true, true, true));
		item.DisplayValue.Value.ShouldNotBeEmpty();
		this.DisplayItems.ShouldHaveSingleItem().ShouldBeSameAs(item);

		item.ClearCommand.CanExecute().ShouldBeTrue();
		item.ClearCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => this.Items.Count == 0);
		this._sut.HasCandidates.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 複数の値を入れられるプロパティでも、値を入れられない種類のファイルでは入っている値だけを並べ、最後の値を外すと欄が残らないことを検証します。
	/// </summary>
	[Fact]
	public async Task UnavailableArrayProperty_RemovingLastChipHidesItem() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text, isArray: true);
		await this._editor.AddAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		await this._manager.SetAvailableMediaTypeAsync(author.Id, MediaType.Image, false);
		await this.SelectAsync(1);

		var item = this.Items.ShouldHaveSingleItem();
		(item.ShowsTextInput, item.ShowsReadOnlyValue.Value, item.HasChips.Value).ShouldBe((false, false, true));

		item.Chips.Value.ShouldHaveSingleItem().RemoveCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => this.Items.Count == 0);
	}

	/// <summary>
	/// いつも入力欄を表示する設定のプロパティは、× を押すと保存していない入力も含めて空にし、入力欄は残し、外す値がない間は × を押せないことを検証します。
	/// </summary>
	[Fact]
	public async Task AlwaysShownProperty_ClearKeepsEmptyItem() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._manager.SetInputMediaTypeAsync(price.Id, MediaType.Image, true);
		await this.SelectAsync(1);
		var item = this.Items.ShouldHaveSingleItem();
		item.ClearCommand.CanExecute().ShouldBeFalse();

		item.Text.Value = "500";
		item.Commit();
		await this.WaitForValuesAsync(1, price.Id, CustomPropertyValue.FromNumber(500));
		await WaitUntilAsync(() => item.ClearCommand.CanExecute());

		// 保存できない入力が残っていても、値と一緒に消える
		item.Text.Value = "abc";
		item.Commit();
		item.HasMessage.Value.ShouldBeTrue();
		item.ClearCommand.Execute(Unit.Default);

		await this.WaitForValuesAsync(1, price.Id);
		await WaitUntilAsync(() => !item.ClearCommand.CanExecute());
		this.Items.ShouldBe([item]);
		(item.Text.Value, item.HasMessage.Value).ShouldBe((string.Empty, false));
	}

	/// <summary>
	/// 入力したまま別のファイルを選ぶと、入力した内容を元のファイルだけに保存することを検証します。
	/// </summary>
	[Fact]
	public async Task SetTargetFiles_SavesUnsavedInputToPreviousFile() {
		await this._uiThread;
		await this.SeedFilesAsync(1, 2);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await this.SelectAsync(1);
		this._sut.AddProperty(author.Id);
		this.Items[0].Text.Value = "  山田 ";

		await this.SelectAsync(2);

		await this.WaitForValuesAsync(1, author.Id, CustomPropertyValue.FromText("山田"));
		(await this.ReadAsync(2, author.Id)).ShouldBeEmpty();
	}

	/// <summary>
	/// 入力の途中で同じファイルが選び直されたり、ほかの値が変わったりしても、入力中の内容が残ることを検証します。
	/// </summary>
	[Fact]
	public async Task Reload_KeepsUnsavedInput() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._editor.SetAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		await this.SelectAsync(1);
		this.Items[0].Text.Value = "佐藤";

		await this.SelectAsync(1);
		await this._editor.SetAsync([1], price.Id, CustomPropertyValue.FromNumber(800));
		await WaitUntilAsync(() => this.Items.Count == 2);

		this.Items[0].Text.Value.ShouldBe("佐藤");
		this._sut.CommitEdits();
		await this.WaitForValuesAsync(1, author.Id, CustomPropertyValue.FromText("佐藤"));
	}

	/// <summary>
	/// 数値に直せない入力と範囲の外の入力は保存せず、理由を表示することを検証します。
	/// </summary>
	/// <param name="text">入力</param>
	/// <param name="message">表示する理由</param>
	[Theory]
	[InlineData("abc", "Details_CustomProperty_NotNumberError")]
	[InlineData("1001", "Details_CustomProperty_RangeError")]
	public async Task Commit_InvalidNumber_ShowsReasonWithoutSaving(string text, string message) {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._manager.SetRangeAsync(price.Id, 0, 1000);
		await this._editor.SetAsync([1], price.Id, CustomPropertyValue.FromNumber(500));
		await this.SelectAsync(1);
		var item = this.Items[0];

		item.Text.Value = text;
		item.Commit();

		(item.Message.Value, item.HasMessage.Value, item.Text.Value).ShouldBe((message, true, text));
		(await this.ReadAsync(1, price.Id)).ShouldBe([CustomPropertyValue.FromNumber(500)]);

		// 元の値に戻すと、直すものがなくなるため理由も消える
		item.Text.Value = "500";
		item.Commit();
		item.HasMessage.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 値を入れたあとに範囲を狭めた場合、値は残したまま範囲の外であることを知らせることを検証します。
	/// </summary>
	[Fact]
	public async Task ExistingValueOutOfRange_ShowsWarning() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._editor.SetAsync([1], price.Id, CustomPropertyValue.FromNumber(120));
		await this.SelectAsync(1);
		var item = this.Items[0];
		item.HasMessage.Value.ShouldBeFalse();

		await this._manager.SetRangeAsync(price.Id, null, 100);

		await WaitUntilAsync(() => item.HasMessage.Value);
		item.Message.Value.ShouldBe("Details_CustomProperty_OutOfRangeWarning");
		item.Text.Value.ShouldBe("120");
	}

	/// <summary>
	/// 複数選択で値が違う場合は、入力欄を空にして内訳を件数付きで示し、入力した値に全ファイルをそろえることを検証します。
	/// </summary>
	[Fact]
	public async Task MixedValues_ShowBreakdownAndAreUnifiedByInput() {
		await this._uiThread;
		await this.SeedFilesAsync(1, 2, 3);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._editor.SetAsync([1], price.Id, CustomPropertyValue.FromNumber(900));
		await this._editor.SetAsync([2], price.Id, CustomPropertyValue.FromNumber(800));

		await this.SelectAsync(1, 2, 3);

		var item = this.Items.ShouldHaveSingleItem();
		(item.Text.Value, item.PlaceholderText.Value).ShouldBe((string.Empty, "Details_CustomProperty_MixedPlaceholder"));
		item.Breakdown.Value.Select(x => x.Label).ShouldBe(["800", "900", "Details_CustomProperty_NoValue"]);

		item.Text.Value = "500";
		item.Commit();
		await WaitUntilAsync(() => item.Breakdown.Value.Count == 0);

		item.Text.Value.ShouldBe("500");
		foreach (var id in new long[] { 1, 2, 3 }) {
			(await this.ReadAsync(id, price.Id)).ShouldBe([CustomPropertyValue.FromNumber(500)]);
		}
	}

	/// <summary>
	/// 日付・選択肢・はい／いいえは、選んだ時点で保存し、選んだものを表示することを検証します。
	/// </summary>
	[Fact]
	public async Task SelectableTypes_AreSavedWhenSelected() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var date = await TestCustomProperties.AddPropertyAsync(this._manager, "購入日", CustomPropertyValueType.Date);
		var purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, false, "壁紙", "印刷");
		var done = await TestCustomProperties.AddPropertyAsync(this._manager, "整理済み", CustomPropertyValueType.Boolean);
		await this.SelectAsync(1);
		foreach (var property in new[] { date, purpose, done }) {
			this._sut.AddProperty(property.Id);
		}
		var (dateItem, purposeItem, doneItem) = (this.Items[0], this.Items[1], this.Items[2]);

		dateItem.SelectedDate.Value = new DateTimeOffset(new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Local));
		purposeItem.SelectedChoice.Value = purposeItem.Choices.Value[1];
		doneItem.IsNo.Value = true;

		await this.WaitForValuesAsync(1, date.Id, CustomPropertyValue.FromDate(new DateOnly(2026, 11, 2)));
		await this.WaitForValuesAsync(1, purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[1].Id));
		await this.WaitForValuesAsync(1, done.Id, CustomPropertyValue.FromBoolean(false));

		// もう一方を押すと入れ替わり、押してあるほうをもう一度押すと値がなくなる。続けて選べるように欄は残す
		doneItem.IsYes.Value = true;
		await WaitUntilAsync(() => !doneItem.IsNo.Value && doneItem.IsYes.Value);
		await this.WaitForValuesAsync(1, done.Id, CustomPropertyValue.FromBoolean(true));
		doneItem.IsYes.Value = false;
		await this.WaitForValuesAsync(1, done.Id);
		await this.SelectAsync(1);
		this.Items.Count.ShouldBe(3);
	}

	/// <summary>
	/// × を押すと値を消し、欄をなくして「追加」の候補に戻すことを検証します。
	/// </summary>
	[Fact]
	public async Task ClearCommand_RemovesValueAndItem() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await this.SelectAsync(1);
		this._sut.AddProperty(author.Id);
		this.Items[0].Text.Value = "山田";
		this.Items[0].Commit();
		await this.WaitForValuesAsync(1, author.Id, CustomPropertyValue.FromText("山田"));

		this.Items[0].ClearCommand.Execute(Unit.Default);

		await this.WaitForValuesAsync(1, author.Id);
		await WaitUntilAsync(() => this.Items.Count == 0 && this._sut.Candidates.Value.Count == 1);
	}

	/// <summary>
	/// 複数の値を入れられるプロパティは、入力するたびに値を足し、一部のファイルだけにある値は件数を示し、× で選択した全ファイルから外すことを検証します。
	/// </summary>
	[Fact]
	public async Task ArrayProperty_AddsAndRemovesChips() {
		await this._uiThread;
		await this.SeedFilesAsync(1, 2);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text, isArray: true);
		await this._editor.AddAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		await this.SelectAsync(1, 2);
		var item = this.Items.ShouldHaveSingleItem();
		var chip = item.Chips.Value.ShouldHaveSingleItem();
		(chip.Text, chip.IsPartial, chip.PartialCountText).ShouldBe(("山田", true, "1"));

		item.Text.Value = "佐藤";
		item.Commit();
		item.Text.Value.ShouldBeEmpty();
		await WaitUntilAsync(() => item.Chips.Value.Length == 2);
		item.Chips.Value.Select(x => (x.Text, x.IsPartial)).ShouldBe([("山田", true), ("佐藤", false)]);

		item.Chips.Value[0].RemoveCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => item.Chips.Value.Length == 1);
		item.Chips.Value[0].RemoveCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => !item.HasChips.Value);

		// 最後の値を外しても、続けて別の値を入れられるように欄は残す
		this.Items.ShouldBe([item]);
		(await this.ReadAsync(1, author.Id)).ShouldBeEmpty();
	}

	/// <summary>
	/// 複数の値を入れられる選択肢のプロパティは、全ファイルに入っている選択肢を候補に出さないことを検証します。
	/// </summary>
	[Fact]
	public async Task ArrayChoiceProperty_HidesChoicesOnAllFiles() {
		await this._uiThread;
		await this.SeedFilesAsync(1, 2);
		var purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, true, "壁紙", "印刷", "SNS");
		await this._editor.AddAsync([1, 2], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[0].Id));
		await this._editor.AddAsync([1], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[1].Id));
		await this.SelectAsync(1, 2);
		var item = this.Items.ShouldHaveSingleItem();
		item.Choices.Value.Select(x => x.Name).ShouldBe(["印刷", "SNS"]);

		item.SelectedChoice.Value = item.Choices.Value[0];

		await WaitUntilAsync(() => item.Choices.Value.Count == 1);
		item.Choices.Value[0].Name.ShouldBe("SNS");
		item.SelectedChoice.Value.ShouldBeNull();
		(await this.ReadAsync(2, purpose.Id)).Count.ShouldBe(2);
	}

	/// <summary>
	/// 名前の変更は表示中の欄にも反映し、プロパティを削除すると欄がなくなることを検証します。
	/// </summary>
	[Fact]
	public async Task DefinitionChanges_AreReflected() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await this._editor.SetAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		await this.SelectAsync(1);
		var item = this.Items[0];

		await this._manager.RenameAsync(author.Id, "撮影者");
		await WaitUntilAsync(() => item.Name.Value == "撮影者");

		await this._manager.DeleteAsync(author.Id);
		await WaitUntilAsync(() => this.Items.Count == 0);
		this._sut.IsVisible.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 画面を閉じるときに、入力中の内容を保存することを検証します。
	/// </summary>
	[Fact]
	public async Task Dispose_SavesUnsavedInput() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await this.SelectAsync(1);
		this._sut.AddProperty(author.Id);
		this.Items[0].Text.Value = "山田";

		this._sut.Dispose();

		await this.WaitForValuesAsync(1, author.Id, CustomPropertyValue.FromText("山田"));
	}

	/// <summary>
	/// 単一値プロパティ（全 5 種類）の検索コマンドを実行すると、既存の検索条件を置き換えて一致検索条件を設定することを検証します。
	/// </summary>
	[Fact]
	public async Task SingleValue_SearchCommand_ReplacesConditionsForAllValueTypes() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var text = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		var number = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var date = await TestCustomProperties.AddPropertyAsync(this._manager, "購入日", CustomPropertyValueType.Date);
		var flag = await TestCustomProperties.AddPropertyAsync(this._manager, "整理済み", CustomPropertyValueType.Boolean);
		var choice = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, false, "壁紙", "印刷");
		var choiceId = choice.Choices[1].Id;

		await this._editor.SetAsync([1], text.Id, CustomPropertyValue.FromText("山田"));
		await this._editor.SetAsync([1], number.Id, CustomPropertyValue.FromNumber(1200));
		await this._editor.SetAsync([1], date.Id, CustomPropertyValue.FromDate(new DateOnly(2026, 11, 2)));
		await this._editor.SetAsync([1], flag.Id, CustomPropertyValue.FromBoolean(true));
		await this._editor.SetAsync([1], choice.Id, CustomPropertyValue.FromChoice(choiceId));
		await this.SelectAsync(1);

		var expected = new (int Id, string Value)[] {
			(text.Id, "山田"),
			(number.Id, "1200"),
			(date.Id, "2026-11-02"),
			(flag.Id, "1"),
			(choice.Id, choiceId.ToString()),
		};

		this.Items.Count.ShouldBe(expected.Length);
		for (var i = 0; i < expected.Length; i++) {
			var item = this.Items[i];
			item.ShowsSearchButton.ShouldBeTrue();
			item.SearchCommand.CanExecute().ShouldBeTrue();

			this.SeedExistingSearchCondition();
			var updated = this.ExpectNextSearchUpdate();
			item.SearchCommand.Execute(null);
			await updated;

			var condition = this._searchConditions.ShouldHaveSingleItem().ShouldBeOfType<CustomPropertySearchCondition>();
			condition.CustomPropertyId.ShouldBe(expected[i].Id);
			condition.Operator.ShouldBe(CustomPropertySearchOperator.Equal);
			condition.Value.ShouldBe(expected[i].Value);
			condition.IsConfigured.ShouldBeTrue();
			condition.IsExcluded.ShouldBeFalse();
		}
	}

	/// <summary>
	/// 単一値プロパティで値が空または複数選択で混在しているときは検索できず、全ファイルが同じ値なら検索できることを検証します。
	/// </summary>
	[Fact]
	public async Task SingleValue_SearchCommand_CanExecuteDependsOnSingleCommonValue() {
		await this._uiThread;
		await this.SeedFilesAsync(1, 2);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._manager.SetInputMediaTypeAsync(price.Id, MediaType.Image, true);

		// 値なし
		await this.SelectAsync(1);
		this.Items.ShouldHaveSingleItem().SearchCommand.CanExecute().ShouldBeFalse();

		// 値なしが混在
		await this._editor.SetAsync([1], price.Id, CustomPropertyValue.FromNumber(500));
		await this.SelectAsync(1, 2);
		this.Items.ShouldHaveSingleItem().SearchCommand.CanExecute().ShouldBeFalse();

		// 異なる値が混在
		await this._editor.SetAsync([2], price.Id, CustomPropertyValue.FromNumber(800));
		await this.SelectAsync(1, 2);
		this.Items.ShouldHaveSingleItem().SearchCommand.CanExecute().ShouldBeFalse();

		// 全ファイル同じ値
		await this._editor.SetAsync([2], price.Id, CustomPropertyValue.FromNumber(500));
		await this.SelectAsync(1, 2);
		var item = this.Items.ShouldHaveSingleItem();
		item.SearchCommand.CanExecute().ShouldBeTrue();

		this.SeedExistingSearchCondition();
		var updated = this.ExpectNextSearchUpdate();
		item.SearchCommand.Execute(null);
		await updated;

		var condition = this._searchConditions.ShouldHaveSingleItem().ShouldBeOfType<CustomPropertySearchCondition>();
		condition.CustomPropertyId.ShouldBe(price.Id);
		condition.Operator.ShouldBe(CustomPropertySearchOperator.Equal);
		condition.Value.ShouldBe("500");
	}

	/// <summary>
	/// 単一値プロパティでテキストを書き換えて Commit せず直接検索を実行した場合、
	/// 有効な値は保存完了後に新しい値で検索し、無効な数値や空文字では検索しないことを検証します。
	/// </summary>
	[Fact]
	public async Task SingleValue_SearchCommand_CommitsValidTextAndSkipsInvalidOrEmpty() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._editor.SetAsync([1], price.Id, CustomPropertyValue.FromNumber(500));
		await this.SelectAsync(1);
		var item = this.Items.ShouldHaveSingleItem();

		// 有効な新しい値を入力して Commit せずに検索を実行する
		this.SeedExistingSearchCondition();
		var updated = this.ExpectNextSearchUpdate();
		item.Text.Value = "900";
		item.SearchCommand.Execute(null);
		await updated;

		(await this.ReadAsync(1, price.Id)).ShouldBe([CustomPropertyValue.FromNumber(900)]);
		var condition = this._searchConditions.ShouldHaveSingleItem().ShouldBeOfType<CustomPropertySearchCondition>();
		condition.Value.ShouldBe("900");
		condition.Operator.ShouldBe(CustomPropertySearchOperator.Equal);
		condition.IsConfigured.ShouldBeTrue();

		// 無効な数値入力では検索されない
		this.SeedExistingSearchCondition();
		item.Text.Value = "abc";
		item.SearchCommand.Execute(null);
		await WaitUntilAsync(() => item.HasMessage.Value);
		this._searchConditions.ShouldHaveSingleItem().ShouldBeOfType<WordSearchCondition>();

		// 空文字へ消した場合も検索されない（値も外される）
		await this._manager.SetInputMediaTypeAsync(price.Id, MediaType.Image, true);
		await this.SelectAsync(1);
		item = this.Items.ShouldHaveSingleItem();
		this.SeedExistingSearchCondition();
		item.Text.Value = string.Empty;
		item.SearchCommand.Execute(null);
		await this.WaitForValuesAsync(1, price.Id);
		this._searchConditions.ShouldHaveSingleItem().ShouldBeOfType<WordSearchCondition>();
	}

	/// <summary>
	/// 複数値（配列）プロパティではヘッダーの検索ボタンを出さず、各チップから検索・コピー・ツールチップ表示ができることを検証します。
	/// </summary>
	[Fact]
	public async Task ArrayProperty_Chips_SearchCopyAndToolTip() {
		await this._uiThread;
		await this.SeedFilesAsync(1, 2);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text, isArray: true);
		var purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, isArray: true, "壁紙", "印刷");
		await this._editor.AddAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		await this._editor.AddAsync([1, 2], purpose.Id, CustomPropertyValue.FromChoice(purpose.Choices[1].Id));

		// 単一選択時のツールチップ
		await this.SelectAsync(1);
		var authorItem = this.Items[0];
		authorItem.ShowsSearchButton.ShouldBeFalse();
		var singleChip = authorItem.Chips.Value.ShouldHaveSingleItem();
		singleChip.ToolTipText.ShouldBe(string.Join(Environment.NewLine, "山田", "Details_TagToolTip_Hint"));

		// 複数選択時のツールチップ・コピー・検索（Text と Choice）
		await this.SelectAsync(1, 2);
		var textChip = this.Items[0].Chips.Value.ShouldHaveSingleItem();
		textChip.ToolTipText.ShouldBe(string.Join(
			Environment.NewLine,
			"山田",
			"Details_CustomProperty_ChipAssignedCountFormat",
			"Details_TagToolTip_Hint"));

		textChip.CopyCommand.Execute(Unit.Default);
		this._clipboardMock.Verify(x => x.SetText("山田"), Times.Once);

		this.SeedExistingSearchCondition();
		var textUpdated = this.ExpectNextSearchUpdate();
		textChip.SearchCommand.Execute(null);
		await textUpdated;

		var textCondition = this._searchConditions.ShouldHaveSingleItem().ShouldBeOfType<CustomPropertySearchCondition>();
		textCondition.CustomPropertyId.ShouldBe(author.Id);
		textCondition.Operator.ShouldBe(CustomPropertySearchOperator.Equal);
		textCondition.Value.ShouldBe("山田");
		textCondition.IsConfigured.ShouldBeTrue();
		textCondition.IsExcluded.ShouldBeFalse();

		var choiceChip = this.Items[1].Chips.Value.ShouldHaveSingleItem();
		choiceChip.CopyCommand.Execute(Unit.Default);
		this._clipboardMock.Verify(x => x.SetText("印刷"), Times.Once);

		this.SeedExistingSearchCondition();
		var choiceUpdated = this.ExpectNextSearchUpdate();
		choiceChip.SearchCommand.Execute(null);
		await choiceUpdated;

		var choiceCondition = this._searchConditions.ShouldHaveSingleItem().ShouldBeOfType<CustomPropertySearchCondition>();
		choiceCondition.CustomPropertyId.ShouldBe(purpose.Id);
		choiceCondition.Operator.ShouldBe(CustomPropertySearchOperator.Equal);
		choiceCondition.Value.ShouldBe(purpose.Choices[1].Id.ToString());
		choiceCondition.IsConfigured.ShouldBeTrue();
		choiceCondition.IsExcluded.ShouldBeFalse();

		// 追加先を指定すると、今の条件を残して足す
		var added = this.ExpectNextSearchUpdate();
		textChip.SearchCommand.Execute(SearchConditionRowTarget.FirstRow);
		await added;
		this._searchConditions.OfType<CustomPropertySearchCondition>().Select(x => x.CustomPropertyId).ShouldBe([purpose.Id, author.Id]);
	}

	/// <summary>
	/// カスタムプロパティ削除後など条件が無効な状態では、検索条件が更新されないことを検証します。
	/// </summary>
	[Fact]
	public async Task DeletedProperty_SearchCommand_DoesNotUpdateConditions() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await TestCustomProperties.AddPropertyAsync(this._manager, "備考", CustomPropertyValueType.Text);
		await this._editor.SetAsync([1], author.Id, CustomPropertyValue.FromText("山田"));
		await this.SelectAsync(1);
		var item = this.Items.ShouldHaveSingleItem();

		this.SeedExistingSearchCondition();
		await this._manager.DeleteAsync(author.Id);
		item.SearchCommand.Execute(null);

		await WaitUntilAsync(() => this.Items.Count == 0);
		this._searchConditions.ShouldHaveSingleItem().ShouldBeOfType<WordSearchCondition>();
	}

	/// <summary>
	/// 値なしのいつも表示プロパティや「追加」で足した空の項目は <see cref="CustomPropertiesDetailViewModel.Items"/> に入るが、
	/// <see cref="CustomPropertiesDetailViewModel.DisplayItems"/> には入らず、値の入力・削除に追従することを検証します。
	/// </summary>
	[Fact]
	public async Task DisplayItems_ShowsOnlyPropertiesWithValue_AndExcludesAlwaysShownOrAddedEmptyItems() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._manager.SetInputMediaTypeAsync(author.Id, MediaType.Image, true);

		await this.SelectAsync(1);
		this.Items.Select(x => x.Id).ShouldBe([author.Id]);
		this.DisplayItems.ShouldBeEmpty();
		this._sut.HasDisplayItems.Value.ShouldBeFalse();

		this._sut.AddProperty(price.Id);
		this.Items.Select(x => x.Id).ShouldBe([author.Id, price.Id]);
		this.DisplayItems.ShouldBeEmpty();
		this._sut.HasDisplayItems.Value.ShouldBeFalse();

		this.Items[0].Text.Value = "山田";
		this.Items[0].Commit();
		await WaitUntilAsync(() => this.DisplayItems.Count == 1);
		this.DisplayItems.ShouldHaveSingleItem().Id.ShouldBe(author.Id);
		this._sut.HasDisplayItems.Value.ShouldBeTrue();

		this.Items[0].ClearCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => this.DisplayItems.Count == 0);
		this._sut.HasDisplayItems.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 読み取り専用表示用プロパティが全 5 種類の単一共通値・複数選択混在値・配列値を正しく表現することを検証します。
	/// </summary>
	[Fact]
	public async Task DisplayValue_FormatsAllTypes_AndDistinguishesMixedAndArray() {
		await this._uiThread;
		await this.SeedFilesAsync(1, 2);
		var text = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		var number = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var date = await TestCustomProperties.AddPropertyAsync(this._manager, "購入日", CustomPropertyValueType.Date);
		var flag = await TestCustomProperties.AddPropertyAsync(this._manager, "整理済み", CustomPropertyValueType.Boolean);
		var choice = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, false, "壁紙", "印刷");
		var tags = await TestCustomProperties.AddPropertyAsync(this._manager, "種別", CustomPropertyValueType.Text, isArray: true);

		var targetDate = new DateOnly(2026, 11, 2);
		await this._editor.SetAsync([1], text.Id, CustomPropertyValue.FromText("山田"));
		await this._editor.SetAsync([1], number.Id, CustomPropertyValue.FromNumber(1200));
		await this._editor.SetAsync([1], date.Id, CustomPropertyValue.FromDate(targetDate));
		await this._editor.SetAsync([1], flag.Id, CustomPropertyValue.FromBoolean(true));
		await this._editor.SetAsync([1], choice.Id, CustomPropertyValue.FromChoice(choice.Choices[1].Id));
		await this._editor.AddAsync([1], tags.Id, CustomPropertyValue.FromText("A"));
		await this._editor.AddAsync([1, 2], tags.Id, CustomPropertyValue.FromText("B"));

		// 単一選択時の全 5 型 + 配列型
		await this.SelectAsync(1);
		this.DisplayItems.Count.ShouldBe(6);

		var textItem = this.DisplayItems.Single(x => x.Id == text.Id);
		(textItem.IsSingleValue.Value, textItem.IsMixedSingleValue.Value, textItem.DisplayValue.Value, textItem.CanSearch.Value)
			.ShouldBe((true, false, "山田", true));

		var numberItem = this.DisplayItems.Single(x => x.Id == number.Id);
		(numberItem.IsSingleValue.Value, numberItem.DisplayValue.Value, numberItem.CanSearch.Value)
			.ShouldBe((true, CustomPropertyValueText.FormatNumber(1200), true));

		var dateItem = this.DisplayItems.Single(x => x.Id == date.Id);
		(dateItem.IsSingleValue.Value, dateItem.DisplayValue.Value, dateItem.CanSearch.Value)
			.ShouldBe((true, CustomPropertyValueText.FormatDate(targetDate), true));

		var flagItem = this.DisplayItems.Single(x => x.Id == flag.Id);
		(flagItem.IsSingleValue.Value, flagItem.DisplayValue.Value, flagItem.CanSearch.Value)
			.ShouldBe((true, CustomPropertyValueText.Format(flag, CustomPropertyValue.FromBoolean(true), new StubStringProvider()), true));

		var choiceItem = this.DisplayItems.Single(x => x.Id == choice.Id);
		(choiceItem.IsSingleValue.Value, choiceItem.DisplayValue.Value, choiceItem.CanSearch.Value)
			.ShouldBe((true, "印刷", true));

		var arrayItem = this.DisplayItems.Single(x => x.Id == tags.Id);
		(arrayItem.IsSingleValue.Value, arrayItem.IsMixedSingleValue.Value, arrayItem.DisplayValue.Value, arrayItem.HasChips.Value, arrayItem.CanSearch.Value)
			.ShouldBe((false, false, string.Empty, true, false));
		arrayItem.Chips.Value.All(x => Math.Abs(x.ChipOpacity - 1.0) < 1e-9).ShouldBeTrue();

		// 複数選択時の混在単一値・一部付与配列チップ
		await this._editor.SetAsync([2], number.Id, CustomPropertyValue.FromNumber(800));
		await this.SelectAsync(1, 2);

		var mixedNumber = this.DisplayItems.Single(x => x.Id == number.Id);
		(mixedNumber.IsSingleValue.Value, mixedNumber.IsMixedSingleValue.Value, mixedNumber.DisplayValue.Value, mixedNumber.CanSearch.Value, mixedNumber.HasBreakdown.Value)
			.ShouldBe((false, true, string.Empty, false, true));

		var multiArray = this.DisplayItems.Single(x => x.Id == tags.Id);
		multiArray.Chips.Value.Single(x => x.Text == "A").ChipOpacity.ShouldBeLessThan(1.0);
		multiArray.Chips.Value.Single(x => x.Text == "B").ChipOpacity.ShouldBe(1.0);
	}

	/// <summary>
	/// 保存済みの範囲外警告 <see cref="CustomPropertyDetailItemViewModel.RangeWarning"/> が未保存入力エラー <see cref="CustomPropertyDetailItemViewModel.Message"/> から独立していることを検証します。
	/// </summary>
	[Fact]
	public async Task RangeWarning_IsIndependentFromUnsavedInputError() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._editor.SetAsync([1], price.Id, CustomPropertyValue.FromNumber(120));
		await this.SelectAsync(1);
		var item = this.Items.ShouldHaveSingleItem();

		// 無効入力時のエラーは Message にだけ入り、RangeWarning には出ない
		item.Text.Value = "abc";
		item.Commit();
		item.Message.Value.ShouldBe("Details_CustomProperty_NotNumberError");
		(item.RangeWarning.Value, item.HasRangeWarning.Value).ShouldBe((string.Empty, false));

		// 保存済みの値が範囲外になった場合のみ RangeWarning が立つ
		await this._manager.SetRangeAsync(price.Id, null, 100);
		await WaitUntilAsync(() => item.HasRangeWarning.Value);
		item.RangeWarning.Value.ShouldBe("Details_CustomProperty_OutOfRangeWarning");
	}

	/// <summary>
	/// 数値欄の無効入力が <see cref="CustomPropertyDetailItemViewModel.HasInvalidInput"/> および確定後の <see cref="CustomPropertyDetailItemViewModel.HasInputError"/>（集約含む）に反映され、
	/// 修正・クリア・配列の空確定で解除されることを検証します。
	/// </summary>
	[Fact]
	public async Task ValidationState_TracksInvalidNumberInput_AndClearsWhenFixedOrCleared() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		var scores = await TestCustomProperties.AddPropertyAsync(this._manager, "点数", CustomPropertyValueType.Number, isArray: true);
		await this._manager.SetRangeAsync(price.Id, 0, 1000);
		await this.SelectAsync(1);

		this._sut.AddProperty(price.Id);
		this._sut.AddProperty(scores.Id);
		var priceItem = this.Items.Single(x => x.Id == price.Id);
		var scoresItem = this.Items.Single(x => x.Id == scores.Id);

		// 数値にできない入力中は HasInvalidInput のみ true、Commit で HasInputError も true
		priceItem.Text.Value = "abc";
		(priceItem.HasInvalidInput.Value, this._sut.HasInvalidInput.Value, priceItem.HasInputError.Value, this._sut.HasInputError.Value)
			.ShouldBe((true, true, false, false));

		priceItem.Commit();
		(priceItem.HasInvalidInput.Value, this._sut.HasInvalidInput.Value, priceItem.HasInputError.Value, this._sut.HasInputError.Value)
			.ShouldBe((true, true, true, true));
		(await this.ReadAsync(1, price.Id)).ShouldBeEmpty();

		// 有効な数値に直すと解除され、Commit で保存される
		priceItem.Text.Value = "800";
		(priceItem.HasInvalidInput.Value, this._sut.HasInvalidInput.Value, priceItem.HasInputError.Value, this._sut.HasInputError.Value)
			.ShouldBe((false, false, false, false));
		priceItem.Commit();
		await this.WaitForValuesAsync(1, price.Id, CustomPropertyValue.FromNumber(800));

		// 範囲外の入力は Commit でエラーになり、Clear で解除される
		priceItem.Text.Value = "1001";
		priceItem.Commit();
		(priceItem.HasInvalidInput.Value, this._sut.HasInvalidInput.Value, priceItem.HasInputError.Value, this._sut.HasInputError.Value)
			.ShouldBe((true, true, true, true));
		priceItem.ClearCommand.Execute(Unit.Default);
		await this.WaitForValuesAsync(1, price.Id);
		await WaitUntilAsync(() => !this._sut.HasInputError.Value && !this._sut.HasInvalidInput.Value);

		// 配列数値プロパティで無効入力後に空文字で Commit するとエラーとメッセージが消える
		this._sut.AddProperty(scores.Id);
		scoresItem = this.Items.Single(x => x.Id == scores.Id);
		scoresItem.Text.Value = "abc";
		scoresItem.Commit();
		(scoresItem.HasInputError.Value, this._sut.HasInputError.Value, scoresItem.HasMessage.Value).ShouldBe((true, true, true));

		scoresItem.Text.Value = string.Empty;
		scoresItem.Commit();
		(scoresItem.HasInputError.Value, scoresItem.HasInvalidInput.Value, this._sut.HasInputError.Value, this._sut.HasInvalidInput.Value, scoresItem.HasMessage.Value)
			.ShouldBe((false, false, false, false, false));
	}

	/// <summary>
	/// 保存済みの値が範囲を狭めたことで範囲外警告になっても、未保存入力エラーや不正入力とはみなさないことを検証します。
	/// </summary>
	[Fact]
	public async Task ExistingRangeWarning_DoesNotSetInputErrorOrInvalidInput() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		await this._editor.SetAsync([1], price.Id, CustomPropertyValue.FromNumber(120));
		await this.SelectAsync(1);
		var item = this.Items.ShouldHaveSingleItem();

		await this._manager.SetRangeAsync(price.Id, null, 100);
		await WaitUntilAsync(() => item.HasRangeWarning.Value);

		(item.HasInputError.Value, item.HasInvalidInput.Value, this._sut.HasInputError.Value, this._sut.HasInvalidInput.Value)
			.ShouldBe((false, false, false, false));
	}

	/// <summary>
	/// <see cref="CustomPropertiesDetailViewModel.HasItems"/> と <see cref="CustomPropertiesDetailViewModel.HasCandidates"/> が追加・削除・設定変更に追従することを検証します。
	/// </summary>
	[Fact]
	public async Task HasItems_And_HasCandidates_TrackState() {
		await this._uiThread;
		await this.SeedFilesAsync(1);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		await this.SelectAsync(1);

		(this._sut.HasItems.Value, this._sut.HasCandidates.Value).ShouldBe((false, true));

		this._sut.AddProperty(author.Id);
		(this._sut.HasItems.Value, this._sut.HasCandidates.Value).ShouldBe((true, false));

		this.Items[0].ClearCommand.Execute(Unit.Default);
		await WaitUntilAsync(() => !this._sut.HasItems.Value && this._sut.HasCandidates.Value);

		await this._manager.DeleteAsync(author.Id);
		await WaitUntilAsync(() => !this._sut.HasItems.Value && !this._sut.HasCandidates.Value);
	}

	/// <summary>
	/// 単一混在値の内訳行から一致検索でき、「ほか N 種類」行と「値なし」行は検索できないことを検証します。
	/// </summary>
	[Fact]
	public async Task MixedSingleValue_Breakdown_SearchesValueRowsAndSkipsSummaryRows() {
		await this._uiThread;
		await this.SeedFilesAsync(1, 2, 3, 4, 5, 6);
		var author = await TestCustomProperties.AddPropertyAsync(this._manager, "作者", CustomPropertyValueType.Text);
		for (var i = 1; i <= 5; i++) {
			await this._editor.SetAsync([i], author.Id, CustomPropertyValue.FromText($"作者{i}"));
		}
		await this.SelectAsync(1, 2, 3, 4, 5, 6);

		var breakdown = this.Items.ShouldHaveSingleItem().Breakdown.Value;
		// 値 3 行 + 「ほか 2 種類」 + 「値なし」
		breakdown.Count.ShouldBe(5);
		breakdown.Take(3).ShouldAllBe(x => x.CanSearch);
		breakdown[3].CanSearch.ShouldBeFalse();
		breakdown[4].CanSearch.ShouldBeFalse();

		this.SeedExistingSearchCondition();
		var updated = this.ExpectNextSearchUpdate();
		this._sut.SearchByBreakdownItem(breakdown[0]);
		await updated;

		var condition = this._searchConditions.ShouldHaveSingleItem().ShouldBeOfType<CustomPropertySearchCondition>();
		condition.CustomPropertyId.ShouldBe(author.Id);
		condition.Operator.ShouldBe(CustomPropertySearchOperator.Equal);
		condition.Value.ShouldBe(breakdown[0].Label);
		condition.IsConfigured.ShouldBeTrue();

		// 追加先を指定すると、今の条件を残して足す
		var added = this.ExpectNextSearchUpdate();
		this._sut.SearchByBreakdownItem(breakdown[1], SearchConditionRowTarget.FirstRow);
		await added;
		this._searchConditions.Cast<CustomPropertySearchCondition>().Select(x => x.Value).ShouldBe([breakdown[0].Label, breakdown[1].Label]);

		// 検索不可の行では条件を変更しない
		this.SeedExistingSearchCondition();
		this._sut.SearchByBreakdownItem(breakdown[3]);
		this._sut.SearchByBreakdownItem(breakdown[4]);
		this._searchConditions.ShouldHaveSingleItem().ShouldBeOfType<WordSearchCondition>();
	}

	/// <summary>
	/// 既存の検索条件としてダミーの単語条件を 1 件設定します。
	/// </summary>
	private void SeedExistingSearchCondition() {
		this._searchConditions.Clear();
		this._searchConditions.Add(new WordSearchCondition { Word = "existing" });
	}

	/// <summary>
	/// 次の検索条件更新の完了を待つタスクを作成します。
	/// </summary>
	/// <returns>更新完了タスク</returns>
	private Task ExpectNextSearchUpdate() {
		this._nextSearchUpdate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		return this._nextSearchUpdate.Task.WaitAsync(TestTimeouts.Wait);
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
	/// ファイルをデータベースに登録します。
	/// </summary>
	/// <param name="ids">ファイルの ID</param>
	private Task SeedFilesAsync(params long[] ids) {
		return TestMediaItems.SeedAsync(this._dbFactory, [.. ids.Select(x => TestMediaItems.Create(x))]);
	}

	/// <summary>
	/// 画像のファイルを選び、値を読み込み終わるまで待ちます。
	/// </summary>
	/// <param name="ids">選ぶファイルの ID</param>
	private Task SelectAsync(params long[] ids) {
		return this.SelectAsync([.. ids.Select(x => (x, MediaType.Image))]);
	}

	/// <summary>
	/// 種類を指定したファイルを選び、値を読み込み終わるまで待ちます。
	/// </summary>
	/// <param name="files">選ぶファイルの ID と種類</param>
	private async Task SelectAsync(params (long Id, MediaType MediaType)[] files) {
		var loaded = this._model.Detail.Skip(1).FirstAsync(x => x.MediaItemIds.SequenceEqual(files.Select(y => y.Id))).WaitAsync(TestTimeouts.Wait);
		this._sut.SetTargetFiles([.. files.Select(x => Mock.Of<IMediaItemModel>(y => y.Id == x.Id && y.MediaType == x.MediaType))]);
		await loaded;
	}

	/// <summary>
	/// ファイルに入っている値を読みます。
	/// </summary>
	/// <param name="mediaItemId">ファイルの ID</param>
	/// <param name="customPropertyId">カスタムプロパティの ID</param>
	/// <returns>値</returns>
	private async Task<IReadOnlyList<CustomPropertyValue>> ReadAsync(long mediaItemId, int customPropertyId) {
		return (await this._editor.ReadAsync([mediaItemId]))[mediaItemId].Get(customPropertyId);
	}

	/// <summary>
	/// ファイルに入っている値が、期待した値になるまで待ちます。
	/// </summary>
	/// <param name="mediaItemId">ファイルの ID</param>
	/// <param name="customPropertyId">カスタムプロパティの ID</param>
	/// <param name="expected">期待する値</param>
	private async Task WaitForValuesAsync(long mediaItemId, int customPropertyId, params CustomPropertyValue[] expected) {
		var deadline = DateTime.UtcNow + TestTimeouts.Wait;
		IReadOnlyList<CustomPropertyValue> actual;
		while (!(actual = await this.ReadAsync(mediaItemId, customPropertyId)).SequenceEqual(expected) && DateTime.UtcNow < deadline) {
			await Task.Delay(5);
		}
		actual.ShouldBe(expected);
	}
}