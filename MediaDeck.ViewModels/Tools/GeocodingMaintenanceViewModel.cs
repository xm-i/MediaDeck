using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// メンテナンス画面の地理データタブに表示するパック一覧の 1 行分のモデルです。
/// </summary>
/// <param name="Pack">マニフェストのパック情報。</param>
/// <param name="DisplayName">表示名。</param>
/// <param name="DetailText">ダウンロードサイズ・展開後サイズの説明文字列。</param>
/// <param name="StatusBadgeText">導入状態バッジの文字列（未該当時は空文字）。</param>
/// <param name="ActionButtonText">操作ボタンのラベル（ダウンロード／更新／切り替え）。</param>
/// <param name="ActionAccessibleName">操作ボタンのアクセシブル名。</param>
public sealed record GeocodingPackItem(
	GeocodingPackInfo Pack,
	string DisplayName,
	string DetailText,
	string StatusBadgeText,
	string ActionButtonText,
	string ActionAccessibleName);

/// <summary>
/// メンテナンス画面の「地理データ」タブ（地理データベースの管理と一括逆ジオコーディング）の ViewModel です。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class GeocodingMaintenanceViewModel : ViewModelBase {
	private readonly IGeocodingDatabaseService _geocodingDatabaseService;
	private readonly IBatchReverseGeocodingService _batchReverseGeocodingService;
	private readonly IAppNotificationService _notificationService;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<GeocodingMaintenanceViewModel> _logger;

	private GeocodingManifest? _manifest;
	private int _totalPositionsCount;
	private int _unacquiredPositionsCount;

	/// <summary>
	/// <see cref="GeocodingMaintenanceViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="geocodingDatabaseService">地理データベース管理サービス。</param>
	/// <param name="batchReverseGeocodingService">一括逆ジオコーディングサービス。</param>
	/// <param name="notificationService">画面を閉じたあとに結果を伝えるための通知サービス。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <param name="logger">ロガー。</param>
	public GeocodingMaintenanceViewModel(
		IGeocodingDatabaseService geocodingDatabaseService,
		IBatchReverseGeocodingService batchReverseGeocodingService,
		IAppNotificationService notificationService,
		IStringProvider stringProvider,
		ILogger<GeocodingMaintenanceViewModel> logger) {
		this._geocodingDatabaseService = geocodingDatabaseService;
		this._batchReverseGeocodingService = batchReverseGeocodingService;
		this._notificationService = notificationService;
		this._stringProvider = stringProvider;
		this._logger = logger;

		this.InstalledStatusText = new BindableReactiveProperty<string>(stringProvider.GetString("Maintenance_GeocodingInstalledNone")).AddTo(this.CompositeDisposable);
		this.IncompatibleWarningMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HasInstalledDatabase = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.HasCompatibleDatabase = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ManifestSummaryText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.Packs = new BindableReactiveProperty<IReadOnlyList<GeocodingPackItem>>([]).AddTo(this.CompositeDisposable);

		this.IsCheckingPacks = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsTransferring = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsDeletingDatabase = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.TransferStatusText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.TransferProgressPercent = new BindableReactiveProperty<double>(0).AddTo(this.CompositeDisposable);
		this.IsTransferIndeterminate = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.DatabaseSuccessMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.DatabaseNoticeMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.DatabaseErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.PositionCountsText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IsBatchRunning = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.BatchProgressText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.BatchProgressPercent = new BindableReactiveProperty<double>(0).AddTo(this.CompositeDisposable);
		this.BatchSuccessMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.BatchNoticeMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.BatchErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.CanOperateDatabase = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.CanCheckPacks = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.CanDeleteDatabase = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CanRunBatchUnacquired = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CanRunBatchAll = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this.CheckPacksCommand = this.CanCheckPacks.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.CheckPacksCommand
			.SubscribeAwait(async (_, ct) => await this.FetchPacksAsync(ct), AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);

		this.CancelDownloadCommand = this.IsTransferring.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.CancelDownloadCommand
			.Subscribe(_ => this._geocodingDatabaseService.CancelDownload())
			.AddTo(this.CompositeDisposable);

		this.RunUnacquiredCommand = this.CanRunBatchUnacquired.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.RunUnacquiredCommand
			.SubscribeAwait(async (_, _) => await this.RunBatchAsync(onlyUnacquired: true), AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);

		this.CancelBatchCommand = this.IsBatchRunning.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.CancelBatchCommand
			.Subscribe(_ => this._batchReverseGeocodingService.Cancel())
			.AddTo(this.CompositeDisposable);

		// Singleton サービスの現在値を即時反映する
		this.ApplyInstalledInfo(geocodingDatabaseService.InstalledDatabase.CurrentValue);
		this.ApplyTransferState(geocodingDatabaseService.CurrentStage.CurrentValue, geocodingDatabaseService.Progress.CurrentValue);
		this.ApplyBatchState(batchReverseGeocodingService.IsRunning.CurrentValue, batchReverseGeocodingService.Progress.CurrentValue);
		this.UpdatePositionCountsText();
		this.UpdateAvailability();

		var installedObservable = geocodingDatabaseService.InstalledDatabase.AsObservable();
		var transferObservable = Observable.CombineLatest(
			geocodingDatabaseService.CurrentStage.AsObservable(),
			geocodingDatabaseService.Progress.AsObservable(),
			(stage, progress) => (stage, progress));
		var batchObservable = Observable.CombineLatest(
			batchReverseGeocodingService.IsRunning.AsObservable(),
			batchReverseGeocodingService.Progress.AsObservable(),
			(isRunning, progress) => (isRunning, progress));

		if (SynchronizationContext.Current != null) {
			installedObservable = installedObservable.ObserveOnCurrentSynchronizationContext();
			transferObservable = transferObservable.ObserveOnCurrentSynchronizationContext();
			batchObservable = batchObservable.ObserveOnCurrentSynchronizationContext();
		}

		installedObservable
			.Subscribe(this.ApplyInstalledInfo)
			.AddTo(this.CompositeDisposable);
		transferObservable
			.Subscribe(x => this.ApplyTransferState(x.stage, x.progress))
			.AddTo(this.CompositeDisposable);
		batchObservable
			.Subscribe(x => this.ApplyBatchState(x.isRunning, x.progress))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 現在の導入状況テキスト。
	/// </summary>
	public BindableReactiveProperty<string> InstalledStatusText {
		get;
	}

	/// <summary>
	/// 非互換 DB が配置されている場合の警告メッセージ。
	/// </summary>
	public BindableReactiveProperty<string> IncompatibleWarningMessage {
		get;
	}

	/// <summary>
	/// 地理データベースが配置されているかどうか（非互換を含む）。
	/// </summary>
	public BindableReactiveProperty<bool> HasInstalledDatabase {
		get;
	}

	/// <summary>
	/// 互換性のある地理データベースが配置されているかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> HasCompatibleDatabase {
		get;
	}

	/// <summary>
	/// 取得済みマニフェストの概要テキスト。
	/// </summary>
	public BindableReactiveProperty<string> ManifestSummaryText {
		get;
	}

	/// <summary>
	/// 取得済みの利用可能なパック一覧。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<GeocodingPackItem>> Packs {
		get;
	}

	/// <summary>
	/// パック一覧を取得中かどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsCheckingPacks {
		get;
	}

	/// <summary>
	/// パックのダウンロード・展開・配置を実行中かどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsTransferring {
		get;
	}

	/// <summary>
	/// 地理データベースを削除中かどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsDeletingDatabase {
		get;
	}

	/// <summary>
	/// ダウンロード・展開・配置の進行状況テキスト。
	/// </summary>
	public BindableReactiveProperty<string> TransferStatusText {
		get;
	}

	/// <summary>
	/// ダウンロード・展開・配置の進捗率（0〜100）。
	/// </summary>
	public BindableReactiveProperty<double> TransferProgressPercent {
		get;
	}

	/// <summary>
	/// ダウンロード・展開・配置の進捗バーを不確定表示にするかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsTransferIndeterminate {
		get;
	}

	/// <summary>
	/// 地理データベース操作の成功メッセージ。
	/// </summary>
	public BindableReactiveProperty<string> DatabaseSuccessMessage {
		get;
	}

	/// <summary>
	/// 地理データベース操作の案内メッセージ（キャンセルなど）。
	/// </summary>
	public BindableReactiveProperty<string> DatabaseNoticeMessage {
		get;
	}

	/// <summary>
	/// 地理データベース操作のエラーメッセージ。
	/// </summary>
	public BindableReactiveProperty<string> DatabaseErrorMessage {
		get;
	}

	/// <summary>
	/// ライブラリ内の座標件数テキスト。
	/// </summary>
	public BindableReactiveProperty<string> PositionCountsText {
		get;
	}

	/// <summary>
	/// 一括逆ジオコーディングを実行中かどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsBatchRunning {
		get;
	}

	/// <summary>
	/// 一括逆ジオコーディングの進捗テキスト。
	/// </summary>
	public BindableReactiveProperty<string> BatchProgressText {
		get;
	}

	/// <summary>
	/// 一括逆ジオコーディングの進捗率（0〜100）。
	/// </summary>
	public BindableReactiveProperty<double> BatchProgressPercent {
		get;
	}

	/// <summary>
	/// 一括逆ジオコーディングの成功メッセージ。
	/// </summary>
	public BindableReactiveProperty<string> BatchSuccessMessage {
		get;
	}

	/// <summary>
	/// 一括逆ジオコーディングの案内メッセージ（キャンセルなど）。
	/// </summary>
	public BindableReactiveProperty<string> BatchNoticeMessage {
		get;
	}

	/// <summary>
	/// 一括逆ジオコーディングのエラーメッセージ。
	/// </summary>
	public BindableReactiveProperty<string> BatchErrorMessage {
		get;
	}

	/// <summary>
	/// パックのダウンロード・更新・切り替えボタンを操作できるかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> CanOperateDatabase {
		get;
	}

	/// <summary>
	/// パック一覧確認ボタンを操作できるかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> CanCheckPacks {
		get;
	}

	/// <summary>
	/// 削除ボタンを操作できるかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> CanDeleteDatabase {
		get;
	}

	/// <summary>
	/// 未取得分の一括逆ジオコーディングを実行できるかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> CanRunBatchUnacquired {
		get;
	}

	/// <summary>
	/// 全件の再取得を実行できるかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> CanRunBatchAll {
		get;
	}

	/// <summary>
	/// 登録済み座標の総数（確認ダイアログ表示用）。
	/// </summary>
	public int TotalPositionsCount {
		get {
			return this._totalPositionsCount;
		}
	}

	/// <summary>
	/// 配布サーバーからパック一覧を取得するコマンド。
	/// </summary>
	public ReactiveCommand CheckPacksCommand {
		get;
	}

	/// <summary>
	/// 実行中のダウンロード・展開をキャンセルするコマンド。
	/// </summary>
	public ReactiveCommand CancelDownloadCommand {
		get;
	}

	/// <summary>
	/// 未取得の座標に対して一括逆ジオコーディングを実行するコマンド。
	/// </summary>
	public ReactiveCommand RunUnacquiredCommand {
		get;
	}

	/// <summary>
	/// 実行中の一括逆ジオコーディングをキャンセルするコマンド。
	/// </summary>
	public ReactiveCommand CancelBatchCommand {
		get;
	}

	/// <summary>
	/// 外部通信を行わずに、ローカルの地理データベース導入状況と座標件数を読み込み直します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>読み込み完了タスク。</returns>
	public async Task RefreshLocalStateAsync(CancellationToken cancellationToken = default) {
		try {
			var installed = await this._geocodingDatabaseService.RefreshInstalledInfoAsync(cancellationToken);
			var counts = await this._batchReverseGeocodingService.GetCountsAsync(cancellationToken);
			if (this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			this.ApplyInstalledInfo(installed);
			this._totalPositionsCount = counts.TotalPositions;
			this._unacquiredPositionsCount = counts.UnacquiredPositions;
			this.UpdatePositionCountsText();
			this.UpdateAvailability();
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			// 画面を閉じたことによる中断は無視する
		} catch (Exception ex) {
			this._logger.LogError(ex, "地理データのローカル状態の読み込みに失敗しました。");
		}
	}

	/// <summary>
	/// 配布サーバーからマニフェストを取得してパック一覧を更新します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>取得完了タスク。</returns>
	public async Task FetchPacksAsync(CancellationToken cancellationToken = default) {
		if (!this.CanCheckPacks.Value) {
			return;
		}
		this.DatabaseSuccessMessage.Value = string.Empty;
		this.DatabaseNoticeMessage.Value = string.Empty;
		this.DatabaseErrorMessage.Value = string.Empty;
		this.IsCheckingPacks.Value = true;
		this.UpdateAvailability();

		GeocodingManifestFetchResult? result = null;
		try {
			result = await this._geocodingDatabaseService.FetchManifestAsync(cancellationToken);
		} catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
			return;
		} catch (Exception ex) {
			this._logger.LogError(ex, "パック一覧の取得中にエラーが発生しました。");
		}

		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}

		this.IsCheckingPacks.Value = false;
		if (result is { IsSuccess: true, Manifest: { } manifest }) {
			this._manifest = manifest;
			this.ManifestSummaryText.Value = this._stringProvider.GetString(
				"Maintenance_GeocodingManifestSummaryFormat",
				manifest.OvertureRelease);
			this.RebuildPackItems();
		} else {
			this.DatabaseErrorMessage.Value = this.GetDatabaseErrorMessage(
				result?.FailureReason ?? GeocodingDatabaseFailureReason.Unknown);
		}
		this.UpdateAvailability();
	}

	/// <summary>
	/// 指定したパックをダウンロード・検証・展開して配置します。
	/// 実行中に画面が閉じられた場合も処理を続け、結果は通知で伝えます。
	/// </summary>
	/// <param name="item">導入するパック行。</param>
	/// <returns>完了タスク。</returns>
	public async Task InstallPackAsync(GeocodingPackItem item) {
		ArgumentNullException.ThrowIfNull(item);
		if (!this.CanOperateDatabase.Value) {
			return;
		}

		this.DatabaseSuccessMessage.Value = string.Empty;
		this.DatabaseNoticeMessage.Value = string.Empty;
		this.DatabaseErrorMessage.Value = string.Empty;

		GeocodingDatabaseInstallResult result;
		try {
			// 画面を閉じてもダウンロード・配置を続行する（中断はキャンセルボタンで行う）
			result = await this._geocodingDatabaseService.DownloadAndInstallPackAsync(item.Pack, cancellationToken: CancellationToken.None);
		} catch (Exception ex) {
			this._logger.LogError(ex, "地理データベースのインストール中にエラーが発生しました。PackId: {PackId}", item.Pack.Id);
			result = new GeocodingDatabaseInstallResult(
				GeocodingDatabaseInstallStatus.Failed,
				FailureReason: GeocodingDatabaseFailureReason.Unknown);
		}

		var (isSuccess, isError, message) = result.Status switch {
			GeocodingDatabaseInstallStatus.Installed => (
				true,
				false,
				this._stringProvider.GetString("Maintenance_GeocodingDbInstalledFormat", this.ResolvePackDisplayName(item.Pack.Id))),
			GeocodingDatabaseInstallStatus.Canceled => (
				false,
				false,
				this._stringProvider.GetString("Maintenance_GeocodingDbCanceled")),
			GeocodingDatabaseInstallStatus.AlreadyInProgress => (
				false,
				true,
				this._stringProvider.GetString("Maintenance_GeocodingDbAlreadyInProgress")),
			_ => (
				false,
				true,
				this.GetDatabaseErrorMessage(result.FailureReason)),
		};

		if (this.DisposeState != DisposeState.NotDisposed) {
			this.NotifyResult(isSuccess, isError, message);
			return;
		}

		if (isSuccess) {
			this.DatabaseSuccessMessage.Value = message;
		} else if (isError) {
			this.DatabaseErrorMessage.Value = message;
		} else {
			this.DatabaseNoticeMessage.Value = message;
		}

		await this.RefreshLocalStateAsync();
		this.RebuildPackItems();
		this.UpdateAvailability();
	}

	/// <summary>
	/// 配置済みの地理データベースを削除します。
	/// 実行中に画面が閉じられた場合も処理を続け、結果は通知で伝えます。
	/// </summary>
	/// <returns>完了タスク。</returns>
	public async Task DeleteDatabaseAsync() {
		if (!this.CanDeleteDatabase.Value) {
			return;
		}

		this.DatabaseSuccessMessage.Value = string.Empty;
		this.DatabaseNoticeMessage.Value = string.Empty;
		this.DatabaseErrorMessage.Value = string.Empty;
		this.IsDeletingDatabase.Value = true;
		this.UpdateAvailability();

		var deleted = false;
		try {
			deleted = await this._geocodingDatabaseService.DeleteInstalledDatabaseAsync(CancellationToken.None);
		} catch (Exception ex) {
			this._logger.LogError(ex, "地理データベースの削除に失敗しました。");
		}

		var message = this._stringProvider.GetString(deleted ? "Maintenance_GeocodingDbDeleted" : "Maintenance_GeocodingDbDeleteError");
		if (this.DisposeState != DisposeState.NotDisposed) {
			this._notificationService.Notify(deleted ? AppNotification.Success(message) : AppNotification.Error(message));
			return;
		}

		this.IsDeletingDatabase.Value = false;
		if (deleted) {
			this.DatabaseSuccessMessage.Value = message;
		} else {
			this.DatabaseErrorMessage.Value = message;
		}

		await this.RefreshLocalStateAsync();
		this.RebuildPackItems();
		this.UpdateAvailability();
	}

	/// <summary>
	/// 登録済み座標に対して一括逆ジオコーディングを実行します。
	/// 実行中に画面が閉じられた場合も処理を続け、結果は通知で伝えます。
	/// </summary>
	/// <param name="onlyUnacquired"><see langword="true"/> の場合は未取得のみ、<see langword="false"/> の場合は全件を再取得します。</param>
	/// <returns>完了タスク。</returns>
	public async Task RunBatchAsync(bool onlyUnacquired) {
		var canRun = onlyUnacquired ? this.CanRunBatchUnacquired.Value : this.CanRunBatchAll.Value;
		if (!canRun) {
			return;
		}

		this.BatchSuccessMessage.Value = string.Empty;
		this.BatchNoticeMessage.Value = string.Empty;
		this.BatchErrorMessage.Value = string.Empty;

		BatchReverseGeocodingResult result;
		try {
			result = await this._batchReverseGeocodingService.RunAsync(onlyUnacquired, cancellationToken: CancellationToken.None);
		} catch (Exception ex) {
			this._logger.LogError(ex, "一括逆ジオコーディング中にエラーが発生しました。");
			result = new BatchReverseGeocodingResult(BatchReverseGeocodingStatus.Failed);
		}

		var (isSuccess, isError, message) = result.Status switch {
			BatchReverseGeocodingStatus.Completed when result.TotalCount == 0 => (
				true,
				false,
				this._stringProvider.GetString("Maintenance_GeocodingBatchNoTargets")),
			BatchReverseGeocodingStatus.Completed => (
				true,
				false,
				this._stringProvider.GetString(
					"Maintenance_GeocodingBatchCompletedFormat",
					result.ProcessedCount.ToString("N0", CultureInfo.CurrentCulture),
					result.ResolvedCount.ToString("N0", CultureInfo.CurrentCulture),
					result.NoMatchCount.ToString("N0", CultureInfo.CurrentCulture))),
			BatchReverseGeocodingStatus.Canceled => (
				false,
				false,
				this._stringProvider.GetString(
					"Maintenance_GeocodingBatchCanceledFormat",
					result.ProcessedCount.ToString("N0", CultureInfo.CurrentCulture),
					result.TotalCount.ToString("N0", CultureInfo.CurrentCulture))),
			BatchReverseGeocodingStatus.AlreadyInProgress => (
				false,
				true,
				this._stringProvider.GetString("Maintenance_GeocodingBatchAlreadyInProgress")),
			BatchReverseGeocodingStatus.DatabaseUnavailable => (
				false,
				true,
				this._stringProvider.GetString("Maintenance_GeocodingBatchDbUnavailable")),
			_ => (
				false,
				true,
				this._stringProvider.GetString("Maintenance_GeocodingBatchFailed")),
		};

		if (this.DisposeState != DisposeState.NotDisposed) {
			this.NotifyResult(isSuccess, isError, message);
			return;
		}

		if (isSuccess) {
			this.BatchSuccessMessage.Value = message;
		} else if (isError) {
			this.BatchErrorMessage.Value = message;
		} else {
			this.BatchNoticeMessage.Value = message;
		}

		await this.RefreshLocalStateAsync();
		this.UpdateAvailability();
	}

	/// <summary>
	/// 導入済み地理データベース情報を表示プロパティへ反映します。
	/// </summary>
	private void ApplyInstalledInfo(InstalledGeocodingDatabaseInfo? info) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}

		if (info is null) {
			this.HasInstalledDatabase.Value = false;
			this.HasCompatibleDatabase.Value = false;
			this.InstalledStatusText.Value = this._stringProvider.GetString("Maintenance_GeocodingInstalledNone");
			this.IncompatibleWarningMessage.Value = string.Empty;
		} else {
			this.HasInstalledDatabase.Value = true;
			this.HasCompatibleDatabase.Value = info.IsCompatible;
			var packName = string.IsNullOrWhiteSpace(info.PackId) ? this._stringProvider.GetString("Maintenance_GeocodingInstalledUnknownRelease") : this.ResolvePackDisplayName(info.PackId);
			var release = string.IsNullOrWhiteSpace(info.OvertureRelease) ? this._stringProvider.GetString("Maintenance_GeocodingInstalledUnknownRelease") : info.OvertureRelease;
			this.InstalledStatusText.Value = this._stringProvider.GetString(
				"Maintenance_GeocodingInstalledFormat",
				packName,
				release,
				StringUtility.LongToFileSize(info.FileSizeBytes));
			this.IncompatibleWarningMessage.Value = info.IsCompatible
				? string.Empty
				: this._stringProvider.GetString("Maintenance_GeocodingIncompatibleWarning");
		}

		this.RebuildPackItems();
		this.UpdateAvailability();
	}

	/// <summary>
	/// 地理データベースの転送状態を画面表示へ反映します。
	/// </summary>
	private void ApplyTransferState(GeocodingDatabaseTransferStage stage, GeocodingDatabaseProgress progress) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}

		var isTransferring = stage is GeocodingDatabaseTransferStage.FetchingManifest
			or GeocodingDatabaseTransferStage.Downloading
			or GeocodingDatabaseTransferStage.VerifyingDownload
			or GeocodingDatabaseTransferStage.Decompressing
			or GeocodingDatabaseTransferStage.VerifyingDatabase
			or GeocodingDatabaseTransferStage.Installing;

		this.IsTransferring.Value = isTransferring;
		this.IsTransferIndeterminate.Value = stage is GeocodingDatabaseTransferStage.FetchingManifest
			or GeocodingDatabaseTransferStage.VerifyingDownload
			or GeocodingDatabaseTransferStage.VerifyingDatabase
			or GeocodingDatabaseTransferStage.Installing;
		this.TransferProgressPercent.Value = progress.ProgressRatio * 100.0;
		this.TransferStatusText.Value = stage switch {
			GeocodingDatabaseTransferStage.FetchingManifest => this._stringProvider.GetString("Maintenance_GeocodingStage_FetchingManifest"),
			GeocodingDatabaseTransferStage.Downloading => this._stringProvider.GetString(
				"Maintenance_GeocodingStage_DownloadingFormat",
				StringUtility.LongToFileSize(progress.ProcessedBytes),
				StringUtility.LongToFileSize(progress.TotalBytes)),
			GeocodingDatabaseTransferStage.VerifyingDownload => this._stringProvider.GetString("Maintenance_GeocodingStage_VerifyingDownload"),
			GeocodingDatabaseTransferStage.Decompressing => this._stringProvider.GetString(
				"Maintenance_GeocodingStage_DecompressingFormat",
				StringUtility.LongToFileSize(progress.ProcessedBytes),
				StringUtility.LongToFileSize(progress.TotalBytes)),
			GeocodingDatabaseTransferStage.VerifyingDatabase => this._stringProvider.GetString("Maintenance_GeocodingStage_VerifyingDatabase"),
			GeocodingDatabaseTransferStage.Installing => this._stringProvider.GetString("Maintenance_GeocodingStage_Installing"),
			_ => string.Empty,
		};

		this.UpdateAvailability();
	}

	/// <summary>
	/// 一括逆ジオコーディングの実行状態を画面表示へ反映します。
	/// </summary>
	private void ApplyBatchState(bool isRunning, BatchReverseGeocodingProgress progress) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}

		this.IsBatchRunning.Value = isRunning;
		this.BatchProgressPercent.Value = progress.ProgressRatio * 100.0;
		this.BatchProgressText.Value = isRunning
			? this._stringProvider.GetString(
				"Maintenance_GeocodingBatchProgressFormat",
				progress.ProcessedCount.ToString("N0", CultureInfo.CurrentCulture),
				progress.TotalCount.ToString("N0", CultureInfo.CurrentCulture),
				progress.ResolvedCount.ToString("N0", CultureInfo.CurrentCulture),
				progress.NoMatchCount.ToString("N0", CultureInfo.CurrentCulture))
			: string.Empty;

		this.UpdateAvailability();
	}

	/// <summary>
	/// 取得済みマニフェストと導入済み情報からパック一覧表示を再構築します。
	/// </summary>
	private void RebuildPackItems() {
		if (this._manifest is null) {
			this.Packs.Value = [];
			return;
		}

		var installed = this._geocodingDatabaseService.InstalledDatabase.CurrentValue;
		var hasCompatibleInstalled = installed is { IsCompatible: true };
		var items = new List<GeocodingPackItem>(this._manifest.Packs.Count);

		foreach (var pack in this._manifest.Packs) {
			var displayName = this.ResolvePackDisplayName(pack.Id);
			var detailText = this._stringProvider.GetString(
				"Maintenance_GeocodingPackDetailFormat",
				StringUtility.LongToFileSize(pack.DownloadBytes),
				StringUtility.LongToFileSize(pack.UncompressedBytes));

			var isSamePack = hasCompatibleInstalled && string.Equals(installed!.PackId, pack.Id, StringComparison.Ordinal);
			var isSameRelease = isSamePack && string.Equals(installed!.OvertureRelease, this._manifest.OvertureRelease, StringComparison.Ordinal);

			var statusBadgeText = isSamePack
				? this._stringProvider.GetString(isSameRelease ? "Maintenance_GeocodingPackStatus_Installed" : "Maintenance_GeocodingPackStatus_UpdateAvailable")
				: string.Empty;

			string actionButtonText;
			if (isSamePack && !isSameRelease) {
				actionButtonText = this._stringProvider.GetString("Maintenance_GeocodingPackAction_Update");
			} else if (hasCompatibleInstalled && !isSamePack) {
				actionButtonText = this._stringProvider.GetString("Maintenance_GeocodingPackAction_Switch");
			} else {
				actionButtonText = this._stringProvider.GetString("Maintenance_GeocodingPackAction_Download");
			}

			var accessibleName = this._stringProvider.GetString("Maintenance_GeocodingPackActionAccessibleNameFormat", displayName, actionButtonText);
			items.Add(new GeocodingPackItem(pack, displayName, detailText, statusBadgeText, actionButtonText, accessibleName));
		}

		this.Packs.Value = items;
	}

	/// <summary>
	/// 座標件数の表示テキストを更新します。
	/// </summary>
	private void UpdatePositionCountsText() {
		this.PositionCountsText.Value = this._stringProvider.GetString(
			"Maintenance_GeocodingPositionCountsFormat",
			this._totalPositionsCount.ToString("N0", CultureInfo.CurrentCulture),
			this._unacquiredPositionsCount.ToString("N0", CultureInfo.CurrentCulture));
	}

	/// <summary>
	/// 相互排他ルールと導入状態に基づいて各ボタンの有効・無効を更新します。
	/// </summary>
	private void UpdateAvailability() {
		var isIdle = !this.IsCheckingPacks.Value
			&& !this.IsTransferring.Value
			&& !this.IsDeletingDatabase.Value
			&& !this.IsBatchRunning.Value;

		this.CanOperateDatabase.Value = isIdle;
		this.CanCheckPacks.Value = isIdle;
		this.CanDeleteDatabase.Value = this.HasInstalledDatabase.Value && isIdle;
		this.CanRunBatchUnacquired.Value = this.HasCompatibleDatabase.Value && this._unacquiredPositionsCount > 0 && isIdle;
		this.CanRunBatchAll.Value = this.HasCompatibleDatabase.Value && this._totalPositionsCount > 0 && isIdle;
	}

	/// <summary>
	/// パック識別子をローカライズされた表示名へ変換します。
	/// </summary>
	private string ResolvePackDisplayName(string packId) {
		return packId switch {
			"world-standard" => this._stringProvider.GetString("Maintenance_GeocodingPack_Standard"),
			"world-detailed-compact" => this._stringProvider.GetString("Maintenance_GeocodingPack_DetailedCompact"),
			"world-detailed-high" => this._stringProvider.GetString("Maintenance_GeocodingPack_DetailedHigh"),
			_ => packId,
		};
	}

	/// <summary>
	/// 地理データベース操作の失敗理由に対応するメッセージ文字列を取得します。
	/// </summary>
	private string GetDatabaseErrorMessage(GeocodingDatabaseFailureReason reason) {
		var key = reason switch {
			GeocodingDatabaseFailureReason.Network => "Maintenance_GeocodingError_Network",
			GeocodingDatabaseFailureReason.InvalidManifest => "Maintenance_GeocodingError_InvalidManifest",
			GeocodingDatabaseFailureReason.HashMismatch => "Maintenance_GeocodingError_HashMismatch",
			GeocodingDatabaseFailureReason.DecompressionFailed => "Maintenance_GeocodingError_DecompressionFailed",
			GeocodingDatabaseFailureReason.InvalidDatabase => "Maintenance_GeocodingError_InvalidDatabase",
			GeocodingDatabaseFailureReason.DiskFull => "Maintenance_GeocodingError_DiskFull",
			GeocodingDatabaseFailureReason.AccessDenied => "Maintenance_GeocodingError_AccessDenied",
			_ => "Maintenance_GeocodingError_Unknown",
		};
		return this._stringProvider.GetString(key);
	}

	/// <summary>
	/// 画面を閉じたあとの結果を通知バーへ送ります。
	/// </summary>
	private void NotifyResult(bool isSuccess, bool isError, string message) {
		if (isSuccess) {
			this._notificationService.Notify(AppNotification.Success(message));
		} else if (isError) {
			this._notificationService.Notify(AppNotification.Error(message));
		} else {
			this._notificationService.Notify(AppNotification.Info(message));
		}
	}
}