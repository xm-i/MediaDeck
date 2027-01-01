using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.ViewModels.Panes.StatusPanes;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.StatusPanes;

/// <summary>
/// <see cref="SelectedFileInfoViewModel"/> の単体テスト。
/// </summary>
public sealed class SelectedFileInfoViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousContext = SynchronizationContext.Current;
	private readonly CultureInfo _originalCulture = CultureInfo.CurrentCulture;
	private readonly CultureInfo _originalUICulture = CultureInfo.CurrentUICulture;
	private readonly DisplayItemsConfigModel _config = new();
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly CustomPropertiesManager _customProperties;
	private readonly ObservableList<ITagModel> _tags = [];
	private readonly Subject<ITagModel> _tagChanged = new();
	private readonly Subject<Unit> _usageCountChanged = new();
	private readonly SelectedFileInfoViewModel _sut;

	/// <summary>
	/// 書式が実行環境の地域設定に左右されないよう、カルチャを固定します。UI スレッドの代わりに、その場で実行する同期コンテキストを使います。
	/// </summary>
	public SelectedFileInfoViewModelTests() {
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());
		CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
		CultureInfo.CurrentUICulture = CultureInfo.InvariantCulture;
		this._customProperties = TestCustomProperties.CreateManager(this._dbFactory, displayItems: this._config);
		var strings = new Mock<IStringProvider>();
		strings.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => key == "Common_ListSeparator" ? ", " : key);
		strings.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns((string key, object?[] args) => key == "SearchToken_ToolTipFormat" ? $"{args[0]}: {args[1]}" : $"{key}({string.Join('|', args)})");
		strings.Setup(x => x.GetPluralString(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<object?[]>()))
			.Returns((string key, long _, object?[] args) => $"{key}({string.Join('|', args)})");
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.SetupGet(x => x.Tags).Returns(this._tags);
		tagsManager.SetupGet(x => x.TagChanged).Returns(this._tagChanged);
		tagsManager.SetupGet(x => x.UsageCountChanged).Returns(this._usageCountChanged);
		this._sut = new SelectedFileInfoViewModel(this._config, new MediaCardItemFormatter(strings.Object, this._customProperties), tagsManager.Object, this._customProperties, strings.Object);
	}

	/// <summary>
	/// 表示している文字列（左から並べた順）
	/// </summary>
	private string[] Texts {
		get {
			return [.. this._sut.Items.Value.Select(x => x.Content.Text)];
		}
	}

	/// <summary>
	/// テスト対象を破棄し、カルチャと同期コンテキストを元に戻します。
	/// </summary>
	public void Dispose() {
		this._sut.Dispose();
		this._tagChanged.Dispose();
		this._usageCountChanged.Dispose();
		this._customProperties.Dispose();
		this._dbFactory.Dispose();
		CultureInfo.CurrentCulture = this._originalCulture;
		CultureInfo.CurrentUICulture = this._originalUICulture;
		SynchronizationContext.SetSynchronizationContext(this._previousContext);
	}

	/// <summary>
	/// 1 件だけ選ぶと、初期状態の項目のうち値のあるものだけが左から並び、選択を外すと消えることを検証します。
	/// </summary>
	[Fact]
	public void SetFiles_Single_ShowsItemsWithValues() {
		this._sut.HasItems.Value.ShouldBeFalse();

		this._sut.SetFiles([CreateFile().Object]);
		this._sut.HasItems.Value.ShouldBeTrue();
		this.Texts.ShouldBe(["clip.mp4", "11/02/2026 09:12", "1920×1080", "1:23", "2.00 KB"]);
		this._sut.Items.Value.Select(x => (x.IsPrimary, x.CanShrink)).ShouldBe([(true, true), (false, false), (false, false), (false, false), (false, false)]);

		var image = CreateFile();
		image.SetupGet(x => x.Duration).Returns((double?)null);
		image.SetupGet(x => x.Resolution).Returns((ComparableSize?)null);
		this._sut.SetFiles([image.Object]);
		this.Texts.ShouldBe(["clip.mp4", "11/02/2026 09:12", "2.00 KB"]);

		this._sut.SetFiles([]);
		this._sut.Items.Value.ShouldBeEmpty();
		this._sut.HasItems.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 設定で選んだ項目がその順に並び、アイコンだけの項目も出て、見ただけでは分からない値には名前の入ったツールチップが付くことを検証します。
	/// </summary>
	[Fact]
	public void SetFiles_Single_UsesSelectedItems() {
		this._config.StatusBarItems.Value = [new(DisplayItemIds.ModifiedTime), new(DisplayItemIds.Favorite), new("Unknown"), new(DisplayItemIds.Rate), new(DisplayItemIds.FilePath)];
		var file = CreateFile();
		file.SetupGet(x => x.IsFavorite).Returns(true);
		file.SetupGet(x => x.Rate).Returns(4);
		this._sut.SetFiles([file.Object]);

		this._sut.Items.Value.Select(x => x.ItemId).ShouldBe([DisplayItemIds.ModifiedTime, DisplayItemIds.Favorite, DisplayItemIds.Rate, DisplayItemIds.FilePath]);
		this.Texts.ShouldBe(["11/03/2026 09:12", string.Empty, "4", "/media/clip.mp4"]);
		this._sut.Items.Value[1].Content.Glyph.ShouldNotBeNull();
		this._sut.Items.Value.Select(x => x.ToolTip).ShouldBe(["Details_Property_ModifiedTime: 11/03/2026 09:12", "SearchProperty_IsFavorite", "★★★★", "/media/clip.mp4"]);
		this._sut.Items.Value.Select(x => x.CanShrink).ShouldBe([false, false, false, true]);
	}

	/// <summary>
	/// 設定で選べるすべての項目を、値があれば表示できることを検証します。
	/// </summary>
	[Fact]
	public void SetFiles_Single_CoversAllStatusBarItems() {
		var file = CreateFile();
		file.SetupGet(x => x.IsFavorite).Returns(true);
		file.SetupGet(x => x.Rate).Returns(4);
		file.SetupGet(x => x.FileCount).Returns(12);
		file.SetupGet(x => x.TakenTime).Returns(DateTime.UnixEpoch);
		file.SetupGet(x => x.LastAccessTime).Returns(DateTime.UnixEpoch);
		file.SetupGet(x => x.LastViewedTime).Returns(DateTime.UnixEpoch);
		file.SetupGet(x => x.RegisteredTime).Returns(DateTime.UnixEpoch);
		file.SetupGet(x => x.CameraModel).Returns("Camera A");
		file.SetupGet(x => x.LensModel).Returns("Lens A");
		file.SetupGet(x => x.Description).Returns("説明");
		file.SetupGet(x => x.Tags).Returns([Mock.Of<ITagModel>(x => x.TagName == "海")]);
		this._config.StatusBarItems.Value = [.. DisplayItemCatalog.StatusBarItems.Select(x => new DisplayItemEntry(x))];

		this._sut.SetFiles([file.Object]);

		this._sut.Items.Value.Select(x => x.ItemId).ShouldBe(DisplayItemCatalog.StatusBarItems);
		this._sut.Items.Value.ShouldAllBe(x => !string.IsNullOrWhiteSpace(x.ToolTip));
	}

	/// <summary>
	/// 複数選ぶと、選んだ項目にかかわらず件数と合計サイズになり、<see cref="SelectedFileInfoViewModel.Refresh"/> で合計を作り直すことを検証します。
	/// </summary>
	[Fact]
	public void SetFiles_Multiple_ShowsCountAndTotalSize() {
		this._config.StatusBarItems.Value = [new(DisplayItemIds.Rate)];
		var files = Enumerable.Range(0, 1200).Select(_ => CreateFile()).ToArray();
		this._sut.SetFiles([.. files.Select(x => x.Object)]);

		this.Texts.ShouldBe(["Details_Summary_SelectedCountFormat(1,200)", "Details_Summary_TotalFormat(2.34 MB)"]);
		this._sut.Items.Value.Select(x => x.IsPrimary).ShouldBe([true, false]);
		this._sut.Items.Value.ShouldAllBe(x => !x.CanShrink);

		files[0].SetupGet(x => x.FileSize).Returns(1024 * 1024);
		this._sut.Refresh();
		this.Texts[1].ShouldBe("Details_Summary_TotalFormat(3.34 MB)");
	}

	/// <summary>
	/// 設定ですべての項目を外すと、何件選んでも何も表示しないことを検証します。
	/// </summary>
	[Fact]
	public void SetFiles_WithoutItems_ShowsNothing() {
		this._config.StatusBarItems.Value = [];

		this._sut.SetFiles([CreateFile().Object]);
		this._sut.HasItems.Value.ShouldBeFalse();

		this._sut.SetFiles([CreateFile().Object, CreateFile().Object]);
		this._sut.HasItems.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 選択したまま設定を変えると、選び直さなくても表示が変わることを検証します。
	/// </summary>
	[Fact]
	public void ConfigChanged_UpdatesItems() {
		this._sut.SetFiles([CreateFile().Object]);

		this._config.StatusBarItems.Value = [new(DisplayItemIds.FileSize), new(DisplayItemIds.FileName)];
		this.Texts.ShouldBe(["2.00 KB", "clip.mp4"]);

		this._config.StatusBarItems.Value = null;
		this.Texts.Length.ShouldBe(DisplayItemCatalog.DefaultStatusBarItems.Count);
	}

	/// <summary>
	/// 選択中のファイルの変更だけを受け取り、表示が変わらないときは作り直さないことを検証します。
	/// </summary>
	[Fact]
	public void FileChanged_UpdatesOnlySelectedFile() {
		using var changed = new Subject<Unit>();
		using var otherChanged = new Subject<Unit>();
		var file = CreateFile(changed);
		this._config.StatusBarItems.Value = [new(DisplayItemIds.FileName), new(DisplayItemIds.Rate)];
		this._sut.SetFiles([file.Object]);
		this.Texts.ShouldBe(["clip.mp4"]);

		var items = this._sut.Items.Value;
		changed.OnNext(Unit.Default);
		this._sut.Items.Value.ShouldBeSameAs(items);

		file.SetupGet(x => x.Rate).Returns(3);
		changed.OnNext(Unit.Default);
		this.Texts.ShouldBe(["clip.mp4", "3"]);

		var other = CreateFile(otherChanged);
		this._sut.SetFiles([other.Object]);
		file.SetupGet(x => x.Rate).Returns(5);
		changed.OnNext(Unit.Default);
		this.Texts.ShouldBe(["clip.mp4"]);
	}

	/// <summary>
	/// ファイルの変更としては通知されないタグの付け外しと名前の変更も、選択したまま反映されることを検証します。
	/// </summary>
	[Fact]
	public void TagsChanged_UpdatesItems() {
		var tag = new Mock<ITagModel>();
		tag.SetupGet(x => x.TagName).Returns("海");
		this._tags.Add(tag.Object);
		var fileTags = new List<ITagModel>();
		var file = CreateFile();
		file.SetupGet(x => x.Tags).Returns(fileTags);
		this._config.StatusBarItems.Value = [new(DisplayItemIds.Tags)];
		this._sut.SetFiles([file.Object]);
		this._sut.HasItems.Value.ShouldBeFalse();

		fileTags.Add(tag.Object);
		this._usageCountChanged.OnNext(Unit.Default);
		this.Texts.ShouldBe(["海"]);

		tag.SetupGet(x => x.TagName).Returns("空");
		this._tagChanged.OnNext(tag.Object);
		this.Texts.ShouldBe(["空"]);

		tag.SetupGet(x => x.DisposeState).Returns(DisposeState.Disposed);
		this._tags.Remove(tag.Object);
		this._sut.HasItems.Value.ShouldBeFalse();
	}

	/// <summary>
	/// カスタムプロパティは名前と値を出し、名前の変更と削除にも選択したまま追従することを検証します。
	/// </summary>
	[Fact]
	public async Task CustomProperty_FollowsDefinition() {
		var price = await TestCustomProperties.AddPropertyAsync(this._customProperties, "価格", CustomPropertyValueType.Number);
		var file = CreateFile();
		file.SetupGet(x => x.CustomPropertyValues)
			.Returns(new CustomPropertyValueSet([(price.Id, CustomPropertyValue.FromNumber(100))]));
		this._config.StatusBarItems.Value = [new(DisplayItemIds.FileName), new(DisplayItemIds.CreateCustomPropertyItemId(price.Id))];
		this._sut.SetFiles([file.Object]);
		this.Texts.ShouldBe(["clip.mp4", "価格: 100"]);
		this._sut.Items.Value[1].CanShrink.ShouldBeTrue();

		await this._customProperties.RenameAsync(price.Id, "購入価格");
		this.Texts.ShouldBe(["clip.mp4", "購入価格: 100"]);

		await this._customProperties.DeleteAsync(price.Id);
		this.Texts.ShouldBe(["clip.mp4"]);
	}

	/// <summary>
	/// 動画ファイルのモックを作成します。
	/// </summary>
	/// <param name="changed">ファイルの変更の通知（省略時は通知しない）</param>
	/// <returns>ファイルのモック</returns>
	private static Mock<IMediaItemModel> CreateFile(Subject<Unit>? changed = null) {
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Changed).Returns(changed ?? Observable.Never<Unit>());
		file.SetupGet(x => x.FilePath).Returns("/media/clip.mp4");
		file.SetupGet(x => x.MediaType).Returns(MediaType.Video);
		file.SetupGet(x => x.CreationTime).Returns(new DateTime(2026, 11, 2, 9, 12, 30));
		file.SetupGet(x => x.ModifiedTime).Returns(new DateTime(2026, 11, 3, 9, 12, 30));
		file.SetupGet(x => x.FileSize).Returns(2048);
		file.SetupGet(x => x.Resolution).Returns(new ComparableSize(1920, 1080));
		file.SetupGet(x => x.Duration).Returns(83.9);
		file.SetupGet(x => x.Description).Returns(string.Empty);
		file.SetupGet(x => x.Tags).Returns([]);
		return file;
	}

	/// <summary>
	/// 送られた処理をその場で実行する同期コンテキスト。
	/// </summary>
	private sealed class InlineSynchronizationContext : SynchronizationContext {
		/// <inheritdoc />
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}