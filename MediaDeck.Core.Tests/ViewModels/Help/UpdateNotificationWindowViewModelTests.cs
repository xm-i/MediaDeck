using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.ViewModels.Help;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Help;

/// <summary>
/// <see cref="UpdateNotificationWindowViewModel"/> の単体テストクラス
/// </summary>
public sealed class UpdateNotificationWindowViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	/// <summary>
	/// <see cref="UpdateNotificationWindowViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public UpdateNotificationWindowViewModelTests() {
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
	/// 自動更新の対応状況に応じて <see cref="UpdateNotificationWindowViewModel.CanAutoUpdate"/>、
	/// <see cref="UpdateNotificationWindowViewModel.IsManualDownloadPrimary"/>、およびコマンド実行可否が切り替わることを確認します。
	/// </summary>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void Constructor_SetsAutoUpdateFlagsAndCommandCanExecute(bool isAutoUpdateSupported) {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new UpdateServiceTestHarness(isAutoUpdateSupported, disposables);

		// Act
		var vm = harness.CreateViewModel().AddTo(disposables);

		// Assert
		vm.CanAutoUpdate.ShouldBe(isAutoUpdateSupported);
		vm.IsManualDownloadPrimary.ShouldBe(!isAutoUpdateSupported);
		vm.UpdateAndRestartCommand.CanExecute().ShouldBe(isAutoUpdateSupported);
		vm.CancelUpdateCommand.CanExecute().ShouldBeFalse();
		vm.IsNotInstalling.Value.ShouldBeTrue();
		vm.IsInstalling.Value.ShouldBeFalse();
		vm.HasStatusSection.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 更新実行中に進捗率とステータステキストが更新され、実行中の再入が禁止され、失敗時にエラーが表示されることを確認します。
	/// </summary>
	[Fact]
	public async Task UpdateAndRestartCommand_ReflectsDownloadProgressPreventsReentrancyAndShowsFailure() {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new UpdateServiceTestHarness(isAutoUpdateSupported: true, disposables);
		var downloadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var releaseDownload = new TaskCompletionSource<UpdateInstallResult>(TaskCreationOptions.RunContinuationsAsynchronously);
		var downloadCallCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		harness.AppUpdateMock
			.Setup(x => x.DownloadAndApplyUpdateAsync(It.IsAny<CancellationToken>()))
			.Returns(async () => {
				harness.InstallState.Value = AppUpdateInstallState.Downloading;
				harness.DownloadProgress.Value = 45;
				downloadStarted.TrySetResult();
				try {
					return await releaseDownload.Task.ConfigureAwait(false);
				} finally {
					harness.InstallState.Value = AppUpdateInstallState.Failed;
					downloadCallCompleted.TrySetResult();
				}
			});

		var vm = harness.CreateViewModel().AddTo(disposables);
		var commandFinished = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		vm.IsInstalling
			.Skip(1)
			.Where(installing => !installing)
			.Subscribe(_ => commandFinished.TrySetResult())
			.AddTo(disposables);

		// Act 1: Start update
		vm.UpdateAndRestartCommand.Execute(Unit.Default);
		await downloadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));

		// Assert 1: Downloading state & reentrancy prevention
		vm.IsInstalling.Value.ShouldBeTrue();
		vm.IsNotInstalling.Value.ShouldBeFalse();
		vm.IsDownloading.Value.ShouldBeTrue();
		vm.IsApplyingUpdate.Value.ShouldBeFalse();
		vm.DownloadProgress.Value.ShouldBe(45d);
		vm.InstallStatusText.Value.ShouldBe("UpdateNotification_Status_DownloadingFormat");
		vm.UpdateAndRestartCommand.CanExecute().ShouldBeFalse();
		vm.CancelUpdateCommand.CanExecute().ShouldBeTrue();
		vm.HasStatusSection.Value.ShouldBeTrue();

		// Act 2: Complete with failure
		releaseDownload.TrySetResult(new UpdateInstallResult(UpdateInstallStatus.Failed));
		await commandFinished.Task.WaitAsync(TimeSpan.FromSeconds(5));
		await downloadCallCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5));

		// Assert 2: Error message shown and retry allowed
		vm.IsInstalling.Value.ShouldBeFalse();
		vm.IsNotInstalling.Value.ShouldBeTrue();
		vm.HasErrorMessage.Value.ShouldBeTrue();
		vm.HasStatusSection.Value.ShouldBeTrue();
		vm.ErrorMessage.Value.ShouldBe("UpdateNotification_Status_Failed");
		vm.UpdateAndRestartCommand.CanExecute().ShouldBeTrue();
	}

	/// <summary>
	/// 更新の実行中にウィンドウを閉じて ViewModel が破棄されても、更新そのものは中断されないことを確認します。
	/// </summary>
	[Fact]
	public async Task UpdateAndRestartCommand_WhenViewModelDisposedDuringDownload_DoesNotCancelUpdate() {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new UpdateServiceTestHarness(isAutoUpdateSupported: true, disposables);
		var downloadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var passedToken = new CancellationToken(true);
		harness.AppUpdateMock
			.Setup(x => x.DownloadAndApplyUpdateAsync(It.IsAny<CancellationToken>()))
			.Returns((CancellationToken ct) => {
				passedToken = ct;
				downloadStarted.TrySetResult();
				return new TaskCompletionSource<UpdateInstallResult>().Task;
			});
		var vm = harness.CreateViewModel().AddTo(disposables);

		// Act
		vm.UpdateAndRestartCommand.Execute(Unit.Default);
		await downloadStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
		vm.Dispose();

		// Assert
		passedToken.CanBeCanceled.ShouldBeFalse();
		harness.AppUpdateMock.Verify(x => x.CancelInstall(), Times.Never);
	}

	/// <summary>
	/// ダウンロード中に <see cref="UpdateNotificationWindowViewModel.CancelUpdateCommand"/> を実行するとキャンセルが呼び出されることを確認します。
	/// </summary>
	[Fact]
	public void CancelUpdateCommand_WhenDownloading_CallsCancelInstall() {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new UpdateServiceTestHarness(isAutoUpdateSupported: true, disposables);
		var vm = harness.CreateViewModel().AddTo(disposables);

		// Act
		harness.InstallState.Value = AppUpdateInstallState.Downloading;

		// Assert & Act
		vm.CancelUpdateCommand.CanExecute().ShouldBeTrue();
		vm.CancelUpdateCommand.Execute(Unit.Default);
		harness.AppUpdateMock.Verify(x => x.CancelInstall(), Times.Once);
	}

	/// <summary>
	/// 失敗したときに、失敗の理由に応じたエラーメッセージを表示することを確認します。
	/// </summary>
	[Theory]
	[InlineData(AppUpdateFailureReason.Network, "UpdateNotification_Status_FailedNetwork")]
	[InlineData(AppUpdateFailureReason.InstallLocationNotWritable, "UpdateNotification_Status_FailedNotWritable")]
	[InlineData(AppUpdateFailureReason.DiskFull, "UpdateNotification_Status_FailedDiskFull")]
	[InlineData(AppUpdateFailureReason.Unknown, "UpdateNotification_Status_Failed")]
	public void ApplyInstallState_WhenFailed_ShowsMessageForFailureReason(AppUpdateFailureReason reason, string expectedKey) {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new UpdateServiceTestHarness(isAutoUpdateSupported: true, disposables);
		var vm = harness.CreateViewModel().AddTo(disposables);

		// Act
		harness.FailureReason.Value = reason;
		harness.InstallState.Value = AppUpdateInstallState.Failed;

		// Assert
		vm.HasErrorMessage.Value.ShouldBeTrue();
		vm.ErrorMessage.Value.ShouldBe(expectedKey);
	}

	/// <summary>
	/// 「このバージョンをスキップ」でスキップしたバージョンを設定に保存し、ウィンドウを閉じることを確認します。
	/// </summary>
	[Fact]
	public void SkipVersionCommand_SavesSkippedVersionAndCloses() {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new UpdateServiceTestHarness(isAutoUpdateSupported: true, disposables);
		harness.AvailableUpdate.Value = new AppUpdateInfo {
			TagName = "v1.2.0",
			VersionText = "1.2.0",
			CurrentVersionText = "1.1.1",
			ReleaseName = "Release v1.2.0",
			ReleaseNotes = string.Empty,
			HtmlUrl = "https://github.com/xm-i/MediaDeck/releases/tag/v1.2.0"
		};
		var vm = harness.CreateViewModel().AddTo(disposables);
		var closeRequested = false;
		vm.RequestClose.Subscribe(_ => closeRequested = true).AddTo(disposables);

		// Act
		vm.SkipVersionCommand.CanExecute().ShouldBeTrue();
		vm.SkipVersionCommand.Execute(Unit.Default);

		// Assert
		harness.EnvironmentConfig.SkippedUpdateVersion.Value.ShouldBe("1.2.0");
		closeRequested.ShouldBeTrue();
	}

	/// <summary>
	/// 適用を終えて再起動待ちになると、閉じるボタンと再起動を促す表示が出て、更新を再び開始できないことを確認します。
	/// </summary>
	[Fact]
	public void ApplyInstallState_WhenRestartPending_ShowsRestartMessageAndAllowsClose() {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new UpdateServiceTestHarness(isAutoUpdateSupported: true, disposables);
		var vm = harness.CreateViewModel().AddTo(disposables);

		// Act
		harness.InstallState.Value = AppUpdateInstallState.Applying;
		harness.InstallState.Value = AppUpdateInstallState.RestartPending;

		// Assert
		vm.IsRestartPending.Value.ShouldBeTrue();
		vm.IsNotInstalling.Value.ShouldBeTrue();
		vm.IsApplyingUpdate.Value.ShouldBeFalse();
		vm.HasStatusSection.Value.ShouldBeTrue();
		vm.InstallStatusText.Value.ShouldBe("UpdateNotification_Status_RestartPending");
		vm.UpdateAndRestartCommand.CanExecute().ShouldBeFalse();
		vm.CancelUpdateCommand.CanExecute().ShouldBeFalse();
	}

	/// <summary>
	/// 更新先バージョン文字列が空（Store版でバージョン未確定時）の場合に未知バージョン用の移行表示キーが使用されることを確認します。
	/// </summary>
	[Fact]
	public void ApplyUpdateInfo_WhenVersionTextIsEmpty_UsesUnknownLatestTransitionFormat() {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new UpdateServiceTestHarness(isAutoUpdateSupported: true, disposables);
		harness.AvailableUpdate.Value = new AppUpdateInfo {
			TagName = string.Empty,
			VersionText = string.Empty,
			CurrentVersionText = "1.1.1",
			ReleaseName = string.Empty,
			ReleaseNotes = string.Empty,
			HtmlUrl = "ms-windows-store://pdp/?ProductId=9P4G7D3P2XM4",
			PublishedAt = null
		};

		// Act
		var vm = harness.CreateViewModel().AddTo(disposables);

		// Assert
		vm.VersionTransitionText.Value.ShouldBe("UpdateNotification_VersionTransitionUnknownLatestFormat");
		vm.HasReleaseName.Value.ShouldBeFalse();
		vm.HasPublishedAt.Value.ShouldBeFalse();
		vm.ReleaseNotes.Value.ShouldBe("UpdateNotification_NoReleaseNotes");
	}

	/// <summary>
	/// <see cref="AboutWindowViewModel"/> で <see cref="UpdateCheckStatus.NotSupported"/> およびバージョン未確定の更新情報が適切なリソースキーで表示されることを確認します。
	/// </summary>
	[Fact]
	public async Task AboutWindowViewModel_DisplaysNotSupportedAndUnknownVersionUpdateMessages() {
		// Arrange
		using var disposables = new CompositeDisposable();
		var harness = new UpdateServiceTestHarness(isAutoUpdateSupported: false, disposables);
		var pathProvider = new StubAppPathProvider();
		try {
			var checkCompleted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			harness.AppUpdateMock
				.Setup(x => x.CheckForUpdatesAsync(It.IsAny<CancellationToken>()))
				.ReturnsAsync(() => {
					checkCompleted.TrySetResult();
					return new UpdateCheckResult(UpdateCheckStatus.NotSupported);
				});

			var aboutVm = new AboutWindowViewModel(
				new StubStringProvider(),
				pathProvider,
				harness.AppEnvMock.Object,
				harness.AppUpdateMock.Object).AddTo(disposables);

			// Assert initial & NotSupported
			aboutVm.IsUpdateCheckSupported.ShouldBeTrue();
			aboutVm.CheckForUpdatesCommand.Execute(Unit.Default);
			await checkCompleted.Task.WaitAsync(TimeSpan.FromSeconds(5));
			aboutVm.UpdateStatusMessage.Value.ShouldBe("About_UpdateStatus_NotSupported");

			// Act & Assert empty VersionText update
			harness.AvailableUpdate.Value = new AppUpdateInfo {
				TagName = string.Empty,
				VersionText = string.Empty,
				CurrentVersionText = "1.1.1",
				ReleaseName = string.Empty,
				ReleaseNotes = string.Empty,
				HtmlUrl = "ms-windows-store://pdp/?ProductId=9P4G7D3P2XM4"
			};
			aboutVm.HasAvailableUpdate.Value.ShouldBeTrue();
			aboutVm.UpdateStatusMessage.Value.ShouldBe("About_UpdateStatus_Available");
		} finally {
			pathProvider.Cleanup();
		}
	}

	/// <summary>
	/// テスト用のサービスモック群を束ねるハーネス
	/// </summary>
	private sealed class UpdateServiceTestHarness {
		private readonly StubStringProvider _stringProvider = new();

		/// <summary>
		/// <see cref="UpdateServiceTestHarness"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		/// <param name="isAutoUpdateSupported">自動更新対応とするかどうか</param>
		/// <param name="disposables">破棄管理用コンテナ</param>
		public UpdateServiceTestHarness(bool isAutoUpdateSupported, CompositeDisposable disposables) {
			this.AvailableUpdate = new ReactiveProperty<AppUpdateInfo?>(null).AddTo(disposables);
			this.IsChecking = new ReactiveProperty<bool>(false).AddTo(disposables);
			this.InstallState = new ReactiveProperty<AppUpdateInstallState>(AppUpdateInstallState.Idle).AddTo(disposables);
			this.DownloadProgress = new ReactiveProperty<int>(0).AddTo(disposables);
			this.FailureReason = new ReactiveProperty<AppUpdateFailureReason>(AppUpdateFailureReason.None).AddTo(disposables);

			this.AppUpdateMock = new Mock<IAppUpdateService>();
			this.AppUpdateMock.SetupGet(x => x.IsAutoUpdateSupported).Returns(isAutoUpdateSupported);
			this.AppUpdateMock.SetupGet(x => x.IsUpdateCheckSupported).Returns(true);
			this.AppUpdateMock.SetupGet(x => x.AvailableUpdate).Returns(this.AvailableUpdate);
			this.AppUpdateMock.SetupGet(x => x.IsChecking).Returns(this.IsChecking);
			this.AppUpdateMock.SetupGet(x => x.InstallState).Returns(this.InstallState);
			this.AppUpdateMock.SetupGet(x => x.DownloadProgress).Returns(this.DownloadProgress);
			this.AppUpdateMock.SetupGet(x => x.FailureReason).Returns(this.FailureReason);

			this.AppEnvMock = new Mock<IAppEnvironmentService>();
			this.AppEnvMock.SetupGet(x => x.IsUnpackaged).Returns(true);
			this.AppEnvMock.SetupGet(x => x.CurrentVersion).Returns(new Version(1, 1, 1, 0));
		}

		/// <summary>
		/// 利用可能更新情報のリアクティブプロパティ
		/// </summary>
		public ReactiveProperty<AppUpdateInfo?> AvailableUpdate {
			get;
		}

		/// <summary>
		/// 確認中フラグのリアクティブプロパティ
		/// </summary>
		public ReactiveProperty<bool> IsChecking {
			get;
		}

		/// <summary>
		/// インストール状態のリアクティブプロパティ
		/// </summary>
		public ReactiveProperty<AppUpdateInstallState> InstallState {
			get;
		}

		/// <summary>
		/// ダウンロード進捗率のリアクティブプロパティ
		/// </summary>
		public ReactiveProperty<int> DownloadProgress {
			get;
		}

		/// <summary>
		/// 環境設定
		/// </summary>
		public EnvironmentConfigModel EnvironmentConfig {
			get;
		} = new();

		/// <summary>
		/// 失敗理由のリアクティブプロパティ
		/// </summary>
		public ReactiveProperty<AppUpdateFailureReason> FailureReason {
			get;
		}

		/// <summary>
		/// <see cref="IAppUpdateService"/> のモック
		/// </summary>
		public Mock<IAppUpdateService> AppUpdateMock {
			get;
		}

		/// <summary>
		/// <see cref="IAppEnvironmentService"/> のモック
		/// </summary>
		public Mock<IAppEnvironmentService> AppEnvMock {
			get;
		}

		/// <summary>
		/// テスト対象の <see cref="UpdateNotificationWindowViewModel"/> を生成します。
		/// </summary>
		/// <returns>生成された ViewModel</returns>
		public UpdateNotificationWindowViewModel CreateViewModel() {
			return new UpdateNotificationWindowViewModel(
				this.AppUpdateMock.Object,
				this.AppEnvMock.Object,
				this.EnvironmentConfig,
				this._stringProvider);
		}
	}

	private sealed class InlineSynchronizationContext : SynchronizationContext {
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}