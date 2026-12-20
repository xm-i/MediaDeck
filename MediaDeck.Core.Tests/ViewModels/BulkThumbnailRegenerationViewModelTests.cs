using System.Windows.Input;

using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.ViewModels.Thumbnails;

using Moq;

using R3;

using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="BulkThumbnailRegenerationViewModel"/> の単体テスト。
/// </summary>
public sealed class BulkThumbnailRegenerationViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	/// <summary>
	/// <see cref="BulkThumbnailRegenerationViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public BulkThumbnailRegenerationViewModelTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		this._syncContext = new InlineSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(this._syncContext);
	}

	/// <summary>
	/// テスト終了時に同期コンテキストを元の状態へ復元します。
	/// </summary>
	public void Dispose() {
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

		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		var items = new IMediaItemViewModel[] {
			CreateMediaItem("a.pdf", MediaType.Pdf),
			CreateMediaItem("b.jpg", MediaType.Image),
			CreateMediaItem("c.mp4", MediaType.Video),
			CreateMediaItem("d.png", MediaType.Image)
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
	/// 各アイテムに対応する設定 ViewModel の <see cref="IBulkThumbnailConfigViewModel.ApplyToAsync"/> が呼ばれ、全件完了することを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_MultipleMediaTypes_AppliesMatchingConfigToEachItem() {
		var configs = new Dictionary<MediaType, TestBulkThumbnailConfigViewModel>();
		var typeService = CreateTypeServiceMock(mt => {
			var cfg = new TestBulkThumbnailConfigViewModel(mt);
			configs[mt] = cfg;
			return cfg;
		});

		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		var img1 = CreateMediaItem("1.jpg", MediaType.Image);
		var vid1 = CreateMediaItem("2.mp4", MediaType.Video);
		var pdf1 = CreateMediaItem("3.pdf", MediaType.Pdf);
		var img2 = CreateMediaItem("4.png", MediaType.Image);

		vm.Initialize([img1, vid1, pdf1, img2]);
		await ExecuteAndWaitAsync(vm);

		vm.IsRunning.Value.ShouldBeFalse();
		vm.IsNotRunning.Value.ShouldBeTrue();
		vm.CompletedCount.Value.ShouldBe(4);
		vm.TotalCount.Value.ShouldBe(4);

		var itemList = (IList<BulkThumbnailItemViewModel>)vm.Items;
		itemList.ShouldAllBe(x => x.Status.Value == BulkRegenerationStatus.Completed);

		configs[MediaType.Image].AppliedTargets.ShouldBe([img1, img2]);
		configs[MediaType.Video].AppliedTargets.ShouldBe([vid1]);
		configs[MediaType.Pdf].AppliedTargets.ShouldBe([pdf1]);
	}

	/// <summary>
	/// <see cref="MediaType.FolderGroup"/> が先頭に含まれていても、他のメディアタイプのアイテムより後に処理されることを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_WithFolderGroup_ProcessesFolderGroupLast() {
		var executionOrder = new List<string>();
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(
			mt,
			(target, _) => {
				executionOrder.Add(target.FilePath);
				return Task.CompletedTask;
			}));

		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		var folder = CreateMediaItem("folder1", MediaType.FolderGroup);
		var img = CreateMediaItem("a.jpg", MediaType.Image);
		var vid = CreateMediaItem("b.mp4", MediaType.Video);

		vm.Initialize([folder, img, vid]);
		await ExecuteAndWaitAsync(vm);

		executionOrder.ShouldBe(["a.jpg", "b.mp4", "folder1"]);
	}

	/// <summary>
	/// <see cref="MediaType.Unknown"/> が混在する場合、設定 ViewModel は表示用に生成されるが、
	/// 実行時は <see cref="IBulkThumbnailConfigViewModel.ApplyToAsync"/> が呼ばれず <see cref="BulkRegenerationStatus.Skipped"/> となることを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_WithUnknownMediaType_SkipsUnknownItems() {
		var configs = new Dictionary<MediaType, TestBulkThumbnailConfigViewModel>();
		var typeService = CreateTypeServiceMock(mt => {
			var cfg = new TestBulkThumbnailConfigViewModel(mt);
			configs[mt] = cfg;
			return cfg;
		});

		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		var img = CreateMediaItem("a.jpg", MediaType.Image);
		var unknown = CreateMediaItem("u.bin", MediaType.Unknown);

		vm.Initialize([img, unknown]);

		var configList = (IList<IBulkThumbnailConfigViewModel>)vm.ConfigViewModels;
		configList.Select(x => x.MediaType).ShouldBe([MediaType.Image, MediaType.Unknown]);

		await ExecuteAndWaitAsync(vm);

		vm.CompletedCount.Value.ShouldBe(2);
		var itemList = (IList<BulkThumbnailItemViewModel>)vm.Items;
		itemList[0].Status.Value.ShouldBe(BulkRegenerationStatus.Completed);
		itemList[1].Status.Value.ShouldBe(BulkRegenerationStatus.Skipped);
		itemList[1].StatusText.Value.ShouldBe("BulkThumbnail_Status_Skipped");
		configs[MediaType.Unknown].AppliedTargets.ShouldBeEmpty();
		configs[MediaType.Image].AppliedTargets.ShouldBe([img]);
	}

	/// <summary>
	/// 一部のアイテムで例外が発生した場合でも、そのアイテムが <see cref="BulkRegenerationStatus.Failed"/> になり、
	/// 後続アイテムの処理が継続されることを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_WhenItemThrows_MarksFailedAndContinues() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(
			mt,
			(target, _) => {
				if (target.FilePath == "bad.jpg") {
					throw new InvalidOperationException("thumbnail failed");
				}
				return Task.CompletedTask;
			}));

		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		vm.Initialize([
			CreateMediaItem("bad.jpg", MediaType.Image),
			CreateMediaItem("ok.mp4", MediaType.Video)
		]);

		await ExecuteAndWaitAsync(vm);

		vm.CompletedCount.Value.ShouldBe(2);
		var itemList = (IList<BulkThumbnailItemViewModel>)vm.Items;
		itemList[0].Status.Value.ShouldBe(BulkRegenerationStatus.Failed);
		itemList[0].ErrorMessage.Value.ShouldBe("thumbnail failed");
		itemList[1].Status.Value.ShouldBe(BulkRegenerationStatus.Completed);
		itemList[1].ErrorMessage.Value.ShouldBeNull();
	}

	/// <summary>
	/// 実行中のキャンセルによって中断されたアイテムが <see cref="BulkRegenerationStatus.Pending"/> に戻り、
	/// 後続アイテムが実行されないことを検証します。
	/// </summary>
	[Fact]
	public async Task CancelCommand_WhileRunning_CancelsAndLeavesRemainingItemsPending() {
		var startedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var appliedPaths = new List<string>();
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(
			mt,
			async (target, ct) => {
				appliedPaths.Add(target.FilePath);
				if (target.FilePath == "first.jpg") {
					startedTcs.TrySetResult();
					await Task.Delay(Timeout.InfiniteTimeSpan, ct);
				}
			}));

		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		vm.Initialize([
			CreateMediaItem("first.jpg", MediaType.Image),
			CreateMediaItem("second.mp4", MediaType.Video)
		]);

		var finishedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var sub = vm.IsRunning.Skip(1).Where(r => !r).Subscribe(_ => finishedTcs.TrySetResult());

		((ICommand)vm.ExecuteCommand).Execute(null);
		await startedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

		vm.IsRunning.Value.ShouldBeTrue();
		vm.IsNotRunning.Value.ShouldBeFalse();

		((ICommand)vm.CancelCommand).Execute(null);
		await finishedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

		vm.IsRunning.Value.ShouldBeFalse();
		vm.IsNotRunning.Value.ShouldBeTrue();
		vm.CompletedCount.Value.ShouldBe(0);
		appliedPaths.ShouldBe(["first.jpg"]);

		var itemList = (IList<BulkThumbnailItemViewModel>)vm.Items;
		itemList[0].Status.Value.ShouldBe(BulkRegenerationStatus.Pending);
		itemList[1].Status.Value.ShouldBe(BulkRegenerationStatus.Pending);
	}

	/// <summary>
	/// 実行中に別の対象で <see cref="BulkThumbnailRegenerationViewModel.Initialize"/> した場合、
	/// 古い処理が新しい状態（件数・実行状態）を書き換えず、古い設定 ViewModel は処理の終了後に破棄されることを検証します。
	/// </summary>
	[Fact]
	public async Task Initialize_WhileRunning_DoesNotCorruptNewStateAndDisposesOldConfigsAfterRun() {
		var startedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var releaseTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var createdConfigs = new List<TestBulkThumbnailConfigViewModel>();
		var typeService = CreateTypeServiceMock(mt => {
			var cfg = new TestBulkThumbnailConfigViewModel(mt, async (target, ct) => {
				if (target.FilePath == "old.jpg") {
					startedTcs.TrySetResult();
					// キャンセルに応じず完了する設定を想定する
					await releaseTcs.Task;
				}
			});
			createdConfigs.Add(cfg);
			return cfg;
		});

		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		vm.Initialize([CreateMediaItem("old.jpg", MediaType.Image)]);
		((ICommand)vm.ExecuteCommand).Execute(null);
		await startedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

		vm.Initialize([CreateMediaItem("new.mp4", MediaType.Video)]);

		vm.IsRunning.Value.ShouldBeFalse();
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Ready);
		createdConfigs[0].IsDisposed.ShouldBeFalse();

		releaseTcs.SetResult();
		await WaitUntilAsync(() => createdConfigs[0].IsDisposed);

		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Ready);
		vm.IsRunning.Value.ShouldBeFalse();
		vm.TotalCount.Value.ShouldBe(1);
		vm.CompletedCount.Value.ShouldBe(0);
		vm.SucceededCount.Value.ShouldBe(0);
		createdConfigs[1].IsDisposed.ShouldBeFalse();
		var itemList = (IList<BulkThumbnailItemViewModel>)vm.Items;
		itemList.Single().Status.Value.ShouldBe(BulkRegenerationStatus.Pending);
	}

	/// <summary>
	/// 条件が満たされるまで待機します。
	/// </summary>
	/// <param name="condition">待機する条件。</param>
	private static async Task WaitUntilAsync(Func<bool> condition) {
		var deadline = DateTime.UtcNow.AddSeconds(5);
		while (!condition()) {
			if (DateTime.UtcNow > deadline) {
				throw new TimeoutException("条件が満たされませんでした。");
			}
			await Task.Delay(10);
		}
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

		var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		vm.Initialize([
			CreateMediaItem("a.jpg", MediaType.Image),
			CreateMediaItem("b.mp4", MediaType.Video)
		]);

		createdConfigs.Count.ShouldBe(2);
		createdConfigs.ShouldAllBe(x => !x.IsDisposed);

		// 再初期化で前の設定 ViewModel が Dispose されること
		vm.Initialize([
			CreateMediaItem("c.pdf", MediaType.Pdf)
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
		// 進捗率の表示（"0%"）はカルチャで変わるため、英語の書式に固定する
		using var culture = new TestCultureScope("en-US");
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());

		vm.Initialize([]);
		vm.TotalCount.Value.ShouldBe(0);
		vm.ProgressMaximum.Value.ShouldBe(1);
		vm.ProgressPercentageText.Value.ShouldBe("0%");
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Ready);
		((ICommand)vm.ExecuteCommand).CanExecute(null).ShouldBeFalse();
		((IList<BulkThumbnailConfigSectionViewModel>)vm.ConfigSections).ShouldBeEmpty();

		vm.Initialize([
			CreateMediaItem(Path.Combine("media", "doc.pdf"), MediaType.Pdf),
			CreateMediaItem(Path.Combine("media", "pic1.jpg"), MediaType.Image),
			CreateMediaItem(Path.Combine("media", "clip.mp4"), MediaType.Video),
			CreateMediaItem(Path.Combine("media", "pic2.png"), MediaType.Image),
			CreateMediaItem(Path.Combine("media", "folder") + Path.DirectorySeparatorChar, MediaType.FolderGroup)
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
			CreateMediaItem(filePath, MediaType.Image),
			stringProvider);
		fileItem.DisplayName.ShouldBe("sample.jpg");
		fileItem.DirectoryPath.ShouldBe(fileDir);
		fileItem.MediaIconGlyph.ShouldBe("\uE91B");
		fileItem.MediaTypeDisplayName.ShouldBe("Group_MediaType_Image");

		var folderParent = Path.Combine("albums", "2026");
		var folderPath = Path.Combine(folderParent, "vacation") + Path.DirectorySeparatorChar;
		using var folderItem = new BulkThumbnailItemViewModel(
			CreateMediaItem(folderPath, MediaType.FolderGroup),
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
		// 進捗率の表示（"100%"）はカルチャで変わるため、英語の書式に固定する
		using var culture = new TestCultureScope("en-US");
		var shouldFail = true;
		BulkThumbnailItemViewModel? observedProcessingItem = null;
		BulkRegenerationRunState observedStateDuringRun = BulkRegenerationRunState.Ready;
		bool canExecuteDuringRun = true;

		using var vm = new BulkThumbnailRegenerationViewModel(
			CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(
				mt,
				(target, _) => {
					if (target.FilePath == "bad.jpg" && shouldFail) {
						throw new InvalidOperationException("decode error");
					}
					return Task.CompletedTask;
				})).Object,
			new StubStringProvider());

		vm.Initialize([
			CreateMediaItem("ok.jpg", MediaType.Image),
			CreateMediaItem("bad.jpg", MediaType.Image),
			CreateMediaItem("unknown.bin", MediaType.Unknown)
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
		var startedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(
			mt,
			async (_, ct) => {
				startedTcs.TrySetResult();
				await Task.Delay(Timeout.InfiniteTimeSpan, ct);
			}));

		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		vm.Initialize([CreateMediaItem("video.mp4", MediaType.Video)]);

		var finishedTcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var sub = vm.IsRunning.Skip(1).Where(r => !r).Subscribe(_ => finishedTcs.TrySetResult());

		((ICommand)vm.ExecuteCommand).Execute(null);
		await startedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

		((ICommand)vm.CancelCommand).Execute(null);
		await finishedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));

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
			Id = 99,
			MediaType = MediaType.Video,
			FilePath = filePath,
			ThumbnailFilePath = oldThumb,
			Exists = true
		};

		var targetVm = new TestTargetMediaItemViewModel(MediaType.Video);
		targetVm.Initialize(fileModel);

		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(
			mt,
			(target, _) => {
				target.FileModel.ThumbnailFilePath = newThumb;
				target.RefreshThumbnail();
				return Task.CompletedTask;
			}));

		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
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
		item.ErrorMessage.Value.ShouldBeNull();
		item.ThumbnailFilePath.Value.ShouldContain("new.jpg?refresh=");
	}

	/// <summary>
	/// 読み込みエラー状態のアイテムは既定ではスキップされ、<see cref="BulkThumbnailRegenerationViewModel.IncludeReadErrorItems"/> が
	/// <c>true</c> の場合のみ再生成が実行されることを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_ReadErrorItems_SkippedByDefaultAndProcessedWhenOptedIn() {
		var processedPaths = new List<string>();
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(
			mt,
			(target, _) => {
				processedPaths.Add(target.FilePath);
				return Task.CompletedTask;
			}));

		var normalItem = CreateMediaItem("ok.jpg", MediaType.Image, FileHealthStatus.Normal);
		var errorItem = CreateMediaItem("broken.jpg", MediaType.Image, FileHealthStatus.ReadError);

		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		vm.Initialize([normalItem, errorItem]);
		vm.HasReadErrorItems.Value.ShouldBeTrue();
		vm.IncludeReadErrorItems.Value.ShouldBeFalse();

		await ExecuteAndWaitAsync(vm);

		processedPaths.ShouldBe(["ok.jpg"]);
		vm.SucceededCount.Value.ShouldBe(1);
		vm.SkippedCount.Value.ShouldBe(1);

		processedPaths.Clear();
		vm.IncludeReadErrorItems.Value = true;
		await ExecuteAndWaitAsync(vm);

		processedPaths.ShouldBe(["ok.jpg", "broken.jpg"]);
		vm.SucceededCount.Value.ShouldBe(2);
		vm.SkippedCount.Value.ShouldBe(0);
	}

	/// <summary>
	/// 既定では今と同じ方法で作り直し、作り直せなかったアイテムはスキップとして数え、
	/// 無効にすると種別ごとの設定の値で作り直すことを検証します。
	/// </summary>
	[Fact]
	public async Task ExecuteCommand_UseCurrentMethod_SwitchesBetweenCurrentMethodAndConfig() {
		var configs = new Dictionary<MediaType, TestBulkThumbnailConfigViewModel>();
		var typeService = CreateTypeServiceMock(mt => {
			var config = new TestBulkThumbnailConfigViewModel(mt) {
				// PDF は別の画像ファイルを指定したサムネイルなど、同じ方法で作り直せない想定
				CurrentMethodResult = mt != MediaType.Pdf
			};
			configs[mt] = config;
			return config;
		});

		var video = CreateMediaItem("a.mp4", MediaType.Video);
		var pdf = CreateMediaItem("b.pdf", MediaType.Pdf);

		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		vm.Initialize([video, pdf]);
		vm.UseCurrentMethod.Value.ShouldBeTrue();
		vm.CanEditConfigs.Value.ShouldBeFalse();

		await ExecuteAndWaitAsync(vm);

		configs[MediaType.Video].CurrentMethodTargets.ShouldBe([video]);
		configs[MediaType.Pdf].CurrentMethodTargets.ShouldBe([pdf]);
		configs[MediaType.Video].ConfigAppliedTargets.ShouldBeEmpty();
		configs[MediaType.Pdf].ConfigAppliedTargets.ShouldBeEmpty();
		vm.SucceededCount.Value.ShouldBe(1);
		vm.SkippedCount.Value.ShouldBe(1);
		vm.CompletedCount.Value.ShouldBe(2);
		vm.RunState.Value.ShouldBe(BulkRegenerationRunState.Completed);
		vm.Items.Single(x => x.Target == pdf).Status.Value.ShouldBe(BulkRegenerationStatus.Skipped);

		vm.UseCurrentMethod.Value = false;
		vm.CanEditConfigs.Value.ShouldBeTrue();
		await ExecuteAndWaitAsync(vm);

		configs[MediaType.Video].ConfigAppliedTargets.ShouldBe([video]);
		configs[MediaType.Pdf].ConfigAppliedTargets.ShouldBe([pdf]);
		configs[MediaType.Video].CurrentMethodTargets.Count.ShouldBe(1);
		configs[MediaType.Pdf].CurrentMethodTargets.Count.ShouldBe(1);
		vm.SucceededCount.Value.ShouldBe(2);
		vm.SkippedCount.Value.ShouldBe(0);
	}

	/// <summary>
	/// 初期化すると、今と同じ方法で作り直す設定が既定の有効に戻ることを検証します。
	/// </summary>
	[Fact]
	public void Initialize_ResetsUseCurrentMethodToDefault() {
		var typeService = CreateTypeServiceMock(mt => new TestBulkThumbnailConfigViewModel(mt));
		using var vm = new BulkThumbnailRegenerationViewModel(typeService.Object, new StubStringProvider());
		vm.UseCurrentMethod.Value = false;

		vm.Initialize([CreateMediaItem("a.jpg", MediaType.Image)]);

		vm.UseCurrentMethod.Value.ShouldBeTrue();
	}

	private static IMediaItemViewModel CreateMediaItem(string filePath, MediaType mediaType, FileHealthStatus healthStatus = FileHealthStatus.Normal) {
		var mock = new Mock<IMediaItemViewModel>();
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
		await finishedTcs.Task.WaitAsync(TimeSpan.FromSeconds(5));
	}

	private sealed class TestTargetMediaItemViewModel(MediaType mediaType) : BaseMediaItemViewModel(mediaType);

	private sealed class TestBulkThumbnailConfigViewModel : IBulkThumbnailConfigViewModel, IDisposable {
		private readonly Func<IMediaItemViewModel, CancellationToken, Task>? _applyFunc;

		public TestBulkThumbnailConfigViewModel(
			MediaType mediaType,
			Func<IMediaItemViewModel, CancellationToken, Task>? applyFunc = null) {
			this.MediaType = mediaType;
			this._applyFunc = applyFunc;
		}

		public MediaType MediaType {
			get;
		}

		public List<IMediaItemViewModel> AppliedTargets {
			get;
		} = [];

		public bool IsDisposed {
			get;
			private set;
		}

		/// <summary>
		/// <see cref="ApplyCurrentMethodAsync"/> で作り直したと返すかどうか。false の場合は作り直せずスキップした扱いになる。
		/// </summary>
		public bool CurrentMethodResult {
			get;
			set;
		} = true;

		/// <summary>
		/// 設定の値で作り直した（<see cref="ApplyToAsync"/> が呼ばれた）対象。
		/// </summary>
		public List<IMediaItemViewModel> ConfigAppliedTargets {
			get;
		} = [];

		/// <summary>
		/// 今と同じ方法で作り直した（<see cref="ApplyCurrentMethodAsync"/> が呼ばれた）対象。
		/// </summary>
		public List<IMediaItemViewModel> CurrentMethodTargets {
			get;
		} = [];

		public async Task ApplyToAsync(IMediaItemViewModel target, CancellationToken cancellationToken) {
			this.ConfigAppliedTargets.Add(target);
			this.AppliedTargets.Add(target);
			if (this._applyFunc is not null) {
				await this._applyFunc(target, cancellationToken);
			}
		}

		public async Task<bool> ApplyCurrentMethodAsync(IMediaItemViewModel target, CancellationToken cancellationToken) {
			this.CurrentMethodTargets.Add(target);
			this.AppliedTargets.Add(target);
			if (this._applyFunc is not null) {
				await this._applyFunc(target, cancellationToken);
			}
			return this.CurrentMethodResult;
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