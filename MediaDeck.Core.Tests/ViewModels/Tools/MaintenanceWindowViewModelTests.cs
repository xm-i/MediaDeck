using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.ThumbnailFolder;
using MediaDeck.ViewModels.Tools;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tools;

/// <summary>
/// <see cref="MaintenanceWindowViewModel"/> の単体テスト。
/// </summary>
public sealed class MaintenanceWindowViewModelTests : IDisposable {
	private readonly CompositeDisposable _disposables = new();
	private readonly StubAppPathProvider _pathProvider = new();
	private readonly DatabaseBackupService _backupService;
	private readonly DatabaseRestoreService _restoreService;
	private readonly UnusedThumbnailService _unusedThumbnailService;
	private readonly Mock<IGeocodingDatabaseService> _geocodingDbService = new();
	private readonly Mock<IBatchReverseGeocodingService> _batchGeocodingService = new();
	private readonly TaskCompletionSource _geocodingLocalRefreshCalled = new(TaskCreationOptions.RunContinuationsAsynchronously);
	private readonly MaintenanceWindowViewModel _viewModel;

	/// <summary>
	/// <see cref="MaintenanceWindowViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MaintenanceWindowViewModelTests() {
		var stringProvider = new StubStringProvider();
		this._backupService = new DatabaseBackupService(
			new FileTestDbFactory(this._pathProvider.DatabaseFilePath),
			this._pathProvider,
			Mock.Of<IRecycleBinService>(),
			NullLogger<DatabaseBackupService>.Instance);
		this._restoreService = new DatabaseRestoreService(this._pathProvider, Mock.Of<IDatabaseMigrationService>(), NullLogger<DatabaseRestoreService>.Instance);
		var pathConfig = new PathConfigModel();
		this._unusedThumbnailService = new UnusedThumbnailService(new FileTestDbFactory(this._pathProvider.DatabaseFilePath), pathConfig, this._pathProvider, NullLogger<UnusedThumbnailService>.Instance);
		this._geocodingDbService.SetupGet(x => x.CurrentStage).Returns(new ReactiveProperty<GeocodingDatabaseTransferStage>(GeocodingDatabaseTransferStage.Idle).AddTo(this._disposables).ToReadOnlyReactiveProperty().AddTo(this._disposables));
		this._geocodingDbService.SetupGet(x => x.Progress).Returns(new ReactiveProperty<GeocodingDatabaseProgress>(GeocodingDatabaseProgress.Idle).AddTo(this._disposables).ToReadOnlyReactiveProperty().AddTo(this._disposables));
		this._geocodingDbService.SetupGet(x => x.FailureReason).Returns(new ReactiveProperty<GeocodingDatabaseFailureReason>(GeocodingDatabaseFailureReason.None).AddTo(this._disposables).ToReadOnlyReactiveProperty().AddTo(this._disposables));
		this._geocodingDbService.SetupGet(x => x.InstalledDatabase).Returns(new ReactiveProperty<InstalledGeocodingDatabaseInfo?>(null).AddTo(this._disposables).ToReadOnlyReactiveProperty().AddTo(this._disposables));
		this._geocodingDbService.Setup(x => x.RefreshInstalledInfoAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync((InstalledGeocodingDatabaseInfo?)null);
		this._batchGeocodingService.SetupGet(x => x.IsRunning).Returns(new ReactiveProperty<bool>(false).AddTo(this._disposables).ToReadOnlyReactiveProperty().AddTo(this._disposables));
		this._batchGeocodingService.SetupGet(x => x.Progress).Returns(new ReactiveProperty<BatchReverseGeocodingProgress>(BatchReverseGeocodingProgress.Empty).AddTo(this._disposables).ToReadOnlyReactiveProperty().AddTo(this._disposables));
		this._batchGeocodingService.Setup(x => x.GetCountsAsync(It.IsAny<CancellationToken>()))
			.Returns(() => {
				this._geocodingLocalRefreshCalled.TrySetResult();
				return Task.FromResult(new BatchReverseGeocodingCounts(0, 0));
			});
		this._viewModel = new MaintenanceWindowViewModel(
			new DatabaseBackupsViewModel(
				this._backupService,
				this._restoreService,
				Mock.Of<IAppNotificationService>(),
				stringProvider,
				NullLogger<DatabaseBackupsViewModel>.Instance),
			new ViewHistoryMaintenanceViewModel(
				Mock.Of<IMediaViewHistoryService>(),
				Mock.Of<IAppNotificationService>(),
				stringProvider,
				NullLogger<ViewHistoryMaintenanceViewModel>.Instance),
			new UnusedThumbnailMaintenanceViewModel(
				this._unusedThumbnailService,
				pathConfig,
				Mock.Of<IAppNotificationService>(),
				stringProvider,
				NullLogger<UnusedThumbnailMaintenanceViewModel>.Instance),
			new GeocodingMaintenanceViewModel(
				this._geocodingDbService.Object,
				this._batchGeocodingService.Object,
				Mock.Of<IAppNotificationService>(),
				stringProvider,
				NullLogger<GeocodingMaintenanceViewModel>.Instance),
			stringProvider);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._viewModel.Dispose();
		this._disposables.Dispose();
		this._unusedThumbnailService.Dispose();
		this._restoreService.Dispose();
		this._backupService.Dispose();
		this._pathProvider.Cleanup();
	}

	/// <summary>
	/// すべての種類のタブが定義の順に並び、開いたときは先頭のバックアップが選ばれていることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_ShowsAllTabsAndSelectsBackup() {
		this._viewModel.Tabs.Select(x => x.Value).ShouldBe(Enum.GetValues<MaintenanceTab>());
		this._viewModel.Tabs.Select(x => x.DisplayString).ShouldBe(["Maintenance_Tab_Backup", "Maintenance_Tab_ViewHistory", "Maintenance_Tab_Thumbnail", "Maintenance_Tab_Geocoding"]);
		this._viewModel.CurrentTab.Value.ShouldBe(MaintenanceTab.Backup);
		this._viewModel.SelectedTab.Value.ShouldBe(this._viewModel.Tabs[0]);
	}

	/// <summary>
	/// ほかの画面から指定したタブと、利用者が選んだタブのどちらでも、選択と表示中のタブが揃うことを検証します。
	/// </summary>
	[Fact]
	public void SelectTab_AndSelection_StayInSync() {
		this._viewModel.SelectTab(MaintenanceTab.ViewHistory);
		this._viewModel.SelectedTab.Value!.Value.ShouldBe(MaintenanceTab.ViewHistory);

		this._viewModel.SelectedTab.Value = this._viewModel.Tabs.Single(x => x.Value == MaintenanceTab.Backup);
		this._viewModel.CurrentTab.Value.ShouldBe(MaintenanceTab.Backup);
	}

	/// <summary>
	/// 切り替えの部品が選択をいったん外しても、表示中のタブが変わらないことを検証します。
	/// </summary>
	[Fact]
	public void SelectedTab_WhenCleared_KeepsCurrentTab() {
		this._viewModel.SelectTab(MaintenanceTab.ViewHistory);

		this._viewModel.SelectedTab.Value = null;

		this._viewModel.CurrentTab.Value.ShouldBe(MaintenanceTab.ViewHistory);
	}

	/// <summary>
	/// 画面を閉じると、それぞれのタブの ViewModel も破棄されることを検証します。
	/// </summary>
	[Fact]
	public void Dispose_DisposesTabs() {
		this._viewModel.Dispose();

		this._viewModel.Backups.DisposeState.ShouldBe(DisposeState.Disposed);
		this._viewModel.ViewHistory.DisposeState.ShouldBe(DisposeState.Disposed);
		this._viewModel.UnusedThumbnail.DisposeState.ShouldBe(DisposeState.Disposed);
		this._viewModel.Geocoding.DisposeState.ShouldBe(DisposeState.Disposed);
	}

	/// <summary>
	/// 地理データタブを選んだときに、外部通信（マニフェスト取得）を行わずローカル状態のみ更新されることを検証します。
	/// </summary>
	[Fact]
	public async Task SelectTab_Geocoding_RefreshesLocalStateWithoutFetchingManifest() {
		this._viewModel.SelectTab(MaintenanceTab.Geocoding);

		await this._geocodingLocalRefreshCalled.Task.WaitAsync(TestTimeouts.Wait);
		this._geocodingDbService.Verify(x => x.RefreshInstalledInfoAsync(It.IsAny<CancellationToken>()), Times.Once);
		this._geocodingDbService.Verify(x => x.FetchManifestAsync(It.IsAny<CancellationToken>()), Times.Never);
	}
}