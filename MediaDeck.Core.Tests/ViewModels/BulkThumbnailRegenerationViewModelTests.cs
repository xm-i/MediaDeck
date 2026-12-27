using System.Windows.Input;

using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.Core.Tests.Services.ThumbnailRegeneration;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.ViewModels.Thumbnails;

using Moq;

using R3;

using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="BulkThumbnailRegenerationViewModel"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class BulkThumbnailRegenerationViewModelTests : IDisposable {
	/// <summary>
	/// 進捗率の表示（"100%" など）はカルチャで変わるため、英語の書式に固定する。
	/// サービスのワーカーにも引き継がれるよう、<see cref="_host"/> より先に作る。
	/// </summary>
	private readonly TestCultureScope _culture = new("en-US");
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;
	private readonly ThumbnailRegenerationTestHost _host = new();

	/// <summary>
	/// <see cref="BulkThumbnailRegenerationViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public BulkThumbnailRegenerationViewModelTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		this._syncContext = new InlineSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(this._syncContext);
	}

	/// <summary>
	/// テスト終了時にリソースを解放し、同期コンテキストを元の状態へ復元します。
	/// </summary>
	public void Dispose() {
		this._host.Dispose();
		this._culture.Dispose();
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
	}

	/// <summary>
	/// 複数メディアタイプを渡して <see cref="BulkThumbnailRegenerationViewModel.Initialize"/> した際、
	/// 全アイテムが登録され、メディアタイプ昇順で重複なく設定 ViewModel とサマリーが生成されることを検証します。
	/// </summary>
	[Fact]
	public void Initialize_MultipleMediaTypes_CreatesDistinctConfigsOrderedByMediaType() {
		var typeService = new Mock<IMediaItemTypeService>();
		var createdConfigs = new Dictionary<MediaType, TestBulkThumbnailConfigViewModel>();
		typeService.Setup(x => x.CreateBulkThumbnailConfigViewModel(It.IsAny<MediaType>()))
			.Returns<MediaType>(mt => {
				var cfg = new TestBulkThumbnailConfigViewModel(mt);
				createdConfigs[mt] = cfg;
				return cfg;
			});

		using var vm = this.CreateViewModel(typeService);
		var items = new IMediaItemViewModel[] {
			this.CreateMediaItem("a.pdf", MediaType.Pdf),
			this.CreateMediaItem("b.jpg", MediaType.Image),
			this.CreateMediaItem("c.mp4", MediaType.Video),
			this.CreateMediaItem("d.png", MediaType.Image)
		};

		vm.Initialize(items);

		vm.TotalCount.Value.ShouldBe(4);
		vm.CompletedCount.Value.ShouldBe(0);
		// メディア種別は enum 名ではなくローカライズ済みの表示名で表示する
		vm.TargetMediaTypesSummary.Value.ShouldBe("Group_MediaType_Image (2), Group_MediaType_Video (1), Group_MediaType_Pdf (1)");

		var itemList = (IList<BulkThumbnailItemViewModel>)vm.Items;
		itemList.Count.ShouldBe(4);
		itemList.Select(x => x.FilePath).ShouldBe(["a.pdf", "b.jpg", "c.mp4", "d.png"]);
		itemList.Select(x => x.MediaType).ShouldBe([MediaType.Pdf, MediaType.Image, MediaType.Video, MediaType.Image]);

		var configs = (IList<IBulkThumbnailConfigViewModel>)vm.ConfigViewModels;
		configs.Count.ShouldBe(3);
		configs.Select(x => x.MediaType).ShouldBe([MediaType.Image, MediaType.Video, MediaType.Pdf]);

		typeService.Verify(x => x.CreateBulkThumbnailConfigViewModel(MediaType.Image), Times.Once);
		typeService.Verify(x => x.CreateBulkThumbnailConfigViewModel(MediaType.Video), Times.Once);
		typeService.Verify(x => x.CreateBulkThumbnailConfigViewModel(MediaType.Pdf), Times.Once);
	}

	/// <summary>
	/// 複数メディアタイプのアイテムに対して <see cref="BulkThumbnailRegenerationViewModel.ExecuteCommand"/> を実行すると、
	/// 各アイテムに対応する設定 ViewModel の設定値で作り直され、全件完了することを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_MultipleMediaTypes_UsesMatchingSettingsForEachItem() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		using var vm = this.CreateViewModel(typeService);
		vm.Initialize([
			this.CreateMediaItem("1.jpg", MediaType.Image),
			this.CreateMediaItem("2.mp4", MediaType.Video),
			this.CreateMediaItem("3.pdf", MediaType.Pdf),
			this.CreateMediaItem("4.png", MediaType.Image)
		]);
		vm.UseCurrentMethod.Value = false;
		await ExecuteAndWaitAsync(vm);

		vm.IsRunning.Value.ShouldBeFalse();
		vm.IsNotRunning.Value.ShouldBeTrue();
		vm.CompletedCount.Value.ShouldBe(4);
		vm.TotalCount.Value.ShouldBe(4);

		var itemList = (IList<BulkThumbnailItemViewModel>)vm.Items;
		itemList.ShouldAllBe(x => x.Status.Value == BulkRegenerationStatus.Completed);

		this._host.Calls.ShouldBe([
			new("1.jpg", new TestSettings(MediaType.Image)),
			new("2.mp4", new TestSettings(MediaType.Video)),
			new("3.pdf", new TestSettings(MediaType.Pdf)),
			new("4.png", new TestSettings(MediaType.Image))
		]);
	}

	/// <summary>
	/// <see cref="MediaType.FolderGroup"/> が先頭に含まれていても、他のメディアタイプのアイテムより後に処理されることを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_WithFolderGroup_ProcessesFolderGroupLast() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		using var vm = this.CreateViewModel(typeService);
		var folder = this.CreateMediaItem("folder1", MediaType.FolderGroup);
		var img = this.CreateMediaItem("a.jpg", MediaType.Image);
		var vid = this.CreateMediaItem("b.mp4", MediaType.Video);

		vm.Initialize([folder, img, vid]);
		await ExecuteAndWaitAsync(vm);

		this._host.Calls.Select(x => x.FilePath).ShouldBe(["a.jpg", "b.mp4", "folder1"]);
	}

	/// <summary>
	/// <see cref="MediaType.Unknown"/> が混在する場合、設定 ViewModel は表示用に生成されるが、
	/// 実行時は作り直さず <see cref="BulkRegenerationStatus.Skipped"/> となることを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_WithUnknownMediaType_SkipsUnknownItems() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		using var vm = this.CreateViewModel(typeService);
		var img = this.CreateMediaItem("a.jpg", MediaType.Image);
		var unknown = this.CreateMediaItem("u.bin", MediaType.Unknown);

		vm.Initialize([img, unknown]);

		var configList = (IList<IBulkThumbnailConfigViewModel>)vm.ConfigViewModels;
		configList.Select(x => x.MediaType).ShouldBe([MediaType.Image, MediaType.Unknown]);

		await ExecuteAndWaitAsync(vm);

		vm.CompletedCount.Value.ShouldBe(2);
		var itemList = (IList<BulkThumbnailItemViewModel>)vm.Items;
		itemList[0].Status.Value.ShouldBe(BulkRegenerationStatus.Completed);
		itemList[1].Status.Value.ShouldBe(BulkRegenerationStatus.Skipped);
		itemList[1].StatusText.Value.ShouldBe("BulkThumbnail_Status_Skipped");
		this._host.Calls.Select(x => x.FilePath).ShouldBe(["a.jpg"]);
	}

	/// <summary>
	/// 一部のアイテムで例外が発生した場合でも、そのアイテムが <see cref="BulkRegenerationStatus.Failed"/> になり、
	/// 後続アイテムの処理が継続されることを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_WhenItemThrows_MarksFailedAndContinues() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		this._host.OnRegenerate = (model, _) => model.FilePath == "bad.jpg"
			? throw new InvalidOperationException("thumbnail failed")
			: Task.FromResult(true);

		using var vm = this.CreateViewModel(typeService);
		vm.Initialize([
			this.CreateMediaItem("bad.jpg", MediaType.Image),
			this.CreateMediaItem("ok.mp4", MediaType.Video)
		]);

		await ExecuteAndWaitAsync(vm);

		vm.CompletedCount.Value.ShouldBe(2);
		var itemList = (IList<BulkThumbnailItemViewModel>)vm.Items;
		itemList[0].Status.Value.ShouldBe(BulkRegenerationStatus.Failed);
		itemList[0].ErrorMessage.Value.ShouldBe("thumbnail failed");
		itemList[1].Status.Value.ShouldBe(BulkRegenerationStatus.Completed);
		// null にすると、x:Bind の関数が呼ばれず、画面のエラー行が隠れない
		itemList[1].ErrorMessage.Value.ShouldBe(string.Empty);
	}

	/// <summary>
	/// 実行中のキャンセルによって中断されたアイテムが <see cref="BulkRegenerationStatus.Pending"/> に戻り、
	/// 後続アイテムが実行されないことを検証します。
	/// </summary>
	[Fact]
	public async Task CancelCommand_WhileRunning_CancelsAndLeavesRemainingItemsPending() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		var (started, _) = this.BlockItem("first.jpg");

		using var vm = this.CreateViewModel(typeService);
		vm.Initialize([
			this.CreateMediaItem("first.jpg", MediaType.Image),
			this.CreateMediaItem("second.mp4", MediaType.Video)
		]);

		var finishedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var sub = vm.IsRunning.Skip(1).Where(r => !r).Subscribe(_ => finishedTcs.TrySetResult());

		((ICommand)vm.ExecuteCommand).Execute(null);
		await started.WaitAsync(TestTimeouts.Wait);

		vm.IsRunning.Value.ShouldBeTrue();
		vm.IsNotRunning.Value.ShouldBeFalse();

		((ICommand)vm.CancelCommand).Execute(null);
		await finishedTcs.Task.WaitAsync(TestTimeouts.Wait);

		vm.IsRunning.Value.ShouldBeFalse();
		vm.IsNotRunning.Value.ShouldBeTrue();
		vm.CompletedCount.Value.ShouldBe(0);
		this._host.Calls.Select(x => x.FilePath).ShouldBe(["first.jpg"]);

		var itemList = (IList<BulkThumbnailItemViewModel>)vm.Items;
		itemList[0].Status.Value.ShouldBe(BulkRegenerationStatus.Pending);
		itemList[1].Status.Value.ShouldBe(BulkRegenerationStatus.Pending);
	}

	/// <summary>
	/// 実行中に別の対象で <see cref="BulkThumbnailRegenerationViewModel.Initialize"/> した場合、
	/// 前の対象の処理はバックグラウンドで続き、新しい状態（件数・実行状態）を書き換えないことを検証します。
	/// </summary>
	[Fact]
	public async Task Initialize_WhileRunning_ContinuesOldRunWithoutCorruptingNewState() {
		var createdConfigs = new List<TestBulkThumbnailConfigViewModel>();
		var typeService = CreateTypeServiceMock(mt => {
			var cfg = new TestBulkThumbnailConfigViewModel(mt);
			createdConfigs.Add(cfg);
			return cfg;
		});
		var (started, release) = this.BlockItem("old.jpg");
		var notification = this._host.NextNotificationAsync();

		using var vm = this.CreateViewModel(typeService);
		vm.Initialize([this.CreateMediaItem("old.jpg", MediaType.Image), this.CreateMediaItem("old2.jpg", MediaType.Image)]);
		((ICommand)vm.ExecuteCommand).Execute(null);
		await started.WaitAsync(TestTimeouts.Wait);

		vm.Initialize([this.CreateMediaItem("new.mp4", MediaType.Video)]);

		vm.IsRunning.Value.ShouldBeFalse();
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Ready);
		// 実行に使う設定値は取り出し済みのため、前の設定はすぐに破棄する
		createdConfigs[0].IsDisposed.ShouldBeTrue();

		release.SetResult();
		(await notification).Message.ShouldBe("BulkThumbnailRegeneration_Notify_ResultFormat(2,0,0)");

		this._host.Calls.Select(x => x.FilePath).ShouldBe(["old.jpg", "old2.jpg"]);
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Ready);
		vm.IsRunning.Value.ShouldBeFalse();
		vm.CurrentProcessingItem.Value.ShouldBeNull();
		vm.TotalCount.Value.ShouldBe(1);
		vm.CompletedCount.Value.ShouldBe(0);
		vm.SucceededCount.Value.ShouldBe(0);
		createdConfigs[1].IsDisposed.ShouldBeFalse();
		var itemList = (IList<BulkThumbnailItemViewModel>)vm.Items;
		itemList.Single().Status.Value.ShouldBe(BulkRegenerationStatus.Pending);
	}

	/// <summary>
	/// 実行中にウィンドウを閉じて ViewModel が破棄されても、残りの作り直しが最後まで続くことを検証します。
	/// </summary>
	[Fact]
	public async Task Dispose_WhileRunning_ContinuesRegeneration() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		var (started, release) = this.BlockItem("first.jpg");
		var notification = this._host.NextNotificationAsync();
		var vm = this.CreateViewModel(typeService);
		vm.Initialize([this.CreateMediaItem("first.jpg", MediaType.Image), this.CreateMediaItem("second.mp4", MediaType.Video)]);
		((ICommand)vm.ExecuteCommand).Execute(null);
		await started.WaitAsync(TestTimeouts.Wait);

		vm.Dispose();
		release.SetResult();

		(await notification).Message.ShouldBe("BulkThumbnailRegeneration_Notify_ResultFormat(2,0,0)");
		this._host.Calls.Select(x => x.FilePath).ShouldBe(["first.jpg", "second.mp4"]);
	}

	/// <summary>
	/// 別の一括再生成の実行中に実行すると、前の処理を中断せずに待機中と表示し、前の処理が終わってから処理することを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_WhileAnotherRunIsActive_WaitsAndRunsAfterIt() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		var (started, release) = this.BlockItem("first.jpg");
		using var first = this.CreateViewModel(typeService);
		first.Initialize([this.CreateMediaItem("first.jpg", MediaType.Image)]);
		using var second = this.CreateViewModel(typeService);
		second.Initialize([this.CreateMediaItem("second.jpg", MediaType.Image)]);

		var firstFinished = ExecuteAndWaitAsync(first);
		await started.WaitAsync(TestTimeouts.Wait);
		first.RunState.Value.ShouldBe(BulkRegenerationRunState.Running);
		var secondFinished = ExecuteAndWaitAsync(second);

		second.RunState.Value.ShouldBe(BulkRegenerationRunState.Waiting);
		second.RunStatusText.Value.ShouldBe("BulkThumbnailRegeneration_RunStatus_Waiting");
		second.IsRunning.Value.ShouldBeTrue();
		((ICommand)second.CancelCommand).CanExecute(null).ShouldBeTrue();
		first.RunState.Value.ShouldBe(BulkRegenerationRunState.Running);

		release.SetResult();
		await Task.WhenAll(firstFinished, secondFinished);

		first.RunState.Value.ShouldBe(BulkRegenerationRunState.Completed);
		second.RunState.Value.ShouldBe(BulkRegenerationRunState.Completed);
		this._host.Calls.Select(x => x.FilePath).ShouldBe(["first.jpg", "second.jpg"]);
	}

	/// <summary>
	/// 順番待ちの間にキャンセルするとすぐにキャンセル表示になり、先に実行した処理は続くことを検証します。
	/// </summary>
	[Fact]
	public async Task CancelCommand_WhileWaiting_CancelsOnlyOwnRun() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		var (started, release) = this.BlockItem("first.jpg");
		using var first = this.CreateViewModel(typeService);
		first.Initialize([this.CreateMediaItem("first.jpg", MediaType.Image)]);
		using var second = this.CreateViewModel(typeService);
		second.Initialize([this.CreateMediaItem("second.jpg", MediaType.Image)]);
		var firstFinished = ExecuteAndWaitAsync(first);
		await started.WaitAsync(TestTimeouts.Wait);
		var secondFinished = ExecuteAndWaitAsync(second);

		((ICommand)second.CancelCommand).Execute(null);
		await secondFinished;

		second.RunState.Value.ShouldBe(BulkRegenerationRunState.Canceled);
		((IList<BulkThumbnailItemViewModel>)second.Items).Single().Status.Value.ShouldBe(BulkRegenerationStatus.Pending);
		first.IsRunning.Value.ShouldBeTrue();

		release.SetResult();
		await firstFinished;
		first.RunState.Value.ShouldBe(BulkRegenerationRunState.Completed);
		this._host.Calls.Select(x => x.FilePath).ShouldBe(["first.jpg"]);
	}

	/// <summary>
	/// <see cref="BulkThumbnailRegenerationViewModel.Initialize"/> の再呼び出しおよび
	/// <see cref="BulkThumbnailRegenerationViewModel.Dispose"/> 時にすべての設定 ViewModel が破棄されることを検証します。
	/// </summary>
	[Fact]
	public void InitializeAndDispose_DisposesPreviousAndCurrentConfigs() {
		var createdConfigs = new List<TestBulkThumbnailConfigViewModel>();
		var typeService = CreateTypeServiceMock(mt => {
			var cfg = new TestBulkThumbnailConfigViewModel(mt);
			createdConfigs.Add(cfg);
			return cfg;
		});

		var vm = this.CreateViewModel(typeService);
		vm.Initialize([
			this.CreateMediaItem("a.jpg", MediaType.Image),
			this.CreateMediaItem("b.mp4", MediaType.Video)
		]);

		createdConfigs.Count.ShouldBe(2);
		createdConfigs.ShouldAllBe(x => !x.IsDisposed);

		// 再初期化で前の設定 ViewModel が Dispose されること
		vm.Initialize([
			this.CreateMediaItem("c.pdf", MediaType.Pdf)
		]);

		createdConfigs.Count.ShouldBe(3);
		createdConfigs[0].IsDisposed.ShouldBeTrue();
		createdConfigs[1].IsDisposed.ShouldBeTrue();
		createdConfigs[2].IsDisposed.ShouldBeFalse();

		// 本体 Dispose で現在の設定 ViewModel も Dispose されること
		vm.Dispose();
		createdConfigs[2].IsDisposed.ShouldBeTrue();
	}

	/// <summary>
	/// 進捗率は件数から四捨五入した整数の割合で、現在のカルチャの百分率の書式で表示することを検証します。
	/// </summary>
	/// <param name="completed">完了件数</param>
	/// <param name="total">全件数</param>
	/// <param name="expected">期待する表示</param>
	[Theory]
	[InlineData(0, 0, "0%")]
	[InlineData(1, 3, "33%")]
	[InlineData(2, 3, "67%")]
	[InlineData(199, 200, "100%")]
	[InlineData(5, 5, "100%")]
	public void FormatProgressPercentage_EnglishCulture(int completed, int total, string expected) {
		using var _ = new TestCultureScope("en-US");

		BulkThumbnailRegenerationViewModel.FormatProgressPercentage(completed, total).ShouldBe(expected);
	}

	/// <summary>
	/// 百分率の記号の前に空白を入れる言語（ドイツ語など）では、その書式で表示することを検証します。
	/// </summary>
	[Fact]
	public void FormatProgressPercentage_GermanCulture_UsesSpaceBeforePercentSign() {
		using var _ = new TestCultureScope("de-DE");

		var text = BulkThumbnailRegenerationViewModel.FormatProgressPercentage(1, 2);
		text.ShouldStartWith("50");
		text.ShouldEndWith("%");
		text.ShouldNotBe("50%");
	}

	/// <summary>
	/// <see cref="BulkThumbnailRegenerationViewModel.ConfigSections"/> がメディアタイプ昇順で
	/// 件数・アイコングリフ・表示名・設定 ViewModel を保持することを検証します。
	/// </summary>
	[Fact]
	public void Initialize_MultipleMediaTypes_PopulatesConfigSectionsWithExpectedMetadata() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		using var vm = this.CreateViewModel(typeService);

		vm.Initialize([]);
		vm.TotalCount.Value.ShouldBe(0);
		vm.ProgressMaximum.Value.ShouldBe(1);
		vm.ProgressPercentageText.Value.ShouldBe("0%");
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Ready);
		((ICommand)vm.ExecuteCommand).CanExecute(null).ShouldBeFalse();
		((IList<BulkThumbnailConfigSectionViewModel>)vm.ConfigSections).ShouldBeEmpty();

		vm.Initialize([
			this.CreateMediaItem(Path.Combine("media", "doc.pdf"), MediaType.Pdf),
			this.CreateMediaItem(Path.Combine("media", "pic1.jpg"), MediaType.Image),
			this.CreateMediaItem(Path.Combine("media", "clip.mp4"), MediaType.Video),
			this.CreateMediaItem(Path.Combine("media", "pic2.png"), MediaType.Image),
			this.CreateMediaItem(Path.Combine("media", "folder") + Path.DirectorySeparatorChar, MediaType.FolderGroup)
		]);

		vm.TotalCount.Value.ShouldBe(5);
		vm.ProgressMaximum.Value.ShouldBe(5);
		((ICommand)vm.ExecuteCommand).CanExecute(null).ShouldBeTrue();

		var sections = (IList<BulkThumbnailConfigSectionViewModel>)vm.ConfigSections;
		sections.Count.ShouldBe(4);
		sections.Select(s => s.MediaType).ShouldBe([MediaType.Image, MediaType.Video, MediaType.Pdf, MediaType.FolderGroup]);
		sections.Select(s => s.ItemCount).ShouldBe([2, 1, 1, 1]);
		sections.Select(s => s.MediaIconGlyph).ShouldBe(["\uE91B", "\uE714", "\uEA90", "\uE8B7"]);
		sections.Select(s => s.MediaTypeDisplayName).ShouldBe([
			"Group_MediaType_Image",
			"Group_MediaType_Video",
			"Group_MediaType_Pdf",
			"Group_MediaType_FolderGroup"
		]);
		sections.ShouldAllBe(s => s.Config.MediaType == s.MediaType);
	}

	/// <summary>
	/// <see cref="BulkThumbnailItemViewModel"/> がファイルパスおよび末尾区切り付きフォルダパスから
	/// 表示名・親ディレクトリ・アイコングリフ・メディア種別名を正しく解決することを検証します。
	/// </summary>
	[Fact]
	public void BulkThumbnailItemViewModel_ResolvesDisplayMetadata() {
		var stringProvider = new StubStringProvider();
		var fileDir = Path.Combine("photos", "2026");
		var filePath = Path.Combine(fileDir, "sample.jpg");

		using var fileItem = new BulkThumbnailItemViewModel(
			this.CreateMediaItem(filePath, MediaType.Image),
			stringProvider);
		fileItem.DisplayName.ShouldBe("sample.jpg");
		fileItem.DirectoryPath.ShouldBe(fileDir);
		fileItem.MediaIconGlyph.ShouldBe("\uE91B");
		fileItem.MediaTypeDisplayName.ShouldBe("Group_MediaType_Image");

		var folderParent = Path.Combine("albums", "2026");
		var folderPath = Path.Combine(folderParent, "vacation") + Path.DirectorySeparatorChar;
		using var folderItem = new BulkThumbnailItemViewModel(
			this.CreateMediaItem(folderPath, MediaType.FolderGroup),
			stringProvider);
		folderItem.DisplayName.ShouldBe("vacation");
		folderItem.DirectoryPath.ShouldBe(folderParent);
		folderItem.MediaIconGlyph.ShouldBe("\uE8B7");
		folderItem.MediaTypeDisplayName.ShouldBe("Group_MediaType_FolderGroup");
	}

	/// <summary>
	/// 成功・スキップ・失敗が混在する実行と再実行時に、集計カウンター・進捗率・<see cref="BulkRegenerationRunState"/>・
	/// <see cref="BulkThumbnailRegenerationViewModel.CurrentProcessingItem"/> が正しく遷移・リセットされることを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_MixedResultsAndRerun_UpdatesAndResetsCountersAndRunState() {
		var shouldFail = true;
		BulkThumbnailItemViewModel? observedProcessingItem = null;
		BulkRegenerationRunState observedStateDuringRun = BulkRegenerationRunState.Ready;
		bool canExecuteDuringRun = true;

		this._host.OnRegenerate = (model, _) => model.FilePath == "bad.jpg" && shouldFail
			? throw new InvalidOperationException("decode error")
			: Task.FromResult(true);
		using var vm = this.CreateViewModel(CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt)));

		vm.Initialize([
			this.CreateMediaItem("ok.jpg", MediaType.Image),
			this.CreateMediaItem("bad.jpg", MediaType.Image),
			this.CreateMediaItem("unknown.bin", MediaType.Unknown)
		]);

		using var processingSub = vm.CurrentProcessingItem.Subscribe(item => {
			if (item is not null) {
				observedProcessingItem ??= item;
				observedStateDuringRun = vm.RunState.Value;
				canExecuteDuringRun = ((ICommand)vm.ExecuteCommand).CanExecute(null);
			}
		});

		await ExecuteAndWaitAsync(vm);

		observedProcessingItem.ShouldNotBeNull();
		observedStateDuringRun.ShouldBe(BulkRegenerationRunState.Running);
		canExecuteDuringRun.ShouldBeFalse();

		vm.CurrentProcessingItem.Value.ShouldBeNull();
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.CompletedWithErrors);
		vm.RunStatusText.Value.ShouldBe("BulkThumbnailRegeneration_RunStatus_CompletedWithErrors");
		vm.SucceededCount.Value.ShouldBe(1);
		vm.FailedCount.Value.ShouldBe(1);
		vm.SkippedCount.Value.ShouldBe(1);
		vm.HasSucceededItems.Value.ShouldBeTrue();
		vm.HasFailedItems.Value.ShouldBeTrue();
		vm.HasSkippedItems.Value.ShouldBeTrue();
		vm.CompletedCount.Value.ShouldBe(3);
		vm.ProgressPercentageText.Value.ShouldBe("100%");
		((ICommand)vm.ExecuteCommand).CanExecute(null).ShouldBeTrue();

		// 失敗原因を解消して再実行すると、エラーとカウンターがリセットされ Completed になること
		shouldFail = false;
		await ExecuteAndWaitAsync(vm);

		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Completed);
		vm.RunStatusText.Value.ShouldBe("BulkThumbnailRegeneration_RunStatus_Completed");
		vm.SucceededCount.Value.ShouldBe(2);
		vm.FailedCount.Value.ShouldBe(0);
		vm.SkippedCount.Value.ShouldBe(1);
		vm.HasSucceededItems.Value.ShouldBeTrue();
		vm.HasFailedItems.Value.ShouldBeFalse();
		vm.HasSkippedItems.Value.ShouldBeTrue();
		vm.CompletedCount.Value.ShouldBe(3);
	}

	/// <summary>
	/// 実行中にキャンセルした際、<see cref="BulkRegenerationRunState.Canceled"/> とキャンセル表示になることを検証します。
	/// </summary>
	[Fact]
	public async Task CancelCommand_WhileRunning_SetsRunStateToCanceled() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		var (started, _) = this.BlockItem("video.mp4");

		using var vm = this.CreateViewModel(typeService);
		vm.Initialize([this.CreateMediaItem("video.mp4", MediaType.Video)]);

		var finishedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var sub = vm.IsRunning.Skip(1).Where(r => !r).Subscribe(_ => finishedTcs.TrySetResult());

		((ICommand)vm.ExecuteCommand).Execute(null);
		await started.WaitAsync(TestTimeouts.Wait);

		((ICommand)vm.CancelCommand).Execute(null);
		await finishedTcs.Task.WaitAsync(TestTimeouts.Wait);

		vm.CurrentProcessingItem.Value.ShouldBeNull();
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Canceled);
		vm.RunStatusText.Value.ShouldBe("BulkThumbnailRegeneration_RunStatus_Canceled");
		vm.SucceededCount.Value.ShouldBe(0);
		vm.FailedCount.Value.ShouldBe(0);
		vm.SkippedCount.Value.ShouldBe(0);
	}

	/// <summary>
	/// 再検索等によって元の <see cref="BaseMediaItemViewModel"/> が処理前に <see cref="IDisposable.Dispose"/> されても、
	/// <see cref="ObjectDisposedException"/> を発生させず完了し、プレビュー用サムネイル URI が更新されることを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_WhenTargetIsDisposedDuringRun_CompletesWithoutObjectDisposedExceptionAndUpdatesPreview() {
		var oldThumb = Path.Combine(Path.GetTempPath(), "thumbs", "300", "old.jpg");
		var newThumb = Path.Combine(Path.GetTempPath(), "thumbs", "300", "new.jpg");
		var filePath = Path.Combine(Path.GetTempPath(), "videos", "clip.mp4");

		var fileModel = new TestFileModel {
			Id = this._host.AddMediaItem(filePath, MediaType.Video),
			MediaType = MediaType.Video,
			FilePath = filePath,
			ThumbnailFilePath = oldThumb,
			Exists = true
		};

		var targetVm = new TestTargetMediaItemViewModel(MediaType.Video);
		targetVm.Initialize(fileModel);

		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		this._host.OnRegenerate = (model, _) => {
			model.ThumbnailFilePath = newThumb;
			return Task.FromResult(true);
		};

		using var vm = this.CreateViewModel(typeService);
		vm.Initialize([targetVm]);

		var item = ((IList<BulkThumbnailItemViewModel>)vm.Items).Single();
		item.ThumbnailFilePath.Value.ShouldNotBeNullOrEmpty();

		// 別の検索により元の ViewModel が破棄された状況を模擬する
		targetVm.Dispose();

		await ExecuteAndWaitAsync(vm);

		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Completed);
		vm.SucceededCount.Value.ShouldBe(1);
		vm.FailedCount.Value.ShouldBe(0);
		item.Status.Value.ShouldBe(BulkRegenerationStatus.Completed);
		item.ErrorMessage.Value.ShouldBe(string.Empty);
		item.ThumbnailFilePath.Value.ShouldContain("new.jpg?refresh=");
	}

	/// <summary>
	/// 読み込みエラー状態のアイテムは既定ではスキップされ、<see cref="BulkThumbnailRegenerationViewModel.IncludeReadErrorItems"/> が
	/// <c>true</c> の場合のみ再生成が実行されることを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_ReadErrorItems_SkippedByDefaultAndProcessedWhenOptedIn() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));

		var normalItem = this.CreateMediaItem("ok.jpg", MediaType.Image, FileHealthStatus.Normal);
		var errorItem = this.CreateMediaItem("broken.jpg", MediaType.Image, FileHealthStatus.ReadError);

		using var vm = this.CreateViewModel(typeService);
		vm.Initialize([normalItem, errorItem]);
		vm.HasReadErrorItems.Value.ShouldBeTrue();
		vm.IncludeReadErrorItems.Value.ShouldBeFalse();

		await ExecuteAndWaitAsync(vm);

		this._host.Calls.Select(x => x.FilePath).ShouldBe(["ok.jpg"]);
		vm.SucceededCount.Value.ShouldBe(1);
		vm.SkippedCount.Value.ShouldBe(1);

		this._host.ClearCalls();
		vm.IncludeReadErrorItems.Value = true;
		await ExecuteAndWaitAsync(vm);

		this._host.Calls.Select(x => x.FilePath).ShouldBe(["ok.jpg", "broken.jpg"]);
		vm.SucceededCount.Value.ShouldBe(2);
		vm.SkippedCount.Value.ShouldBe(0);
	}

	/// <summary>
	/// 既定では今と同じ方法で作り直し、作り直せなかったアイテムはスキップとして数え、
	/// 無効にすると種別ごとの設定の値で作り直すことを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_UseCurrentMethod_SwitchesBetweenCurrentMethodAndConfig() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		// PDF は別の画像ファイルを指定したサムネイルなど、同じ方法で作り直せない想定
		this._host.OnRegenerate = (model, _) => Task.FromResult(model.MediaType != MediaType.Pdf);

		var video = this.CreateMediaItem("a.mp4", MediaType.Video);
		var pdf = this.CreateMediaItem("b.pdf", MediaType.Pdf);

		using var vm = this.CreateViewModel(typeService);
		vm.Initialize([video, pdf]);
		vm.UseCurrentMethod.Value.ShouldBeTrue();
		vm.CanEditConfigs.Value.ShouldBeFalse();

		await ExecuteAndWaitAsync(vm);

		this._host.Calls.ShouldBe([new("a.mp4", null), new("b.pdf", null)]);
		vm.SucceededCount.Value.ShouldBe(1);
		vm.SkippedCount.Value.ShouldBe(1);
		vm.CompletedCount.Value.ShouldBe(2);
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Completed);
		vm.Items.Single(x => x.FilePath == pdf.FilePath).Status.Value.ShouldBe(BulkRegenerationStatus.Skipped);

		this._host.ClearCalls();
		this._host.OnRegenerate = (_, _) => Task.FromResult(true);
		vm.UseCurrentMethod.Value = false;
		vm.CanEditConfigs.Value.ShouldBeTrue();
		await ExecuteAndWaitAsync(vm);

		this._host.Calls.ShouldBe([new("a.mp4", new TestSettings(MediaType.Video)), new("b.pdf", new TestSettings(MediaType.Pdf))]);
		vm.SucceededCount.Value.ShouldBe(2);
		vm.SkippedCount.Value.ShouldBe(0);
	}

	/// <summary>
	/// 初期化すると、今と同じ方法で作り直す設定が既定の有効に戻ることを検証します。
	/// </summary>
	[Fact]
	public void Initialize_ResetsUseCurrentMethodToDefault() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		using var vm = this.CreateViewModel(typeService);
		vm.UseCurrentMethod.Value = false;

		vm.Initialize([this.CreateMediaItem("a.jpg", MediaType.Image)]);

		vm.UseCurrentMethod.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 実行中にウィンドウを閉じても、開き直すとそれまでの状態と設定が戻り、続きの進み具合も表示されることを検証します。
	/// </summary>
	[Fact]
	public async Task ShowCurrentRun_AfterClosedWhileRunning_RestoresProgressAndFollowsRest() {
		var (started, release) = this.BlockItem("b.mp4");
		using (var closed = this.CreateViewModel(CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt)))) {
			closed.Initialize([
				this.CreateMediaItem("a.jpg", MediaType.Image),
				this.CreateMediaItem("b.mp4", MediaType.Video),
				this.CreateMediaItem("broken.jpg", MediaType.Image, FileHealthStatus.ReadError)
			]);
			closed.UseCurrentMethod.Value = false;
			((ICommand)closed.ExecuteCommand).Execute(null);
			await started.WaitAsync(TestTimeouts.Wait);
		}

		using var vm = this.CreateViewModel(CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt)));
		vm.ShowCurrentRun();

		var items = (IList<BulkThumbnailItemViewModel>)vm.Items;
		items.Select(x => x.FilePath).ShouldBe(["a.jpg", "b.mp4", "broken.jpg"]);
		items.Select(x => x.Status.Value).ShouldBe([BulkRegenerationStatus.Completed, BulkRegenerationStatus.Processing, BulkRegenerationStatus.Pending]);
		vm.TotalCount.Value.ShouldBe(3);
		vm.CompletedCount.Value.ShouldBe(1);
		vm.CurrentProcessingItem.Value.ShouldBeSameAs(items[1]);
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Running);
		vm.IsRunning.Value.ShouldBeTrue();
		vm.HasReadErrorItems.Value.ShouldBeTrue();
		vm.UseCurrentMethod.Value.ShouldBeFalse();
		vm.ConfigViewModels.Cast<TestBulkThumbnailConfigViewModel>().ShouldAllBe(x => x.AppliedSettings == new TestSettings(x.MediaType));

		var finished = vm.IsRunning.Where(x => !x).FirstAsync();
		release.SetResult();
		await finished.WaitAsync(TestTimeouts.Wait);

		items.Select(x => x.Status.Value).ShouldBe([BulkRegenerationStatus.Completed, BulkRegenerationStatus.Completed, BulkRegenerationStatus.Skipped]);
		vm.CompletedCount.Value.ShouldBe(3);
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Completed);
	}

	/// <summary>
	/// 終わったあとに開き直すと、作り直したサムネイルと失敗の原因が表示され、同じ対象でもう一度実行できることを検証します。
	/// </summary>
	[Fact]
	public async Task ShowCurrentRun_AfterFinished_ShowsResultsAndCanExecuteAgain() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		this._host.OnRegenerate = (model, _) => {
			model.ThumbnailFilePath = "new.jpg";
			return model.FilePath == "bad.jpg" ? Task.FromException<bool>(new InvalidOperationException("decode error")) : Task.FromResult(true);
		};
		string? errorMessage;
		using (var closed = this.CreateViewModel(typeService)) {
			closed.Initialize([this.CreateMediaItem("bad.jpg", MediaType.Image), this.CreateMediaItem("ok.jpg", MediaType.Image)]);
			await ExecuteAndWaitAsync(closed);
			errorMessage = closed.Items.First().ErrorMessage.Value.ShouldNotBeNull();
		}

		using var vm = this.CreateViewModel(typeService);
		vm.ShowCurrentRun();

		var items = (IList<BulkThumbnailItemViewModel>)vm.Items;
		items.Select(x => x.Status.Value).ShouldBe([BulkRegenerationStatus.Failed, BulkRegenerationStatus.Completed]);
		items[0].ErrorMessage.Value.ShouldBe(errorMessage);
		items[1].ThumbnailFilePath.Value.ShouldContain("new.jpg?refresh=");
		vm.FailedCount.Value.ShouldBe(1);
		vm.SucceededCount.Value.ShouldBe(1);
		vm.CompletedCount.Value.ShouldBe(2);
		vm.IsRunning.Value.ShouldBeFalse();
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.CompletedWithErrors);
		vm.UseCurrentMethod.Value.ShouldBeTrue();

		this._host.OnRegenerate = (_, _) => Task.FromResult(true);
		await ExecuteAndWaitAsync(vm);

		vm.SucceededCount.Value.ShouldBe(2);
		vm.FailedCount.Value.ShouldBe(0);
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Completed);
		items[0].ErrorMessage.Value.ShouldBe(string.Empty);
	}

	/// <summary>
	/// 別の対象に切り替えたあとでも処理中の実行へ戻れ、すでに表示している場合は表示を作り直さないことを検証します。
	/// </summary>
	[Fact]
	public async Task ShowCurrentRun_AfterSwitchedToOtherItems_ReturnsToRunningBatch() {
		var (started, release) = this.BlockItem("running.mp4");
		using var vm = this.CreateViewModel(CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt)));
		vm.Initialize([this.CreateMediaItem("running.mp4", MediaType.Video)]);
		((ICommand)vm.ExecuteCommand).Execute(null);
		await started.WaitAsync(TestTimeouts.Wait);
		vm.Initialize([this.CreateMediaItem("other.jpg", MediaType.Image)]);

		vm.ShowCurrentRun();

		var item = vm.Items.ShouldHaveSingleItem();
		item.FilePath.ShouldBe("running.mp4");
		item.Status.Value.ShouldBe(BulkRegenerationStatus.Processing);

		vm.ShowCurrentRun();
		vm.Items.ShouldHaveSingleItem().ShouldBeSameAs(item);

		var finished = vm.IsRunning.Where(x => !x).FirstAsync();
		release.SetResult();
		await finished.WaitAsync(TestTimeouts.Wait);

		// 終わったあとも、結果を表示したまま何もしない
		vm.ShowCurrentRun();
		vm.Items.ShouldHaveSingleItem().ShouldBeSameAs(item);
		item.Status.Value.ShouldBe(BulkRegenerationStatus.Completed);
	}

	/// <summary>
	/// 起動してから一度も実行していない場合は、表示中の内容を変えないことを検証します。
	/// </summary>
	[Fact]
	public void ShowCurrentRun_WhenNeverExecuted_KeepsCurrentItems() {
		using var vm = this.CreateViewModel(CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt)));
		vm.Initialize([this.CreateMediaItem("a.jpg", MediaType.Image)]);

		vm.ShowCurrentRun();

		vm.Items.ShouldHaveSingleItem().FilePath.ShouldBe("a.jpg");
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Ready);
	}

	/// <summary>
	/// 複数件で <see cref="BulkThumbnailRegenerationViewModel.Initialize"/> した際に、
	/// <see cref="BulkThumbnailRegenerationViewModel.Items"/> のコレクション変更通知が 1 回の Reset にまとまることを検証します。
	/// </summary>
	[Fact]
	public void Initialize_MultipleItems_RaisesSingleResetCollectionChanged() {
		using var vm = this.CreateViewModel(CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt)));
		var actions = new List<System.Collections.Specialized.NotifyCollectionChangedAction>();
		vm.Items.CollectionChanged += (_, e) => actions.Add(e.Action);

		vm.Initialize([
			this.CreateMediaItem("1.jpg", MediaType.Image),
			this.CreateMediaItem("2.jpg", MediaType.Image),
			this.CreateMediaItem("3.jpg", MediaType.Image)
		]);

		actions.ShouldBe([System.Collections.Specialized.NotifyCollectionChangedAction.Reset]);
		vm.Items.Count.ShouldBe(3);
	}

	/// <summary>
	/// UI ターンに溜まった複数の進捗通知をまとめて反映した際に、カウンター通知が 1 回ずつに集約され、
	/// 最終件数と状態が一致することを検証します。
	/// </summary>
	[Fact]
	public void ExecuteCommand_QueuedProgressUpdates_BatchesCounterNotificationsPerUiTurn() {
		using var manualContext = new ManualSynchronizationContext();
		using var vm = this.CreateViewModel(CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt)));
		var items = Enumerable.Range(1, 10)
			.Select(i => this.CreateMediaItem($"{i}.jpg", MediaType.Image))
			.ToArray();
		vm.Initialize(items);

		var succeededNotifications = 0;
		var completedNotifications = 0;
		using var succeededSub = vm.SucceededCount.Skip(1).Subscribe(_ => succeededNotifications++);
		using var completedSub = vm.CompletedCount.Skip(1).Subscribe(_ => completedNotifications++);

		var batchCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var progressSub = new SerialDisposable();
		using var batchSub = this._host.Service.CurrentBatch.Skip(1).Take(1).Subscribe(batch => {
			if (batch is null) {
				batchCompleted.TrySetResult();
				return;
			}
			progressSub.Disposable = batch.Progress.Subscribe(
				_ => { },
				_ => batchCompleted.TrySetResult());
		});

		((ICommand)vm.ExecuteCommand).Execute(null);
		// await すると ManualSynchronizationContext に継続が積まれて止まるため、完了フラグをポーリングで待つ
		SpinWait.SpinUntil(() => batchCompleted.Task.IsCompleted, TestTimeouts.Wait).ShouldBeTrue();
		succeededNotifications.ShouldBe(0);
		completedNotifications.ShouldBe(0);

		manualContext.RunAll();

		vm.IsRunning.Value.ShouldBeFalse();
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Completed);
		vm.SucceededCount.Value.ShouldBe(10);
		vm.CompletedCount.Value.ShouldBe(10);
		succeededNotifications.ShouldBe(1);
		completedNotifications.ShouldBe(1);
		vm.Items.ShouldAllBe(x => x.Status.Value == BulkRegenerationStatus.Completed);
	}

	/// <summary>
	/// 実物のサービスを使うテスト対象を作ります。
	/// </summary>
	/// <param name="typeService">種別ごとの設定 ViewModel を作るモック。</param>
	/// <returns>テスト対象。</returns>
	private BulkThumbnailRegenerationViewModel CreateViewModel(Mock<IMediaItemTypeService> typeService) {
		return new BulkThumbnailRegenerationViewModel(typeService.Object, this._host.Service, new StubStringProvider());
	}

	/// <summary>
	/// DB に登録したアイテムを表示している ViewModel を作ります。
	/// </summary>
	/// <param name="filePath">ファイルパス。</param>
	/// <param name="mediaType">メディアタイプ。</param>
	/// <param name="healthStatus">読み込みの状態。</param>
	/// <returns>アイテムの ViewModel。</returns>
	private IMediaItemViewModel CreateMediaItem(string filePath, MediaType mediaType, FileHealthStatus healthStatus = FileHealthStatus.Normal) {
		var fileModel = new TestFileModel {
			Id = this._host.AddMediaItem(filePath, mediaType, healthStatus),
			MediaType = mediaType,
			FilePath = filePath
		};
		var mock = new Mock<IMediaItemViewModel>();
		mock.SetupGet(x => x.FileModel).Returns(fileModel);
		mock.SetupGet(x => x.FilePath).Returns(filePath);
		mock.SetupGet(x => x.MediaType).Returns(mediaType);
		mock.SetupGet(x => x.HealthStatus).Returns(healthStatus);
		mock.SetupGet(x => x.HasReadError).Returns(healthStatus == FileHealthStatus.ReadError);
		return mock.Object;
	}

	private static Mock<IMediaItemTypeService> CreateTypeServiceMock(Func<MediaType, IBulkThumbnailConfigViewModel> factory) {
		var mock = new Mock<IMediaItemTypeService>();
		mock.Setup(x => x.CreateBulkThumbnailConfigViewModel(It.IsAny<MediaType>()))
			.Returns(factory);
		return mock;
	}

	private static async Task ExecuteAndWaitAsync(BulkThumbnailRegenerationViewModel vm) {
		var finishedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var seenRunning = false;
		using var runSub = vm.IsRunning.Skip(1).Subscribe(running => {
			if (running) {
				seenRunning = true;
			} else if (seenRunning) {
				finishedTcs.TrySetResult();
			}
		});

		((ICommand)vm.ExecuteCommand).Execute(null);
		await finishedTcs.Task.WaitAsync(TestTimeouts.Wait);
	}

	private sealed class TestTargetMediaItemViewModel(MediaType mediaType) : BaseMediaItemViewModel(mediaType);

	/// <summary>
	/// 指定したファイルの作り直しを、合図するかキャンセルされるまで終わらないようにします。
	/// </summary>
	/// <param name="filePath">ファイルパス。</param>
	/// <returns>作り直しが始まると完了するタスクと、終わらせる合図。</returns>
	private (Task Started, TaskCompletionSource Release) BlockItem(string filePath) {
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		this._host.OnRegenerate = async (model, ct) => {
			if (model.FilePath == filePath) {
				started.TrySetResult();
				await release.Task.WaitAsync(ct);
			}
			return true;
		};
		return (started.Task, release);
	}

	/// <summary>
	/// どの設定 ViewModel から取り出したかを区別できる設定値です。
	/// </summary>
	/// <param name="MediaType">取り出した設定 ViewModel のメディアタイプ。</param>
	private sealed record TestSettings(MediaType MediaType) : ThumbnailRegenerationSettings;

	private sealed class TestBulkThumbnailConfigViewModel(MediaType mediaType) : IBulkThumbnailConfigViewModel, IDisposable {
		public MediaType MediaType {
			get;
		} = mediaType;

		public bool IsDisposed {
			get;
			private set;
		}

		public ThumbnailRegenerationSettings? AppliedSettings {
			get;
			private set;
		}

		public ThumbnailRegenerationSettings CreateSettings() {
			return new TestSettings(this.MediaType);
		}

		public void ApplySettings(ThumbnailRegenerationSettings settings) {
			this.AppliedSettings = settings;
		}

		public void Dispose() {
			this.IsDisposed = true;
		}
	}

	private sealed class InlineSynchronizationContext : SynchronizationContext {
		public override void Post(SendOrPostCallback d, object? state) {
			var previous = Current;
			SetSynchronizationContext(this);
			try {
				d(state);
			} finally {
				SetSynchronizationContext(previous);
			}
		}

		public override void Send(SendOrPostCallback d, object? state) {
			var previous = Current;
			SetSynchronizationContext(this);
			try {
				d(state);
			} finally {
				SetSynchronizationContext(previous);
			}
		}
	}
}