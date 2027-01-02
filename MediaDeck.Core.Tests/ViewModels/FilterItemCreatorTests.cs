using System.Windows.Input;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Services.PropertyValues;
using MediaDeck.ViewModels.Dialogs;
using MediaDeck.ViewModels.Filters;
using MediaDeck.ViewModels.Filters.FilterItemCreators;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// 管理画面でフィルター項目を入力する <see cref="IFilterCreatorViewModel"/> の各実装について、
/// 入力と追加ボタンの状態、追加されるフィルターの内容を検証するテスト。
/// </summary>
public sealed class FilterItemCreatorTests : IDisposable {
	private readonly StubStringProvider _strings = new();
	private readonly FilteringConditionEditor _editor = new(new FilterObject());
	private readonly FilteringConditionEditorViewModel _condition;
	private readonly ReactiveProperty<FilteringConditionEditorViewModel?> _target;
	private readonly Mock<IPropertyValueSuggestionProvider> _suggestions = new();
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <summary>
	/// <see cref="FilterItemCreatorTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FilterItemCreatorTests() {
		this._condition = new FilteringConditionEditorViewModel(this._editor, this._strings, TestCustomProperties.CreateManager(), _ => { }, _ => { });
		this._target = new ReactiveProperty<FilteringConditionEditorViewModel?>(this._condition);
		this._suggestions
			.Setup(x => x.GetMediaItemPropertyValuesAsync(It.IsAny<string>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((string name, string? _, int _, CancellationToken _) => new PropertyValueSuggestionResult([$"{name} の候補"], true));
		this._suggestions
			.Setup(x => x.GetCustomPropertyValuesAsync(It.IsAny<int>(), It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new PropertyValueSuggestionResult([], true));
	}

	/// <inheritdoc />
	public void Dispose() {
		this._target.Dispose();
		this._condition.Dispose();
		this._editor.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// お気に入りは、何も入力しなくても、選んだ側で追加できることを検証します。
	/// </summary>
	[Fact]
	public void Favorite_AddsSelectedState() {
		using var creator = new FavoriteFilterCreatorViewModel(this._target, this._strings);

		this.Add<FavoriteFilterItemObject>(creator).IsFavorite.ShouldBeTrue();

		creator.IsFavorite.Value = creator.IsFavoriteList.Single(x => !x.Value);
		this.Add<FavoriteFilterItemObject>(creator).IsFavorite.ShouldBeFalse();
	}

	/// <summary>
	/// クラウドのみのファイルのフィルターは、何も入力しなくても、選んだ側で追加できることを検証します。
	/// </summary>
	[Fact]
	public void CloudOnly_AddsSelectedState() {
		using var creator = new CloudOnlyFilterCreatorViewModel(this._target, this._strings);

		this.Add<CloudOnlyFilterItemObject>(creator).IsCloudOnly.ShouldBeTrue();

		creator.IsCloudOnly.Value = creator.IsCloudOnlyList.Single(x => !x.Value);
		this.Add<CloudOnlyFilterItemObject>(creator).IsCloudOnly.ShouldBeFalse();
	}

	/// <summary>
	/// 今日からさかのぼる日時は、正しい長さを入力しているときだけ追加できることを検証します。
	/// </summary>
	[Fact]
	public void DateTime_Relative_RequiresValidAmount() {
		using var creator = new DateTimeFilterCreatorViewModel(this._target, this._strings);
		creator.IsRelativeMode.Value.ShouldBeTrue();

		foreach (var invalid in new[] { double.NaN, 0, DateTimeFilterCreatorViewModel.MaxAmount + 1 }) {
			creator.AmountValue.Value = invalid;
			CanAdd(creator).ShouldBeFalse();
		}

		creator.AmountValue.Value = 3;
		creator.Unit.Value = creator.UnitList.Single(x => x.Value == DateTimeFilterUnit.Month);
		var filter = this.Add<DateTimeFilterItemObject>(creator);
		(filter.Target, filter.Mode, filter.Amount, filter.Unit).ShouldBe((DateTimeFilterTarget.TakenTime, DateTimeFilterMode.Within, 3, DateTimeFilterUnit.Month));
	}

	/// <summary>
	/// 期間は片方だけでも追加でき、開始日が終了日より後のときは追加できないことを検証します。
	/// </summary>
	[Fact]
	public void DateTime_Range_RequiresOrderedDates() {
		using var creator = new DateTimeFilterCreatorViewModel(this._target, this._strings);
		creator.Mode.Value = creator.ModeList.Value.Single(x => x.Value == DateTimeFilterMode.Range);
		creator.IsRangeMode.Value.ShouldBeTrue();
		CanAdd(creator).ShouldBeFalse();

		creator.FromDate.Value = new DateTimeOffset(2026, 3, 2, 0, 0, 0, TimeSpan.FromHours(9));
		CanAdd(creator).ShouldBeTrue();
		creator.ToDate.Value = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.FromHours(9));
		CanAdd(creator).ShouldBeFalse();
		creator.ToDate.Value = new DateTimeOffset(2026, 3, 2, 0, 0, 0, TimeSpan.FromHours(9));

		var filter = this.Add<DateTimeFilterItemObject>(creator);
		(filter.From, filter.To, filter.Amount).ShouldBe((new DateOnly(2026, 3, 2), new DateOnly(2026, 3, 2), null));
	}

	/// <summary>
	/// 必ず記録されている日時では、記録の有無を選べず、選んでいたときは期間の指定に戻ることを検証します。
	/// </summary>
	[Fact]
	public void DateTime_Target_ChangesSelectableModes() {
		using var creator = new DateTimeFilterCreatorViewModel(this._target, this._strings);
		creator.Mode.Value = creator.ModeList.Value.Single(x => x.Value == DateTimeFilterMode.HasNoValue);
		CanAdd(creator).ShouldBeTrue();

		creator.Target.Value = creator.TargetList.Single(x => x.Value == DateTimeFilterTarget.ModifiedTime);

		creator.ModeList.Value.ShouldNotContain(x => x.Value == DateTimeFilterMode.HasNoValue);
		creator.Mode.Value.ShouldNotBeNull().Value.ShouldBe(DateTimeFilterMode.Within);

		creator.Target.Value = creator.TargetList.Single(x => x.Value == DateTimeFilterTarget.LastViewedTime);
		creator.ModeList.Value.ShouldContain(x => x.Value == DateTimeFilterMode.HasNoValue);
	}

	/// <summary>
	/// ファイルサイズを単位付きで入力でき、読み取れない値や逆転した範囲では追加できないことを検証します。
	/// </summary>
	[Theory]
	[InlineData("1KB", "2MB", true, 1024L, 2097152L)]
	[InlineData("", "500", true, null, 500L)]
	[InlineData("", "", false, null, null)]
	[InlineData("abc", "1MB", false, null, null)]
	[InlineData("2MB", "1MB", false, null, null)]
	public void FileSize_ParsesRange(string min, string max, bool canAdd, long? minBytes, long? maxBytes) {
		using var creator = new FileSizeFilterCreatorViewModel(this._target, this._strings);
		creator.MinSizeText.Value = min;
		creator.MaxSizeText.Value = max;

		CanAdd(creator).ShouldBe(canAdd);
		if (canAdd) {
			var filter = this.Add<FileSizeFilterItemObject>(creator);
			(filter.MinBytes, filter.MaxBytes).ShouldBe((minBytes, maxBytes));
		}
	}

	/// <summary>
	/// 画面に並べたファイルサイズのプリセットが、どれも追加できる範囲になり、クリアで空に戻ることを検証します。
	/// </summary>
	[Fact]
	public void FileSize_Presets_FillValidRange() {
		using var creator = new FileSizeFilterCreatorViewModel(this._target, this._strings);
		foreach (var preset in new[] { "Under1MB", "1MBTo10MB", "10MBTo100MB", "100MBTo1GB", "1GBPlus" }) {
			creator.ApplyPresetCommand.Execute(preset);
			CanAdd(creator).ShouldBeTrue(preset);
		}

		creator.ApplyPresetCommand.Execute("Clear");

		(creator.MinSizeText.Value, creator.MaxSizeText.Value).ShouldBe((string.Empty, string.Empty));
		CanAdd(creator).ShouldBeFalse();
	}

	/// <summary>
	/// 拡張子を、区切り文字・先頭の点・大文字をそろえ、重複を除いて追加することを検証します。
	/// </summary>
	[Fact]
	public void Extension_NormalizesInput() {
		using var creator = new ExtensionFilterCreatorViewModel(this._target, this._strings);
		creator.ExtensionsText.Value = " . , ";
		CanAdd(creator).ShouldBeFalse();

		creator.ExtensionsText.Value = ".JPG、*.png jpg,webp";
		this.Add<ExtensionFilterItemObject>(creator).Extensions.ShouldBe(["jpg", "png", "webp"]);
		creator.ExtensionsText.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 使用回数のプリセットと、逆転した範囲の扱いを検証します。
	/// </summary>
	[Fact]
	public void UsageCount_PresetsAndRange() {
		using var creator = new UsageCountFilterCreatorViewModel(this._target, this._strings);
		CanAdd(creator).ShouldBeFalse();

		creator.ApplyPresetCommand.Execute("Zero");
		this.Add<UsageCountFilterItemObject>(creator).Max.ShouldBe(0);

		creator.MinValue.Value = 5;
		creator.MaxValue.Value = 4;
		CanAdd(creator).ShouldBeFalse();

		creator.MaxValue.Value = double.NaN;
		var filter = this.Add<UsageCountFilterItemObject>(creator);
		(filter.Min, filter.Max).ShouldBe((5, null));
	}

	/// <summary>
	/// 調べる機材を変えると候補が変わり、前後の空白を除いた名前で追加することを検証します。
	/// </summary>
	[Fact]
	public async Task Camera_LoadsSuggestionsForTarget() {
		using var creator = new CameraFilterCreatorViewModel(this._target, this._strings, this._suggestions.Object, NullLogger<CameraFilterCreatorViewModel>.Instance);
		this._suggestions.VerifyNoOtherCalls();

		creator.IsSelected.Value = true;
		await creator.PendingSuggestionTask;
		creator.Suggestions.Value.ShouldBe(["CameraModel の候補"]);

		creator.Target.Value = creator.TargetList.Single(x => x.Value == CameraFilterTarget.Lens);
		await creator.PendingSuggestionTask;
		creator.Suggestions.Value.ShouldBe(["LensModel の候補"]);

		creator.Text.Value = "  ";
		CanAdd(creator).ShouldBeFalse();
		creator.Text.Value = " 35mm ";
		var filter = this.Add<CameraFilterItemObject>(creator);
		(filter.Target, filter.Text).ShouldBe((CameraFilterTarget.Lens, "35mm"));
	}

	/// <summary>
	/// 説明の有無に切り替えると、文字列を入力しなくても追加できることを検証します。
	/// </summary>
	[Fact]
	public void Description_SwitchesBetweenTextAndPresence() {
		using var creator = new DescriptionFilterCreatorViewModel(this._target, this._strings);
		creator.IsTextMode.Value.ShouldBeTrue();
		CanAdd(creator).ShouldBeFalse();
		creator.Text.Value = "海";
		this.Add<DescriptionFilterItemObject>(creator).Text.ShouldBe("海");

		creator.Mode.Value = creator.ModeList.Single(x => x.Value == DescriptionFilterMode.Presence);
		creator.IsPresenceMode.Value.ShouldBeTrue();
		creator.Presence.Value = creator.PresenceList.Single(x => x.Value == SearchTypeInclude.Exclude);
		var filter = this.Add<DescriptionFilterItemObject>(creator);
		(filter.Text, filter.SearchType).ShouldBe((null, SearchTypeInclude.Exclude));
	}

	/// <summary>
	/// 既存のカテゴリに加えた、タグの有無・向き・読み込み状態を、切り替えて追加できることを検証します。
	/// </summary>
	[Fact]
	public void ExistingCategories_SwitchToAddedConditions() {
		using var tag = new TagFilterCreatorViewModel(this._target, this._strings, new Mock<ITagsManager> { DefaultValue = DefaultValue.Mock }.Object);
		CanAdd(tag).ShouldBeFalse();
		tag.Mode.Value = tag.ModeList.Single(x => x.Value == TagFilterMode.Presence);
		tag.HasTags.Value = tag.HasTagsList.Single(x => !x.Value);
		this.Add<TagPresenceFilterItemObject>(tag).HasTags.ShouldBeFalse();

		using var resolution = new ResolutionFilterCreatorViewModel(this._target, this._strings);
		CanAdd(resolution).ShouldBeFalse();
		resolution.Mode.Value = resolution.ModeList.Single(x => x.Value == ResolutionFilterMode.Orientation);
		resolution.Orientation.Value = resolution.OrientationList.Single(x => x.Value == MediaOrientation.Portrait);
		this.Add<OrientationFilterItemObject>(resolution).Orientation.ShouldBe(MediaOrientation.Portrait);

		using var exists = new ExistsFilterCreatorViewModel(this._target, this._strings);
		exists.Mode.Value = exists.ModeList.Single(x => x.Value == ExistsFilterMode.HealthStatus);
		this.Add<HealthStatusFilterItemObject>(exists).Status.ShouldBe(FileHealthStatus.ReadError);
	}

	/// <summary>
	/// カスタムプロパティを選ぶと、値の種類に合う入力欄に替わり、入力した値で追加することを検証します。
	/// </summary>
	[Fact]
	public async Task CustomProperty_UsesInputForValueType() {
		var manager = TestCustomProperties.CreateManager(this._dbFactory);
		using var creator = this.CreateCustomPropertyCreator(manager);
		creator.HasProperties.Value.ShouldBeFalse();
		CanAdd(creator).ShouldBeFalse();

		var author = await TestCustomProperties.AddPropertyAsync(manager, "作者", CustomPropertyValueType.Text);
		var price = await TestCustomProperties.AddPropertyAsync(manager, "価格", CustomPropertyValueType.Number);
		creator.HasProperties.Value.ShouldBeTrue();
		creator.SelectedProperty.Value.ShouldNotBeNull().Value.Id.ShouldBe(author.Id);
		creator.Input.Value.ShouldNotBeNull().IsTextInput.ShouldBeTrue();
		CanAdd(creator).ShouldBeFalse();

		creator.SelectedProperty.Value = creator.Properties.Value.Single(x => x.Value.Id == price.Id);
		var input = creator.Input.Value.ShouldNotBeNull();
		input.IsNumberInput.ShouldBeTrue();
		input.SelectedOperator.Value = input.OperatorItems.Single(x => x.Value == CustomPropertySearchOperator.GreaterThan);
		input.InputText.Value = "abc";
		CanAdd(creator).ShouldBeFalse();
		input.InputText.Value = "500";

		var filter = this.Add<CustomPropertyFilterItemObject>(creator);
		(filter.CustomPropertyId, filter.Operator, filter.Value).ShouldBe((price.Id, CustomPropertySearchOperator.GreaterThan, "500"));

		input.SelectedOperator.Value = input.OperatorItems.Single(x => x.Value == CustomPropertySearchOperator.HasNoValue);
		this.Add<CustomPropertyFilterItemObject>(creator).Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 選んでいるカスタムプロパティの名前を変えても選択を保ち、削除すると別のプロパティを選び直すことを検証します。
	/// </summary>
	[Fact]
	public async Task CustomProperty_FollowsDefinitionChanges() {
		var manager = TestCustomProperties.CreateManager(this._dbFactory);
		var author = await TestCustomProperties.AddPropertyAsync(manager, "作者", CustomPropertyValueType.Text);
		var price = await TestCustomProperties.AddPropertyAsync(manager, "価格", CustomPropertyValueType.Number);
		using var creator = this.CreateCustomPropertyCreator(manager);
		creator.SelectedProperty.Value = creator.Properties.Value.Single(x => x.Value.Id == price.Id);

		await manager.RenameAsync(price.Id, "値段");
		creator.SelectedProperty.Value.ShouldNotBeNull().DisplayString.ShouldBe("値段");

		await manager.DeleteAsync(price.Id);
		creator.SelectedProperty.Value.ShouldNotBeNull().Value.Id.ShouldBe(author.Id);

		await manager.DeleteAsync(author.Id);
		creator.SelectedProperty.Value.ShouldBeNull();
		creator.Input.Value.ShouldBeNull();
		CanAdd(creator).ShouldBeFalse();
	}

	private CustomPropertyFilterCreatorViewModel CreateCustomPropertyCreator(CustomPropertiesManager manager) {
		return new CustomPropertyFilterCreatorViewModel(this._target, this._strings, manager, this._suggestions.Object, NullLogger<CustomPropertyComparisonDialogViewModel>.Instance);
	}

	private static bool CanAdd(IFilterCreatorViewModel creator) {
		return ((ICommand)creator.AddFilterCommand).CanExecute(null);
	}

	/// <summary>
	/// 追加ボタンが押せることを確かめてから押し、追加されたフィルターを返します。
	/// </summary>
	private T Add<T>(IFilterCreatorViewModel creator) where T : IFilterItemObject {
		CanAdd(creator).ShouldBeTrue();
		((ICommand)creator.AddFilterCommand).Execute(null);
		return this._editor.FilterItemObjects[^1].ShouldBeOfType<T>();
	}
}