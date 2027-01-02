using MediaDeck.Common.Base;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Primitives;
using MediaDeck.Core.Services.Database;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="PropertiesDetailViewModel"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class PropertiesDetailViewModelTests : IDisposable {
	private static long _lastFileId;
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 複数選択時だけ、件数と種別の内訳を表示することを検証します。
	/// </summary>
	[Fact]
	public void SelectionSummary_IsShownOnlyForMultipleSelection() {
		using var sut = this.CreateViewModel();

		sut.TargetFiles.Value = [CreateFile(-1)];
		sut.IsMultipleSelection.Value.ShouldBeFalse();
		sut.SelectedCountText.Value.ShouldBeEmpty();
		sut.MediaTypeSummary.Value.ShouldBeEmpty();

		sut.TargetFiles.Value = [CreateFile(-1, MediaType.Video), CreateFile(-1), CreateFile(-1)];
		sut.IsMultipleSelection.Value.ShouldBeTrue();
		sut.SelectedCountText.Value.ShouldBe("Details_Summary_SelectedCountFormat(3)");
		sut.MediaTypeSummary.Value.ShouldBe(
			"Details_Summary_MediaTypeCountFormat(FilterCreator_MediaType_Image|2), Details_Summary_MediaTypeCountFormat(FilterCreator_MediaType_Video|1)");
	}

	/// <summary>
	/// 評価のキャプションに、評価が混ざっているときだけ平均と未評価の件数を示すことを検証します。
	/// </summary>
	[Theory]
	[InlineData(new[] { 4 }, "4")]
	[InlineData(new[] { 4, 4 }, "4")]
	[InlineData(new[] { -1, -1 }, "")]
	[InlineData(new[] { 2, 4 }, "Details_Summary_RateAverageFormat(3)")]
	[InlineData(new[] { 5, -1 }, "Details_Summary_RateAverageFormat(5) (Details_Summary_UnratedCountFormat(1))")]
	public void RateCaption_DescribesMixedRates(int[] rates, string expected) {
		using var sut = this.CreateViewModel();

		sut.TargetFiles.Value = [.. rates.Select(x => CreateFile(x))];

		sut.RateCaption.Value.ShouldBe(expected);
	}

	/// <summary>
	/// 評価が混ざっているときに平均と同じ星を押した場合だけ、評価なしに戻さずその評価にそろえることを検証します。
	/// </summary>
	[Theory]
	[InlineData(new[] { 2, 4 }, -1, 3)]
	[InlineData(new[] { 2, 4 }, 5, 5)]
	[InlineData(new[] { 2, 3 }, -1, -1)]
	[InlineData(new[] { 3, 3 }, -1, -1)]
	[InlineData(new[] { 3 }, -1, -1)]
	public void ResolveInputRate_UnifiesMixedRatesToAverage(int[] rates, double input, double expected) {
		using var sut = this.CreateViewModel();
		sut.TargetFiles.Value = [.. rates.Select(x => CreateFile(x))];

		sut.ResolveInputRate(input).ShouldBe(expected);
	}

	/// <summary>
	/// クラウドのみのファイルを選んでいるときだけ、選び方と状態に合った説明を出すことを検証します。見つからないファイルは数えません。
	/// </summary>
	[Fact]
	public void CloudOnlyMessage_DescribesSelection() {
		using var sut = this.CreateViewModel();

		sut.TargetFiles.Value = [CreateFile(-1)];
		(sut.HasCloudOnlyFiles.Value, sut.CloudOnlyMessage.Value).ShouldBe((false, string.Empty));

		sut.TargetFiles.Value = [CreateCloudOnlyFile(FileHealthStatus.NotRead)];
		(sut.HasCloudOnlyFiles.Value, sut.CloudOnlyMessage.Value).ShouldBe((true, "Details_CloudOnly_Unread"));

		sut.TargetFiles.Value = [CreateCloudOnlyFile(FileHealthStatus.Normal)];
		sut.CloudOnlyMessage.Value.ShouldBe("Details_CloudOnly_Read");

		sut.TargetFiles.Value = [CreateCloudOnlyFile(FileHealthStatus.NotRead, "offline")];
		sut.CloudOnlyMessage.Value.ShouldBe("Details_CloudOnly_DownloadFailedFormat(offline)");

		// 読み込みエラーの内容は、読み込みエラーの表示で出す
		sut.TargetFiles.Value = [CreateCloudOnlyFile(FileHealthStatus.ReadError, "broken")];
		sut.CloudOnlyMessage.Value.ShouldBe("Details_CloudOnly_Read");

		sut.TargetFiles.Value = [CreateCloudOnlyFile(FileHealthStatus.NotRead), CreateCloudOnlyFile(FileHealthStatus.Normal), CreateFile(-1), CreateCloudOnlyFile(FileHealthStatus.Normal, exists: false)];
		sut.CloudOnlyMessage.Value.ShouldBe("Details_CloudOnly_MultipleFormat(2)");

		sut.TargetFiles.Value = [CreateCloudOnlyFile(FileHealthStatus.Normal, exists: false)];
		(sut.HasCloudOnlyFiles.Value, sut.CloudOnlyMessage.Value).ShouldBe((false, string.Empty));
	}

	/// <summary>
	/// ダウンロードは、選んでいるもののうちクラウドのみのファイルだけを読み込むことを検証します。
	/// </summary>
	[Fact]
	public async Task DownloadCommand_ReadsOnlyCloudOnlyFiles() {
		var read = new List<long>();
		var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var fileOperator = new Mock<IMediaItemOperator>();
		fileOperator.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		fileOperator
			.Setup(x => x.ReanalyzeMediaItemAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((long id, CancellationToken _) => {
				read.Add(id);
				done.TrySetResult();
				return null;
			});
		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.CreateMediaItemOperators()).Returns([fileOperator.Object]);
		using var registrar = new FileRegistrar(TestConfigModelFactory.Create(), NullLogger<FileRegistrar>.Instance, typeService.Object);
		using var sut = this.CreateViewModel(fileReanalyzer: new FileReanalyzer(registrar, new AppNotificationDispatcher(), new StubStringProvider()));
		sut.TargetFiles.Value = [CreateFile(-1)];
		sut.DownloadCommand.CanExecute().ShouldBeFalse();
		var cloud = CreateCloudOnlyFile(FileHealthStatus.NotRead);

		sut.TargetFiles.Value = [CreateFile(-1), cloud, CreateCloudOnlyFile(FileHealthStatus.Normal, exists: false)];
		sut.DownloadCommand.CanExecute().ShouldBeTrue();
		sut.DownloadCommand.Execute(Unit.Default);
		await done.Task.WaitAsync(TestTimeouts.Wait);
		using var timeout = new CancellationTokenSource(TestTimeouts.Wait);
		while (!registrar.Worker.IsIdle) {
			await Task.Delay(10, timeout.Token);
		}

		read.ShouldBe([cloud.Id]);
	}

	/// <summary>
	/// 説明文は 1 件だけ選択しているときに保存し、複数選択時はどのファイルにも保存しないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(1, true)]
	[InlineData(2, false)]
	public void CommitDescriptionEdit_SavesOnlyForSingleSelection(int count, bool saved) {
		using var sut = this.CreateViewModel();
		var files = Enumerable.Range(0, count).Select(_ => CreateFile(-1)).ToArray();
		sut.TargetFiles.Value = files;

		sut.Description.Value = "new";
		sut.CommitDescriptionEdit();

		Mock.Get(files[0]).Verify(x => x.UpdateDescriptionAsync("new"), saved ? Times.Once() : Times.Never());
	}

	/// <summary>
	/// 説明文の読み取り専用表示フラグが、単一選択（あり／空／空白のみ）と複数選択で正しく切り替わることを検証します。
	/// </summary>
	[Fact]
	public void DescriptionDisplayFlags_ReflectSingleEmptyAndMultipleSelection() {
		using var sut = this.CreateViewModel();

		sut.TargetFiles.Value = [CreateFile(-1, description: "")];
		(sut.HasDescription.Value, sut.ShowsDescriptionText.Value, sut.ShowsNoDescription.Value)
			.ShouldBe((false, false, true));

		sut.TargetFiles.Value = [CreateFile(-1, description: "   ")];
		(sut.HasDescription.Value, sut.ShowsDescriptionText.Value, sut.ShowsNoDescription.Value)
			.ShouldBe((false, false, true));

		sut.TargetFiles.Value = [CreateFile(-1, description: "説明本文")];
		(sut.HasDescription.Value, sut.ShowsDescriptionText.Value, sut.ShowsNoDescription.Value)
			.ShouldBe((true, true, false));

		sut.TargetFiles.Value = [CreateFile(-1, description: "1"), CreateFile(-1, description: "2")];
		(sut.HasDescription.Value, sut.ShowsDescriptionText.Value, sut.ShowsNoDescription.Value)
			.ShouldBe((false, false, false));
	}

	/// <summary>
	/// 説明文を入力したまま別のファイルを選択した場合、入力した内容を元のファイルに保存してから、選択したファイルの説明文を表示することを検証します。
	/// </summary>
	/// <param name="nextDescription">次に選択するファイルの説明文（元のファイルと同じ場合も含む）</param>
	[Theory]
	[InlineData("BBB")]
	[InlineData("AAA")]
	public void TargetFiles_ChangedWhileEditingDescription_SavesInputToPreviousFile(string nextDescription) {
		using var sut = this.CreateViewModel();
		var first = CreateFile(-1, description: "AAA");
		var second = CreateFile(-1, description: nextDescription);
		sut.TargetFiles.Value = [first];

		sut.Description.Value = "typed";
		sut.TargetFiles.Value = [second];

		Mock.Get(first).Verify(x => x.UpdateDescriptionAsync("typed"), Times.Once);
		sut.Description.Value.ShouldBe(nextDescription);

		// フォーカスが外れたことが、選択が切り替わったあとに通知されても、どちらのファイルも書き換えない
		sut.CommitDescriptionEdit();
		Mock.Get(first).Verify(x => x.UpdateDescriptionAsync(It.IsAny<string>()), Times.Once);
		Mock.Get(second).Verify(x => x.UpdateDescriptionAsync(It.IsAny<string>()), Times.Never);
	}

	/// <summary>
	/// 説明文を入力していなければ、選択を切り替えても何も保存しないことを検証します。
	/// </summary>
	[Fact]
	public void TargetFiles_ChangedWithoutInput_DoesNotSaveDescription() {
		using var sut = this.CreateViewModel();
		var first = CreateFile(-1, description: "1 行目\n2 行目");
		sut.TargetFiles.Value = [first];

		// 入力欄が改行の種類を書き換えただけでは、入力したことにならない
		sut.Description.Value = "1 行目\r2 行目";
		sut.TargetFiles.Value = [CreateFile(-1, description: "BBB")];
		sut.CommitDescriptionEdit();

		Mock.Get(first).Verify(x => x.UpdateDescriptionAsync(It.IsAny<string>()), Times.Never);
	}

	/// <summary>
	/// 説明文の入力中に同じファイルが選び直されたり、ほかの項目が変わったりしても、入力中の内容が残り、あとで保存できることを検証します。
	/// </summary>
	[Fact]
	public void Description_WhileEditing_IsKeptWhenSameFileIsReselectedOrChanged() {
		using var sut = this.CreateViewModel();
		var changed = new Subject<Unit>();
		var file = CreateFile(-1, description: "AAA");
		var reloaded = CreateFile(-1, description: "AAA");
		Mock.Get(reloaded).SetupGet(x => x.Id).Returns(file.Id);
		Mock.Get(reloaded).SetupGet(x => x.Changed).Returns(changed);
		sut.TargetFiles.Value = [file];

		sut.Description.Value = "typed";
		sut.TargetFiles.Value = [reloaded];
		Mock.Get(reloaded).SetupGet(x => x.Description).Returns("other");
		changed.OnNext(Unit.Default);

		sut.Description.Value.ShouldBe("typed");
		Mock.Get(file).Verify(x => x.UpdateDescriptionAsync(It.IsAny<string>()), Times.Never);

		sut.CommitDescriptionEdit();
		Mock.Get(reloaded).Verify(x => x.UpdateDescriptionAsync("typed"), Times.Once);
	}

	/// <summary>
	/// 説明文を入力したままタブが閉じられた場合も、入力した内容を保存することを検証します。
	/// </summary>
	[Fact]
	public void Dispose_WhileEditingDescription_SavesInput() {
		var sut = this.CreateViewModel();
		var file = CreateFile(-1, description: "AAA");
		sut.TargetFiles.Value = [file];
		sut.Description.Value = "typed";

		sut.Dispose();
		sut.Dispose();

		Mock.Get(file).Verify(x => x.UpdateDescriptionAsync("typed"), Times.Once);
	}

	/// <summary>
	/// 前の評価の保存を待つ間に選択を変えて別の評価を付けた場合、それぞれ操作した時点のファイルに保存することを検証します。
	/// </summary>
	[Fact]
	public void UpdateRateCommand_SelectionChangedWhileSaving_AppliesToFilesSelectedAtThatTime() {
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns(gate.Task);
		using var sut = this.CreateViewModel(new MediaItemRateEditor(Mock.Of<IDbContextFactory<MediaDeckDbContext>>(), coordinator.Object));
		var first = CreateFile(0);
		var second = CreateFile(0);
		var third = CreateFile(0);

		sut.TargetFiles.Value = [first];
		sut.UpdateRateCommand.Execute(3);
		sut.TargetFiles.Value = [second];
		sut.UpdateRateCommand.Execute(5);
		sut.TargetFiles.Value = [third];
		gate.SetResult();

		SpinWait.SpinUntil(() => second.Rate == 5, TestTimeouts.Wait).ShouldBeTrue();
		first.Rate.ShouldBe(3);
		third.Rate.ShouldBe(0);
	}

	/// <summary>
	/// 選択中のファイルのお気に入りの状態を示すことを検証します。
	/// </summary>
	[Theory]
	[InlineData(new[] { false }, false, false)]
	[InlineData(new[] { true }, true, false)]
	[InlineData(new[] { true, true }, true, false)]
	[InlineData(new[] { true, false, false }, false, true)]
	public void Favorite_ReflectsSelection(bool[] favorites, bool isFavorite, bool isMixed) {
		using var sut = this.CreateViewModel();

		sut.TargetFiles.Value = [.. favorites.Select(x => CreateFile(-1, isFavorite: x))];

		(sut.IsFavorite.Value, sut.IsFavoriteMixed.Value).ShouldBe((isFavorite, isMixed));
	}

	/// <summary>
	/// 複数選択でボタンを押すと、選択中のファイルすべてがお気に入りになり、表示も変わることを検証します。
	/// </summary>
	[Fact]
	public void ToggleFavoriteCommand_MultipleSelection_UpdatesAllAndButton() {
		using var sut = this.CreateViewModel();
		var files = new[] { CreateFile(-1, isFavorite: true), CreateFile(-1), CreateFile(-1) };
		sut.TargetFiles.Value = files;

		sut.ToggleFavoriteCommand.Execute(Unit.Default);

		SpinWait.SpinUntil(() => sut.IsFavorite.Value, TestTimeouts.Wait).ShouldBeTrue();
		files.ShouldAllBe(x => x.IsFavorite);
		sut.IsFavoriteMixed.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 初期状態では、プレビュー・見出し・カスタムプロパティ・プロパティ・メタデータ・説明の順に並べ、値のあるプロパティだけを表示することを検証します。
	/// </summary>
	[Fact]
	public void Sections_Default_ShowsAllKindsInOrder() {
		using var sut = this.CreateViewModel();
		sut.TargetFiles.Value = [CreateFile(-1)];

		sut.Sections.Value.Select(x => x.Kind).ShouldBe([
			DetailPaneSectionKind.Preview,
			DetailPaneSectionKind.Heading,
			DetailPaneSectionKind.CustomProperties,
			DetailPaneSectionKind.Properties,
			DetailPaneSectionKind.Metadata,
			DetailPaneSectionKind.Description,
		]);
		sut.Sections.Value[3].Properties.Value.Select(x => x.Id).ShouldBe([
			DisplayItemIds.CreationTime,
			DisplayItemIds.ModifiedTime,
			DisplayItemIds.LastAccessTime,
			DisplayItemIds.RegisteredTime,
			DisplayItemIds.FileSize,
			DisplayItemIds.UsageCount,
		]);
	}

	/// <summary>
	/// 初期状態のまま複数選択したときは、要約を見やすい順（サイズと使用回数の合計が先、日時があと）のまま並べ、
	/// 自分で並べたときは、その順に並べることを検証します。
	/// </summary>
	[Fact]
	public void Sections_MultipleSelection_KeepsSummaryOrderUntilCustomized() {
		var config = new DisplayItemsConfigModel();
		using var sut = this.CreateViewModel(displayItemsConfig: config);
		sut.TargetFiles.Value = [CreateFile(-1), CreateFile(-1)];

		sut.Sections.Value[3].Properties.Value.Select(x => x.Id).Take(3).ShouldBe([
			DisplayItemIds.FileSize,
			DisplayItemIds.UsageCount,
			DisplayItemIds.CreationTime,
		]);

		config.DetailPaneItems.Value = [new(DisplayItemIds.CreationTime), new(DisplayItemIds.UsageCount), new(DisplayItemIds.FileSize)];

		sut.Sections.Value.ShouldHaveSingleItem().Properties.Value.Select(x => x.Id).ShouldBe([
			DisplayItemIds.CreationTime,
			DisplayItemIds.UsageCount,
			DisplayItemIds.FileSize,
		]);
	}

	/// <summary>
	/// 設定を変えるとすぐに並び直し、選択を変えると、並びはそのままで値だけが入れ替わることを検証します。
	/// </summary>
	[Fact]
	public void Sections_FollowConfigAndSelection() {
		var config = new DisplayItemsConfigModel();
		using var sut = this.CreateViewModel(displayItemsConfig: config);
		sut.TargetFiles.Value = [CreateFile(-1)];
		var previous = sut.Sections.Value;

		config.DetailPaneItems.Value = [new(DisplayItemIds.Description), new(DisplayItemIds.FileSize), new(DisplayItemIds.FileName), new(DisplayItemIds.UsageCount)];

		var sections = sut.Sections.Value;
		sections.Select(x => x.Kind).ShouldBe([
			DetailPaneSectionKind.Description,
			DetailPaneSectionKind.Properties,
			DetailPaneSectionKind.Heading,
			DetailPaneSectionKind.Properties,
		]);
		previous.ShouldAllBe(x => x.DisposeState != DisposeState.NotDisposed);

		sut.TargetFiles.Value = [];
		sut.Sections.Value.ShouldBeSameAs(sections);
		sections[1].Properties.Value.ShouldBeEmpty();
		sut.TargetFiles.Value = [CreateFile(-1)];
		sections[1].Properties.Value.ShouldHaveSingleItem().Id.ShouldBe(DisplayItemIds.FileSize);
	}

	/// <summary>
	/// いちばん上の見出しは、先頭が見出しの項目のときだけ表示し、複数選択時は件数を示すため必ず表示することを検証します。
	/// </summary>
	[Fact]
	public void ShowsLeadingHeading_DependsOnFirstItemAndSelection() {
		var config = new DisplayItemsConfigModel();
		using var sut = this.CreateViewModel(displayItemsConfig: config);
		sut.TargetFiles.Value = [CreateFile(-1)];
		sut.ShowsLeadingHeading.Value.ShouldBeTrue();

		config.DetailPaneItems.Value = [new(DisplayItemIds.FileSize), new(DisplayItemIds.FileName)];
		sut.ShowsLeadingHeading.Value.ShouldBeFalse();

		sut.TargetFiles.Value = [CreateFile(-1), CreateFile(-1)];
		sut.ShowsLeadingHeading.Value.ShouldBeTrue();

		sut.TargetFiles.Value = [CreateFile(-1)];
		config.DetailPaneItems.Value = [new(DisplayItemIds.Preview), new(DisplayItemIds.FileName)];
		sut.ShowsLeadingHeading.Value.ShouldBeTrue();

		config.DetailPaneItems.Value = [new(DisplayItemIds.Preview), new(DisplayItemIds.FileSize)];
		sut.ShowsLeadingHeading.Value.ShouldBeFalse();
	}

	/// <summary>
	/// プレビューの表示・有効・先頭配置が、設定・選択件数・抑止状態・右ペインの開閉に追従することを検証します。
	/// </summary>
	[Fact]
	public void PreviewVisibilityAndActive_FollowConfigSelectionSuppressionAndPaneState() {
		var config = new DisplayItemsConfigModel();
		using var sut = this.CreateViewModel(displayItemsConfig: config);
		var first = CreateItemViewModel(CreateFile(-1));
		var second = CreateItemViewModel(CreateFile(-1));

		// 未選択では表示しない
		sut.IsPreviewVisible.Value.ShouldBeFalse();
		sut.IsPreviewActive.Value.ShouldBeFalse();
		sut.ShowsLeadingPreview.Value.ShouldBeFalse();

		// 単一選択・既定設定（先頭がプレビュー）
		sut.PreviewItems.Value = [first];
		sut.IsPreviewVisible.Value.ShouldBeTrue();
		sut.IsPreviewActive.Value.ShouldBeTrue();
		sut.ShowsLeadingPreview.Value.ShouldBeTrue();

		// 複数選択でも表示する
		sut.PreviewItems.Value = [first, second];
		sut.IsPreviewVisible.Value.ShouldBeTrue();
		sut.IsPreviewActive.Value.ShouldBeTrue();

		// 右ペインを閉じたら表示フラグはそのまま、アクティブだけ false（再生停止のため）
		sut.IsPaneVisible.Value = false;
		sut.IsPreviewVisible.Value.ShouldBeTrue();
		sut.IsPreviewActive.Value.ShouldBeFalse();
		sut.IsPaneVisible.Value = true;
		sut.IsPreviewActive.Value.ShouldBeTrue();

		// 詳細ビューア・画像比較中は非表示・非アクティブ
		sut.IsPreviewSuppressed.Value = true;
		sut.IsPreviewVisible.Value.ShouldBeFalse();
		sut.IsPreviewActive.Value.ShouldBeFalse();
		sut.ShowsLeadingPreview.Value.ShouldBeFalse();
		sut.IsPreviewSuppressed.Value = false;

		// 途中に並べ替えた場合は先頭ではない
		config.DetailPaneItems.Value = [new(DisplayItemIds.FileName), new(DisplayItemIds.Preview)];
		sut.IsPreviewVisible.Value.ShouldBeTrue();
		sut.IsPreviewActive.Value.ShouldBeTrue();
		sut.ShowsLeadingPreview.Value.ShouldBeFalse();

		// 設定から外した場合は非表示・非アクティブ
		config.DetailPaneItems.Value = [new(DisplayItemIds.FileName)];
		sut.IsPreviewVisible.Value.ShouldBeFalse();
		sut.IsPreviewActive.Value.ShouldBeFalse();
	}

	/// <summary>
	/// フォルダ・評価・説明・組み込みプロパティ・内訳行・メタデータから、既存の検索条件を置き換えるか、追加先に足して検索できることを検証します。
	/// </summary>
	[Fact]
	public async Task DetailSearchCommandsAndMethods_ReplaceOrAddSearchConditions() {
		var dir = Path.Combine("photos", "2026");
		var filePath = Path.Combine(dir, "a.jpg");
		var conditions = new ObservableList<ISearchCondition>();
		var updateRequest = new Subject<Action<ObservableList<ISearchCondition>>>();
		using var sub = updateRequest.Subscribe(action => action(conditions));
		var dispatcher = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcher.SetupGet(x => x.UpdateRequest).Returns(updateRequest);
		var searchConfig = new SearchConfigModel();

		using var sut = this.CreateViewModel(dispatcher: dispatcher.Object, searchConfig: searchConfig);

		var file = CreateFile(4, description: "Saved");
		Mock.Get(file).SetupGet(x => x.FilePath).Returns(filePath);
		Mock.Get(file).SetupGet(x => x.DirectoryPath).Returns(dir);
		Mock.Get(file).SetupGet(x => x.TakenTime).Returns(new DateTime(2026, 5, 1, 10, 20, 30));
		Mock.Get(file).SetupGet(x => x.LensModel).Returns("RF 50mm");
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(file.Id, filePath, configure: x => x.Metadata = new MediaMetadata {
				Entries = [
					new() { Key = "Exif IFD0/Make", Value = "Canon" },
					new() { Key = "Exif SubIFD/ISO Speed Ratings", Value = "Auto" },
				],
			}));

		sut.TargetFiles.Value = [file];
		SpinWait.SpinUntil(() => sut.MetadataItems.Value.Count == 2, TestTimeouts.Wait).ShouldBeTrue();

		// フォルダで検索
		SeedDummy();
		sut.CanSearchByFolder.Value.ShouldBeTrue();
		sut.SearchByFolderCommand.Execute(null);
		var folder = conditions.ShouldHaveSingleItem().ShouldBeOfType<FolderSearchCondition>();
		(folder.FolderPath, folder.IncludeSubDirectories).ShouldBe((dir, false));

		// 評価で検索
		SeedDummy();
		sut.CanSearchByRate.Value.ShouldBeTrue();
		sut.SearchByRateCommand.Execute(null);
		var rate = conditions.ShouldHaveSingleItem().ShouldBeOfType<PropertySearchCondition>();
		(rate.PropertyName, rate.Value).ShouldBe(("Rate", "4"));

		// 未保存の説明文は確定してから検索
		SeedDummy();
		sut.Description.Value = "Edited";
		sut.SearchByDescriptionCommand.Execute(null);
		Mock.Get(file).Verify(x => x.UpdateDescriptionAsync("Edited"), Times.Once);
		var description = conditions.ShouldHaveSingleItem().ShouldBeOfType<PropertySearchCondition>();
		(description.PropertyName, description.Value).ShouldBe(("Description", "Edited"));

		// 組み込みプロパティ（設定の粒度変更をすぐ反映）
		searchConfig.DetailDateSearchPrecision.Value = DetailDateSearchPrecision.Second;
		var takenProperty = sut.Sections.Value
			.SelectMany(x => x.Properties.Value)
			.Single(x => x.Id == DisplayItemIds.TakenTime);
		SeedDummy();
		sut.SearchByProperty(takenProperty);
		conditions.Count.ShouldBe(2);
		conditions.OfType<PropertySearchCondition>().Select(x => (x.Operator, x.Value)).ShouldBe([
			(SearchTypeComparison.GreaterThanOrEqual, "2026-05-01 10:20:30"),
			(SearchTypeComparison.LessThan, "2026-05-01 10:20:31"),
		]);

		// メタデータ（検索可の項目のみ反応）
		var makeItem = sut.MetadataItems.Value.Single(x => x.Key == "Exif IFD0/Make");
		var autoIsoItem = sut.MetadataItems.Value.Single(x => x.Key == "Exif SubIFD/ISO Speed Ratings");
		makeItem.CanSearch.ShouldBeTrue();
		autoIsoItem.CanSearch.ShouldBeFalse();

		SeedDummy();
		sut.SearchByMetadata(makeItem);
		var metadata = conditions.ShouldHaveSingleItem().ShouldBeOfType<MetadataSearchCondition>();
		(metadata.Key, metadata.Operator, metadata.Value).ShouldBe(("Exif IFD0/Make", SearchTypeComparison.Equal, "Canon"));

		SeedDummy();
		sut.SearchByMetadata(autoIsoItem);
		conditions.ShouldHaveSingleItem().ShouldBeOfType<WordSearchCondition>();

		// 追加先を指定すると、今の条件を残して足す（フォルダは、行の中のフォルダと入れ替わる）
		SeedDummy();
		sut.SearchByRateCommand.Execute(SearchConditionRowTarget.FirstRow);
		sut.SearchByDescriptionCommand.Execute(SearchConditionRowTarget.FirstRow);
		sut.SearchByProperty(takenProperty, SearchConditionRowTarget.FirstRow);
		sut.SearchByMetadata(makeItem, SearchConditionRowTarget.FirstRow);
		conditions.Add(new FolderSearchCondition { FolderPath = "other" });
		sut.SearchByFolderCommand.Execute(SearchConditionRowTarget.FirstRow);
		conditions[0].ShouldBeOfType<WordSearchCondition>();
		conditions.OfType<PropertySearchCondition>().Select(x => x.PropertyName).ShouldBe(["Rate", "Description", "TakenTime", "TakenTime"]);
		conditions.OfType<MetadataSearchCondition>().ShouldHaveSingleItem();
		conditions.OfType<FolderSearchCondition>().ShouldHaveSingleItem().FolderPath.ShouldBe(dir);

		// 複数選択時の内訳行検索と評価混在ガード
		var other = CreateFile(2);
		Mock.Get(other).SetupGet(x => x.LensModel).Returns("RF 35mm");
		sut.TargetFiles.Value = [file, other];
		sut.CanSearchByFolder.Value.ShouldBeFalse();
		sut.CanSearchByRate.Value.ShouldBeFalse();

		var lensBreakdown = sut.Sections.Value
			.SelectMany(x => x.Properties.Value)
			.Single(x => x.Id == DisplayItemIds.Lens)
			.Breakdown;
		SeedDummy();
		sut.SearchByBreakdownItem(lensBreakdown[0]);
		var lens = conditions.ShouldHaveSingleItem().ShouldBeOfType<PropertySearchCondition>();
		(lens.PropertyName, lens.Value).ShouldBe(("LensModel", "RF 50mm"));
		sut.SearchByBreakdownItem(lensBreakdown[1], SearchConditionRowTarget.ForNewRow());
		SearchConditionRows.Split(conditions).Select(x => x.Cast<PropertySearchCondition>().Single().Value).ShouldBe(["RF 50mm", "RF 35mm"]);

		void SeedDummy() {
			conditions.Clear();
			conditions.Add(new WordSearchCondition { Word = "dummy" });
		}
	}

	/// <summary>
	/// 長いメタデータを一覧では省略し、コピーと全文のダイアログには全文を渡すことを検証します。
	/// </summary>
	[Fact]
	public async Task LongMetadata_IsPreviewedButCopiedInFull() {
		var clipboard = new Mock<IClipboardService>();
		using var sut = this.CreateViewModel(clipboard: clipboard.Object);
		var file = CreateFile(-1);
		var longValue = string.Concat(Enumerable.Repeat("0123456789", 30));
		const string manyLines = "1\n2\n3\n4\n5\n6";
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(file.Id, "a.png", configure: x => x.Metadata = new MediaMetadata {
				Entries = [
					new() { Key = "short", Value = new string('a', 100) },
					new() { Key = "long", Value = longValue },
					new() { Key = "lines", Value = manyLines },
					new() { Key = "empty", Value = string.Empty },
				],
			}));

		sut.TargetFiles.Value = [file];
		SpinWait.SpinUntil(() => sut.MetadataItems.Value.Count == 4, TestTimeouts.Wait).ShouldBeTrue();

		var items = sut.MetadataItems.Value;
		items.Select(x => (x.PreviewText, x.IsTruncated, x.CanCopy)).ShouldBe([
			(new string('a', 100), false, true),
			(longValue[..99] + "…", true, true),
			("1\n2\n3\n4\n5…", true, true),
			(string.Empty, false, false),
		]);

		foreach (var item in items) {
			sut.CopyMetadata(item);
		}
		clipboard.Invocations.Select(x => x.Arguments[0]).ShouldBe([new string('a', 100), longValue, manyLines]);

		using var dialog = sut.CreateMetadataValueDialogViewModel(items[1]);
		(dialog.Key, dialog.DisplayText.Value).ShouldBe(("long", longValue));
	}

	/// <summary>
	/// 組み込みプロパティは表示しているとおりの値を、内訳の行は値だけをコピーすることを検証します。
	/// </summary>
	[Fact]
	public void CopyProperty_CopiesDisplayedValue() {
		var clipboard = new Mock<IClipboardService>();
		using var sut = this.CreateViewModel(clipboard: clipboard.Object);
		var first = CreateFile(-1);
		Mock.Get(first).SetupGet(x => x.LensModel).Returns("RF 50mm");
		var second = CreateFile(-1);
		Mock.Get(second).SetupGet(x => x.LensModel).Returns("RF 35mm");

		sut.TargetFiles.Value = [first];
		sut.CopyProperty(FindLens());
		clipboard.Verify(x => x.SetText("RF 50mm"), Times.Once);

		// 値が分かれている項目には、コピーする 1 つの値がない
		sut.TargetFiles.Value = [first, second];
		sut.CopyProperty(FindLens());
		clipboard.Verify(x => x.SetText(It.IsAny<string>()), Times.Once);

		sut.CopyBreakdownItem(FindLens().Breakdown[1]);
		clipboard.Verify(x => x.SetText("RF 35mm"), Times.Once);

		FileProperty FindLens() {
			return sut.Sections.Value.SelectMany(x => x.Properties.Value).Single(x => x.Id == DisplayItemIds.Lens);
		}
	}

	private PropertiesDetailViewModel CreateViewModel(
		MediaItemRateEditor? rateEditor = null,
		DisplayItemsConfigModel? displayItemsConfig = null,
		ISearchConditionNotificationDispatcher? dispatcher = null,
		SearchConfigModel? searchConfig = null,
		FileReanalyzer? fileReanalyzer = null,
		IClipboardService? clipboard = null) {
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => key);
		stringProvider.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns((string key, object?[] args) => $"{key}({string.Join('|', args)})");
		stringProvider.Setup(x => x.GetPluralString(It.IsAny<string>(), It.IsAny<long>(), It.IsAny<object?[]>()))
			.Returns((string key, long _, object?[] args) => $"{key}({string.Join('|', args)})");
		var model = new PropertiesDetailModel(
			new MediaItemMetadataReader(this._dbFactory),
			rateEditor!,
			new FilePropertyListBuilder(stringProvider.Object),
			NullLogger<PropertiesDetailModel>.Instance);
		var favoriteToggle = new FavoriteToggleViewModel(
			new MediaItemFavoriteEditor(this._dbFactory, new DatabaseWriteCoordinator()),
			Mock.Of<IAppNotificationService>(),
			stringProvider.Object,
			NullLogger<FavoriteToggleViewModel>.Instance);
		var viewModel = new PropertiesDetailViewModel(
			model,
			clipboard ?? Mock.Of<IClipboardService>(),
			fileReanalyzer!,
			dispatcher ?? Mock.Of<ISearchConditionNotificationDispatcher>(),
			searchConfig ?? new SearchConfigModel(),
			stringProvider.Object,
			favoriteToggle,
			displayItemsConfig ?? new DisplayItemsConfigModel(),
			this.CreateCustomProperties(stringProvider.Object));
		// アプリではタブの DI スコープが破棄する。破棄しないと、保存待ちの処理が残ってテストが終わらない
		viewModel.OnDisposed.Subscribe(_ => favoriteToggle.Dispose());
		return viewModel;
	}

	private CustomPropertiesDetailViewModel CreateCustomProperties(IStringProvider stringProvider) {
		var manager = TestCustomProperties.CreateManager(this._dbFactory);
		var editor = TestCustomProperties.CreateEditor(this._dbFactory);
		return new CustomPropertiesDetailViewModel(
			new CustomPropertiesDetailModel(manager, editor, NullLogger<CustomPropertiesDetailModel>.Instance),
			manager,
			editor,
			Mock.Of<ISearchConditionNotificationDispatcher>(),
			Mock.Of<IClipboardService>(),
			stringProvider);
	}

	private static IMediaItemModel CreateFile(int rate, MediaType mediaType = MediaType.Image, string description = "", bool isFavorite = false) {
		var file = new Mock<IMediaItemModel>();
		file.SetupGet(x => x.Id).Returns(Interlocked.Increment(ref _lastFileId));
		file.SetupProperty(x => x.Rate, rate);
		file.SetupProperty(x => x.IsFavorite, isFavorite);
		file.SetupGet(x => x.MediaType).Returns(mediaType);
		file.SetupGet(x => x.FilePath).Returns("C:\\test\\file.jpg");
		file.SetupGet(x => x.Description).Returns(description);
		file.Setup(x => x.UpdateDescriptionAsync(It.IsAny<string>())).Returns(Task.CompletedTask);
		file.SetupGet(x => x.Changed).Returns(new Subject<Unit>());
		return file.Object;
	}

	/// <summary>
	/// クラウドのみのファイルを作ります。
	/// </summary>
	/// <param name="healthStatus">読み取り状態。</param>
	/// <param name="errorMessage">エラーの内容。</param>
	/// <param name="exists">ファイルが見つかっているかどうか。</param>
	/// <returns>作ったファイル。</returns>
	private static IMediaItemModel CreateCloudOnlyFile(FileHealthStatus healthStatus, string? errorMessage = null, bool exists = true) {
		var file = CreateFile(-1);
		var mock = Mock.Get(file);
		mock.SetupGet(x => x.Exists).Returns(exists);
		mock.SetupGet(x => x.IsCloudOnly).Returns(true);
		mock.SetupGet(x => x.HealthStatus).Returns(healthStatus);
		mock.SetupGet(x => x.ErrorMessage).Returns(errorMessage);
		return file;
	}

	private static IMediaItemViewModel CreateItemViewModel(IMediaItemModel model) {
		var vm = new Mock<IMediaItemViewModel>();
		vm.SetupGet(x => x.FileModel).Returns(model);
		return vm.Object;
	}
}