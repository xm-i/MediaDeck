using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.Update;

namespace MediaDeck.ViewModels.Help;

/// <summary>
/// 新バージョンの更新通知ウィンドウのViewModel
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class UpdateNotificationWindowViewModel : ViewModelBase {
	private readonly IAppUpdateService _appUpdateService;
	private readonly IStringProvider _stringProvider;
	private readonly EnvironmentConfigModel _environmentConfig;
	private string _releaseUrl = AppUpdateService.FallbackReleasesPageUrl;
	private string _versionText = string.Empty;

	/// <summary>
	/// <see cref="UpdateNotificationWindowViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appUpdateService">アプリケーション更新サービス</param>
	/// <param name="appEnvironmentService">アプリケーション環境サービス</param>
	/// <param name="environmentConfig">環境設定（スキップしたバージョンの保存に使う）</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public UpdateNotificationWindowViewModel(
		IAppUpdateService appUpdateService,
		IAppEnvironmentService appEnvironmentService,
		EnvironmentConfigModel environmentConfig,
		IStringProvider stringProvider) {
		this._appUpdateService = appUpdateService;
		this._stringProvider = stringProvider;
		this._environmentConfig = environmentConfig;

		this.CanAutoUpdate = appUpdateService.IsAutoUpdateSupported;
		this.IsManualDownloadPrimary = !this.CanAutoUpdate;

		var fallbackCurrentVersion = AppUpdateService.FormatVersion(appEnvironmentService.CurrentVersion);
		this.VersionTransitionText = new BindableReactiveProperty<string>(fallbackCurrentVersion).AddTo(this.CompositeDisposable);
		this.ReleaseName = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HasReleaseName = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.PublishedAtText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HasPublishedAt = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ReleaseNotes = new BindableReactiveProperty<string>(stringProvider.GetString("UpdateNotification_NoReleaseNotes")).AddTo(this.CompositeDisposable);
		this.IsInstalling = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsNotInstalling = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.IsDownloading = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsApplyingUpdate = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.DownloadProgress = new BindableReactiveProperty<double>(0).AddTo(this.CompositeDisposable);
		this.InstallStatusText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HasErrorMessage = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.HasStatusSection = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IsRestartPending = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CanStartUpdate = new BindableReactiveProperty<bool>(this.CanAutoUpdate).AddTo(this.CompositeDisposable);
		this.HasVersionText = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this.ApplyInstallState(appUpdateService.InstallState.CurrentValue, appUpdateService.DownloadProgress.CurrentValue);

		this.OpenReleasePageCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.OpenReleasePageCommand
			.Subscribe(_ => ShellUtility.ShellExecute(this._releaseUrl))
			.AddTo(this.CompositeDisposable);

		this.CloseCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.CloseCommand
			.Subscribe(_ => this.Close())
			.AddTo(this.CompositeDisposable);

		this.UpdateAndRestartCommand = this.CanStartUpdate
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.UpdateAndRestartCommand
			.SubscribeAwait(async (_, ct) => {
				// ウィンドウを閉じても更新は続ける（中断は「キャンセル」ボタンだけで行う）。
				// 閉じたあとはナビゲーションの更新通知ボタンから開き直して進捗を確認できる。
				await this._appUpdateService.DownloadAndApplyUpdateAsync(CancellationToken.None).WaitAsync(ct);
			}, AwaitOperation.Sequential)
			.AddTo(this.CompositeDisposable);

		this.SkipVersionCommand = this.HasVersionText
			.CombineLatest(this.IsNotInstalling, (hasVersion, notInstalling) => hasVersion && notInstalling)
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.SkipVersionCommand
			.Subscribe(_ => {
				this._environmentConfig.SkippedUpdateVersion.Value = this._versionText;
				this.Close();
			})
			.AddTo(this.CompositeDisposable);

		this.CancelUpdateCommand = this.IsDownloading
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.CancelUpdateCommand
			.Subscribe(_ => this._appUpdateService.CancelInstall())
			.AddTo(this.CompositeDisposable);

		this.ApplyUpdateInfo(appUpdateService.AvailableUpdate.CurrentValue);

		var updateObservable = appUpdateService.AvailableUpdate.AsObservable();
		if (SynchronizationContext.Current != null) {
			updateObservable = updateObservable.ObserveOnCurrentSynchronizationContext();
		}

		updateObservable
			.Subscribe(this.ApplyUpdateInfo)
			.AddTo(this.CompositeDisposable);

		var installStatusObservable = Observable.CombineLatest(
			appUpdateService.InstallState.AsObservable(),
			appUpdateService.DownloadProgress.AsObservable(),
			(state, progress) => (state, progress));
		if (SynchronizationContext.Current != null) {
			installStatusObservable = installStatusObservable.ObserveOnCurrentSynchronizationContext();
		}

		installStatusObservable
			.Subscribe(x => this.ApplyInstallState(x.state, x.progress))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// アプリ内での自動更新（ダウンロード・適用・再起動）が利用可能かどうかを取得します。
	/// </summary>
	public bool CanAutoUpdate {
		get;
	}

	/// <summary>
	/// 手動ダウンロードボタンをプライマリアクションとして表示するかどうかを取得します。
	/// </summary>
	public bool IsManualDownloadPrimary {
		get;
	}

	/// <summary>
	/// バージョン移行の表示テキスト（例: v1.1.0 → v1.2.0）
	/// </summary>
	public BindableReactiveProperty<string> VersionTransitionText {
		get;
	}

	/// <summary>
	/// リリース名
	/// </summary>
	public BindableReactiveProperty<string> ReleaseName {
		get;
	}

	/// <summary>
	/// リリース名が表示可能かどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasReleaseName {
		get;
	}

	/// <summary>
	/// 公開日時の表示テキスト
	/// </summary>
	public BindableReactiveProperty<string> PublishedAtText {
		get;
	}

	/// <summary>
	/// 公開日時が表示可能かどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasPublishedAt {
		get;
	}

	/// <summary>
	/// リリースノート本文
	/// </summary>
	public BindableReactiveProperty<string> ReleaseNotes {
		get;
	}

	/// <summary>
	/// 更新ダウンロードまたは適用を実行中かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsInstalling {
		get;
	}

	/// <summary>
	/// 更新ダウンロードまたは適用を実行中ではないかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsNotInstalling {
		get;
	}

	/// <summary>
	/// 更新パッケージをダウンロード中かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsDownloading {
		get;
	}

	/// <summary>
	/// 更新を適用して再起動中かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsApplyingUpdate {
		get;
	}

	/// <summary>
	/// ダウンロード進捗率（0〜100）
	/// </summary>
	public BindableReactiveProperty<double> DownloadProgress {
		get;
	}

	/// <summary>
	/// インストール状態の表示テキスト
	/// </summary>
	public BindableReactiveProperty<string> InstallStatusText {
		get;
	}

	/// <summary>
	/// エラーメッセージを表示するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasErrorMessage {
		get;
	}

	/// <summary>
	/// 進捗またはエラー表示セクションを表示するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasStatusSection {
		get;
	}

	/// <summary>
	/// エラーメッセージ本文
	/// </summary>
	public BindableReactiveProperty<string> ErrorMessage {
		get;
	}

	/// <summary>
	/// 更新の適用を終えて再起動を待っているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsRestartPending {
		get;
	}

	/// <summary>
	/// 更新を開始できるかどうか（自動更新に対応し、実行中でも再起動待ちでもない）
	/// </summary>
	public BindableReactiveProperty<bool> CanStartUpdate {
		get;
	}

	/// <summary>
	/// リリースページをブラウザで開くコマンド
	/// </summary>
	public ReactiveCommand OpenReleasePageCommand {
		get;
	}

	/// <summary>
	/// ウィンドウを閉じるコマンド
	/// </summary>
	public ReactiveCommand CloseCommand {
		get;
	}

	/// <summary>
	/// 更新をダウンロードして再起動するコマンド
	/// </summary>
	public ReactiveCommand UpdateAndRestartCommand {
		get;
	}

	/// <summary>
	/// 更新先のバージョンが分かっているかどうか（スキップはバージョンが分かるときだけできる）
	/// </summary>
	public BindableReactiveProperty<bool> HasVersionText {
		get;
	}

	/// <summary>
	/// このバージョンをスキップし、自動の通知とタイトルバーのボタンを出さないようにしてウィンドウを閉じるコマンド
	/// </summary>
	public ReactiveCommand SkipVersionCommand {
		get;
	}

	/// <summary>
	/// ダウンロード中の更新をキャンセルするコマンド
	/// </summary>
	public ReactiveCommand CancelUpdateCommand {
		get;
	}

	/// <summary>
	/// 更新インストールの進行状態をViewModelのプロパティへ反映します。
	/// </summary>
	/// <param name="state">更新インストール状態</param>
	/// <param name="progress">ダウンロード進捗率（0〜100）</param>
	private void ApplyInstallState(AppUpdateInstallState state, int progress) {
		this.DownloadProgress.Value = progress;

		switch (state) {
			case AppUpdateInstallState.Downloading:
				this.IsInstalling.Value = true;
				this.IsNotInstalling.Value = false;
				this.IsDownloading.Value = true;
				this.IsApplyingUpdate.Value = false;
				this.HasErrorMessage.Value = false;
				this.ErrorMessage.Value = string.Empty;
				this.InstallStatusText.Value = this._stringProvider.GetString("UpdateNotification_Status_DownloadingFormat", progress);
				break;
			case AppUpdateInstallState.Applying:
				this.IsInstalling.Value = true;
				this.IsNotInstalling.Value = false;
				this.IsDownloading.Value = false;
				this.IsApplyingUpdate.Value = true;
				this.HasErrorMessage.Value = false;
				this.ErrorMessage.Value = string.Empty;
				this.InstallStatusText.Value = this._stringProvider.GetString("UpdateNotification_Status_Applying");
				break;
			case AppUpdateInstallState.RestartPending:
				this.IsInstalling.Value = false;
				this.IsNotInstalling.Value = true;
				this.IsDownloading.Value = false;
				this.IsApplyingUpdate.Value = false;
				this.HasErrorMessage.Value = false;
				this.ErrorMessage.Value = string.Empty;
				this.InstallStatusText.Value = this._stringProvider.GetString("UpdateNotification_Status_RestartPending");
				break;
			case AppUpdateInstallState.Failed:
				this.IsInstalling.Value = false;
				this.IsNotInstalling.Value = true;
				this.IsDownloading.Value = false;
				this.IsApplyingUpdate.Value = false;
				this.HasErrorMessage.Value = true;
				this.ErrorMessage.Value = this._stringProvider.GetString(GetFailureMessageKey(this._appUpdateService.FailureReason.CurrentValue));
				this.InstallStatusText.Value = string.Empty;
				break;
			case AppUpdateInstallState.Idle:
			default:
				this.IsInstalling.Value = false;
				this.IsNotInstalling.Value = true;
				this.IsDownloading.Value = false;
				this.IsApplyingUpdate.Value = false;
				this.HasErrorMessage.Value = false;
				this.ErrorMessage.Value = string.Empty;
				this.InstallStatusText.Value = string.Empty;
				break;
		}

		this.IsRestartPending.Value = state == AppUpdateInstallState.RestartPending;
		this.CanStartUpdate.Value = this.CanAutoUpdate && this.IsNotInstalling.Value && !this.IsRestartPending.Value;
		this.HasStatusSection.Value = this.IsInstalling.Value || this.HasErrorMessage.Value || this.IsRestartPending.Value;
	}

	/// <summary>
	/// 失敗の理由に応じたエラーメッセージのリソースキーを取得します。
	/// </summary>
	/// <param name="reason">失敗の理由</param>
	/// <returns>エラーメッセージのリソースキー</returns>
	private static string GetFailureMessageKey(AppUpdateFailureReason reason) {
		return reason switch {
			AppUpdateFailureReason.Network => "UpdateNotification_Status_FailedNetwork",
			AppUpdateFailureReason.InstallLocationNotWritable => "UpdateNotification_Status_FailedNotWritable",
			AppUpdateFailureReason.DiskFull => "UpdateNotification_Status_FailedDiskFull",
			_ => "UpdateNotification_Status_Failed",
		};
	}

	/// <summary>
	/// 取得された更新情報をViewModelのプロパティへ反映します。
	/// </summary>
	/// <param name="updateInfo">適用する更新情報</param>
	private void ApplyUpdateInfo(AppUpdateInfo? updateInfo) {
		if (updateInfo == null) {
			return;
		}

		this._releaseUrl = updateInfo.HtmlUrl;
		this._versionText = updateInfo.VersionText;
		this.HasVersionText.Value = !string.IsNullOrWhiteSpace(updateInfo.VersionText);
		this.VersionTransitionText.Value = string.IsNullOrWhiteSpace(updateInfo.VersionText)
			? this._stringProvider.GetString("UpdateNotification_VersionTransitionUnknownLatestFormat", updateInfo.CurrentVersionText)
			: this._stringProvider.GetString(
				"UpdateNotification_VersionTransitionFormat",
				updateInfo.CurrentVersionText,
				updateInfo.VersionText);
		this.ReleaseName.Value = updateInfo.ReleaseName;
		this.HasReleaseName.Value = !string.IsNullOrWhiteSpace(updateInfo.ReleaseName);

		if (updateInfo.PublishedAt.HasValue) {
			var dateText = updateInfo.PublishedAt.Value.ToLocalTime().ToString("d", CultureInfo.CurrentCulture);
			this.PublishedAtText.Value = this._stringProvider.GetString("UpdateNotification_PublishedAtFormat", dateText);
			this.HasPublishedAt.Value = true;
		} else {
			this.PublishedAtText.Value = string.Empty;
			this.HasPublishedAt.Value = false;
		}

		this.ReleaseNotes.Value = string.IsNullOrWhiteSpace(updateInfo.ReleaseNotes)
			? this._stringProvider.GetString("UpdateNotification_NoReleaseNotes")
			: ReleaseNotesFormatter.ToDisplayText(updateInfo.ReleaseNotes);
	}
}