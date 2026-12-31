using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.ViewModels.Tools;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tools;

/// <summary>
/// <see cref="GeocodingMaintenanceViewModel"/> の単体テスト。
/// </summary>
public sealed class GeocodingMaintenanceViewModelTests : IDisposable {
	private readonly CompositeDisposable _disposables = new();
	private readonly ReactiveProperty<GeocodingDatabaseTransferStage> _dbStage;
	private readonly ReactiveProperty<GeocodingDatabaseProgress> _dbProgress;
	private readonly ReactiveProperty<GeocodingDatabaseFailureReason> _dbFailureReason;
	private readonly ReactiveProperty<InstalledGeocodingDatabaseInfo?> _installedDb;
	private readonly ReactiveProperty<bool> _batchRunning;
	private readonly ReactiveProperty<BatchReverseGeocodingProgress> _batchProgress;
	private readonly Mock<IGeocodingDatabaseService> _dbService = new();
	private readonly Mock<IBatchReverseGeocodingService> _batchService = new();
	private readonly Mock<IAppNotificationService> _notification = new();
	private readonly StubStringProvider _stringProvider = new();
	private readonly GeocodingMaintenanceViewModel _viewModel;

	/// <summary>
	/// テスト用モックと ViewModel を初期化します。
	/// </summary>
	public GeocodingMaintenanceViewModelTests() {
		this._dbStage = new ReactiveProperty<GeocodingDatabaseTransferStage>(GeocodingDatabaseTransferStage.Idle).AddTo(this._disposables);
		this._dbProgress = new ReactiveProperty<GeocodingDatabaseProgress>(GeocodingDatabaseProgress.Idle).AddTo(this._disposables);
		this._dbFailureReason = new ReactiveProperty<GeocodingDatabaseFailureReason>(GeocodingDatabaseFailureReason.None).AddTo(this._disposables);
		this._installedDb = new ReactiveProperty<InstalledGeocodingDatabaseInfo?>(null).AddTo(this._disposables);
		this._batchRunning = new ReactiveProperty<bool>(false).AddTo(this._disposables);
		this._batchProgress = new ReactiveProperty<BatchReverseGeocodingProgress>(BatchReverseGeocodingProgress.Empty).AddTo(this._disposables);

		this._dbService.SetupGet(x => x.CurrentStage).Returns(this._dbStage.ToReadOnlyReactiveProperty().AddTo(this._disposables));
		this._dbService.SetupGet(x => x.Progress).Returns(this._dbProgress.ToReadOnlyReactiveProperty().AddTo(this._disposables));
		this._dbService.SetupGet(x => x.FailureReason).Returns(this._dbFailureReason.ToReadOnlyReactiveProperty().AddTo(this._disposables));
		this._dbService.SetupGet(x => x.InstalledDatabase).Returns(this._installedDb.ToReadOnlyReactiveProperty().AddTo(this._disposables));

		this._batchService.SetupGet(x => x.IsRunning).Returns(this._batchRunning.ToReadOnlyReactiveProperty().AddTo(this._disposables));
		this._batchService.SetupGet(x => x.Progress).Returns(this._batchProgress.ToReadOnlyReactiveProperty().AddTo(this._disposables));
		this._batchService.Setup(x => x.GetCountsAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(new BatchReverseGeocodingCounts(0, 0));

		this._viewModel = new GeocodingMaintenanceViewModel(
			this._dbService.Object,
			this._batchService.Object,
			this._notification.Object,
			this._stringProvider,
			NullLogger<GeocodingMaintenanceViewModel>.Instance);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._viewModel.Dispose();
		this._disposables.Dispose();
	}

	/// <summary>
	/// <see cref="GeocodingMaintenanceViewModel.RefreshLocalStateAsync"/> が外部通信せずにローカル導入状況・非互換警告・件数を更新することを検証します。
	/// </summary>
	[Fact]
	public async Task RefreshLocalStateAsync_DoesNotFetchManifestAndUpdatesLocalStatus() {
		var incompatible = new InstalledGeocodingDatabaseInfo {
			PackId = "world-standard",
			SchemaVersion = "2",
			GeometryFormat = "MDPG1",
			OvertureRelease = "2026-11-01.0",
			FileSizeBytes = 1024,
		};
		this._dbService.Setup(x => x.RefreshInstalledInfoAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(incompatible);
		this._batchService.Setup(x => x.GetCountsAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(new BatchReverseGeocodingCounts(10, 4));

		await this._viewModel.RefreshLocalStateAsync();

		this._dbService.Verify(x => x.FetchManifestAsync(It.IsAny<CancellationToken>()), Times.Never);
		this._viewModel.HasInstalledDatabase.Value.ShouldBeTrue();
		this._viewModel.HasCompatibleDatabase.Value.ShouldBeFalse();
		this._viewModel.IncompatibleWarningMessage.Value.ShouldBe("Maintenance_GeocodingIncompatibleWarning");
		this._viewModel.CanDeleteDatabase.Value.ShouldBeTrue();
		this._viewModel.CanRunBatchUnacquired.Value.ShouldBeFalse();
		this._viewModel.CanRunBatchAll.Value.ShouldBeFalse();
		this._viewModel.PositionCountsText.Value.ShouldBe("Maintenance_GeocodingPositionCountsFormat");
	}

	/// <summary>
	/// パック一覧取得で導入済み・更新あり・切り替えのバッジとボタン文言が正しく構築され、
	/// 失敗時にエラーメッセージが設定されることを検証します。
	/// </summary>
	[Fact]
	public async Task FetchPacksAsync_BuildsBadgesAndActionsAndHandlesFailure() {
		var installed = new InstalledGeocodingDatabaseInfo {
			PackId = "world-standard",
			SchemaVersion = "1",
			GeometryFormat = "MDPG1",
			OvertureRelease = "2026-11-01.0",
			FileSizeBytes = 1024,
		};
		this._installedDb.Value = installed;

		var manifest = CreateManifest("2026-12-16.0", "world-standard", "world-detailed-compact");
		this._dbService.Setup(x => x.FetchManifestAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(new GeocodingManifestFetchResult(true, manifest));

		await this._viewModel.FetchPacksAsync();

		this._viewModel.ManifestSummaryText.Value.ShouldBe("Maintenance_GeocodingManifestSummaryFormat");
		this._viewModel.Packs.Value.Count.ShouldBe(2);
		this._viewModel.Packs.Value[0].StatusBadgeText.ShouldBe("Maintenance_GeocodingPackStatus_UpdateAvailable");
		this._viewModel.Packs.Value[0].ActionButtonText.ShouldBe("Maintenance_GeocodingPackAction_Update");
		this._viewModel.Packs.Value[1].StatusBadgeText.ShouldBeEmpty();
		this._viewModel.Packs.Value[1].ActionButtonText.ShouldBe("Maintenance_GeocodingPackAction_Switch");

		// 同一リリースで再取得すると「導入済み」
		this._installedDb.Value = installed with {
			OvertureRelease = "2026-12-16.0"
		};
		this._viewModel.Packs.Value[0].StatusBadgeText.ShouldBe("Maintenance_GeocodingPackStatus_Installed");
		this._viewModel.Packs.Value[0].ActionButtonText.ShouldBe("Maintenance_GeocodingPackAction_Download");

		// 失敗時
		this._dbService.Setup(x => x.FetchManifestAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(new GeocodingManifestFetchResult(false, FailureReason: GeocodingDatabaseFailureReason.Network));
		await this._viewModel.FetchPacksAsync();
		this._viewModel.DatabaseErrorMessage.Value.ShouldBe("Maintenance_GeocodingError_Network");
	}

	/// <summary>
	/// インストール・削除・キャンセル・破棄後通知の振る舞いを検証します。
	/// </summary>
	[Fact]
	public async Task InstallAndDelete_HandleSuccessCancelFailureAndDisposeNotification() {
		var manifest = CreateManifest("2026-12-16.0", "world-standard");
		this._dbService.Setup(x => x.FetchManifestAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(new GeocodingManifestFetchResult(true, manifest));
		await this._viewModel.FetchPacksAsync();
		var item = this._viewModel.Packs.Value[0];

		// 成功
		var installed = new InstalledGeocodingDatabaseInfo {
			PackId = "world-standard",
			SchemaVersion = "1",
			GeometryFormat = "MDPG1",
			OvertureRelease = "2026-12-16.0",
			FileSizeBytes = 2048,
		};
		this._dbService.Setup(x => x.DownloadAndInstallPackAsync(item.Pack, It.IsAny<IProgress<GeocodingDatabaseProgress>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new GeocodingDatabaseInstallResult(GeocodingDatabaseInstallStatus.Installed, installed));
		this._dbService.Setup(x => x.RefreshInstalledInfoAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(installed);
		await this._viewModel.InstallPackAsync(item);
		this._viewModel.DatabaseSuccessMessage.Value.ShouldBe("Maintenance_GeocodingDbInstalledFormat");
		this._viewModel.DatabaseErrorMessage.Value.ShouldBeEmpty();
		this._viewModel.DatabaseNoticeMessage.Value.ShouldBeEmpty();

		// キャンセルは案内メッセージへ（エラーにしない）
		this._dbService.Setup(x => x.DownloadAndInstallPackAsync(item.Pack, It.IsAny<IProgress<GeocodingDatabaseProgress>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new GeocodingDatabaseInstallResult(GeocodingDatabaseInstallStatus.Canceled));
		await this._viewModel.InstallPackAsync(item);
		this._viewModel.DatabaseNoticeMessage.Value.ShouldBe("Maintenance_GeocodingDbCanceled");
		this._viewModel.DatabaseErrorMessage.Value.ShouldBeEmpty();

		// 失敗理由マッピング
		this._dbService.Setup(x => x.DownloadAndInstallPackAsync(item.Pack, It.IsAny<IProgress<GeocodingDatabaseProgress>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new GeocodingDatabaseInstallResult(GeocodingDatabaseInstallStatus.Failed, FailureReason: GeocodingDatabaseFailureReason.HashMismatch));
		await this._viewModel.InstallPackAsync(item);
		this._viewModel.DatabaseErrorMessage.Value.ShouldBe("Maintenance_GeocodingError_HashMismatch");

		// 削除成功
		this._dbService.Setup(x => x.DeleteInstalledDatabaseAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
		await this._viewModel.DeleteDatabaseAsync();
		this._viewModel.DatabaseSuccessMessage.Value.ShouldBe("Maintenance_GeocodingDbDeleted");

		// 破棄後は通知へ
		var gate = new TaskCompletionSource<GeocodingDatabaseInstallResult>(TaskCreationOptions.RunContinuationsAsynchronously);
		this._dbService.Setup(x => x.DownloadAndInstallPackAsync(item.Pack, It.IsAny<IProgress<GeocodingDatabaseProgress>?>(), It.IsAny<CancellationToken>()))
			.Returns(gate.Task);
		var installing = this._viewModel.InstallPackAsync(item);
		this._viewModel.Dispose();
		gate.SetResult(new GeocodingDatabaseInstallResult(GeocodingDatabaseInstallStatus.Installed, installed));
		await installing;
		this._notification.Verify(x => x.Notify(It.Is<AppNotification>(n => n.Severity == NotificationSeverity.Success && n.Message == "Maintenance_GeocodingDbInstalledFormat")), Times.Once);
	}

	/// <summary>
	/// 一括逆ジオコーディングの成功・対象 0 件・キャンセル・DB 利用不可・破棄後通知を検証します。
	/// </summary>
	[Fact]
	public async Task RunBatchAsync_HandlesCompletedCanceledUnavailableAndDisposeNotification() {
		var compatible = new InstalledGeocodingDatabaseInfo {
			PackId = "world-standard",
			SchemaVersion = "1",
			GeometryFormat = "MDPG1",
			OvertureRelease = "2026-12-16.0",
			FileSizeBytes = 2048,
		};
		this._dbService.Setup(x => x.RefreshInstalledInfoAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(compatible);
		this._batchService.Setup(x => x.GetCountsAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(new BatchReverseGeocodingCounts(5, 3));
		await this._viewModel.RefreshLocalStateAsync();

		this._viewModel.CanRunBatchUnacquired.Value.ShouldBeTrue();
		this._viewModel.CanRunBatchAll.Value.ShouldBeTrue();

		// 完了
		this._batchService.Setup(x => x.RunAsync(true, It.IsAny<IProgress<BatchReverseGeocodingProgress>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new BatchReverseGeocodingResult(BatchReverseGeocodingStatus.Completed, 3, 3, 2, 1));
		await this._viewModel.RunBatchAsync(onlyUnacquired: true);
		this._viewModel.BatchSuccessMessage.Value.ShouldBe("Maintenance_GeocodingBatchCompletedFormat");

		// 対象 0 件
		this._batchService.Setup(x => x.RunAsync(true, It.IsAny<IProgress<BatchReverseGeocodingProgress>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new BatchReverseGeocodingResult(BatchReverseGeocodingStatus.Completed));
		await this._viewModel.RunBatchAsync(onlyUnacquired: true);
		this._viewModel.BatchSuccessMessage.Value.ShouldBe("Maintenance_GeocodingBatchNoTargets");

		// キャンセル
		this._batchService.Setup(x => x.RunAsync(false, It.IsAny<IProgress<BatchReverseGeocodingProgress>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new BatchReverseGeocodingResult(BatchReverseGeocodingStatus.Canceled, 5, 2, 2, 0));
		await this._viewModel.RunBatchAsync(onlyUnacquired: false);
		this._viewModel.BatchNoticeMessage.Value.ShouldBe("Maintenance_GeocodingBatchCanceledFormat");

		// DB 利用不可
		this._batchService.Setup(x => x.RunAsync(false, It.IsAny<IProgress<BatchReverseGeocodingProgress>?>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync(new BatchReverseGeocodingResult(BatchReverseGeocodingStatus.DatabaseUnavailable));
		await this._viewModel.RunBatchAsync(onlyUnacquired: false);
		this._viewModel.BatchErrorMessage.Value.ShouldBe("Maintenance_GeocodingBatchDbUnavailable");

		// 破棄後は通知
		var gate = new TaskCompletionSource<BatchReverseGeocodingResult>(TaskCreationOptions.RunContinuationsAsynchronously);
		this._batchService.Setup(x => x.RunAsync(true, It.IsAny<IProgress<BatchReverseGeocodingProgress>?>(), It.IsAny<CancellationToken>()))
			.Returns(gate.Task);
		var running = this._viewModel.RunBatchAsync(onlyUnacquired: true);
		this._viewModel.Dispose();
		gate.SetResult(new BatchReverseGeocodingResult(BatchReverseGeocodingStatus.Failed));
		await running;
		this._notification.Verify(x => x.Notify(It.Is<AppNotification>(n => n.Severity == NotificationSeverity.Error && n.Message == "Maintenance_GeocodingBatchFailed")), Times.Once);
	}

	/// <summary>
	/// 転送中と一括実行中の相互排他（操作ボタン無効化）を検証します。
	/// </summary>
	[Fact]
	public async Task MutualExclusion_DisablesConflictingOperations() {
		var compatible = new InstalledGeocodingDatabaseInfo {
			PackId = "world-standard",
			SchemaVersion = "1",
			GeometryFormat = "MDPG1",
			OvertureRelease = "2026-12-16.0",
			FileSizeBytes = 2048,
		};
		this._dbService.Setup(x => x.RefreshInstalledInfoAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(compatible);
		this._batchService.Setup(x => x.GetCountsAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(new BatchReverseGeocodingCounts(5, 3));
		await this._viewModel.RefreshLocalStateAsync();

		// DB 転送中は一括・削除・一覧取得が無効
		this._dbStage.Value = GeocodingDatabaseTransferStage.Downloading;
		this._viewModel.IsTransferring.Value.ShouldBeTrue();
		this._viewModel.CanOperateDatabase.Value.ShouldBeFalse();
		this._viewModel.CanCheckPacks.Value.ShouldBeFalse();
		this._viewModel.CanDeleteDatabase.Value.ShouldBeFalse();
		this._viewModel.CanRunBatchUnacquired.Value.ShouldBeFalse();
		this._viewModel.CanRunBatchAll.Value.ShouldBeFalse();

		this._dbStage.Value = GeocodingDatabaseTransferStage.Idle;
		this._viewModel.CanOperateDatabase.Value.ShouldBeTrue();
		this._viewModel.CanRunBatchUnacquired.Value.ShouldBeTrue();

		// 一括実行中は DB 操作が無効
		this._batchRunning.Value = true;
		this._viewModel.IsBatchRunning.Value.ShouldBeTrue();
		this._viewModel.CanOperateDatabase.Value.ShouldBeFalse();
		this._viewModel.CanCheckPacks.Value.ShouldBeFalse();
		this._viewModel.CanDeleteDatabase.Value.ShouldBeFalse();
		this._viewModel.CanRunBatchUnacquired.Value.ShouldBeFalse();
		this._viewModel.CanRunBatchAll.Value.ShouldBeFalse();

		this._batchRunning.Value = false;
		this._viewModel.CanOperateDatabase.Value.ShouldBeTrue();
		this._viewModel.CanDeleteDatabase.Value.ShouldBeTrue();
	}

	private static GeocodingManifest CreateManifest(string release, params string[] packIds) {
		var sha = new string('a', 64);
		return new GeocodingManifest {
			SchemaVersion = 1,
			GeometryFormat = "MDPG1",
			OvertureRelease = release,
			License = "CDLA-Permissive-2.0",
			Packs = packIds.Select(id => new GeocodingPackInfo {
				Id = id,
				Countries = "ALL",
				Subtypes = "ALL",
				CoordScale = 100_000,
				ToleranceScale = 1.0,
				GeometryMode = "territorial",
				DivisionsCount = 1,
				PolygonsCount = 1,
				Compression = "zstd",
				FileName = $"geocoding-{id}.db.zst",
				DownloadBytes = 1024,
				DownloadSha256 = sha,
				UncompressedBytes = 2048,
				UncompressedSha256 = sha,
				Url = $"https://data.mediadeck.xm-i.net/geocoding/{release}/geocoding-{id}.db.zst",
			}).ToList(),
		};
	}
}