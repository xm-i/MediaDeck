using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.FileChangeMonitor;

namespace MediaDeck.ViewModels;

/// <summary>
/// ナビゲーションメニューのViewModel
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class NavigationMenuViewModel : ViewModelBase {
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// 未処理のファイル変更が存在するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasUnprocessedChanges {
		get;
	}

	/// <summary>
	/// ファイル変更通知ボタンに表示するラベルテキスト
	/// </summary>
	public BindableReactiveProperty<string> SyncNotificationLabel {
		get;
	}

	/// <summary>
	/// ファイル変更通知ボタンのツールチップテキスト
	/// </summary>
	public BindableReactiveProperty<string> SyncNotificationToolTip {
		get;
	}

	/// <summary>
	/// 利用可能なアプリケーション更新が存在するかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasAvailableUpdate {
		get;
	}

	/// <summary>
	/// 更新通知ボタンに表示するラベルテキスト
	/// </summary>
	public BindableReactiveProperty<string> UpdateNotificationLabel {
		get;
	}

	/// <summary>
	/// 更新通知ボタンのツールチップテキスト
	/// </summary>
	public BindableReactiveProperty<string> UpdateNotificationToolTip {
		get;
	}

	/// <summary>
	/// <see cref="NavigationMenuViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="fileChangeMonitorService">ファイル変更監視サービス</param>
	/// <param name="appUpdateService">アプリケーション更新サービス</param>
	/// <param name="environmentConfig">環境設定（スキップしたバージョンの参照に使う）</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public NavigationMenuViewModel(
		FileChangeMonitorService fileChangeMonitorService,
		IAppUpdateService appUpdateService,
		EnvironmentConfigModel environmentConfig,
		IStringProvider stringProvider) {
		this._stringProvider = stringProvider;

		this.HasUnprocessedChanges = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.SyncNotificationLabel = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SyncNotificationToolTip = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.ApplyUnprocessedChanges(fileChangeMonitorService.Tracker.UnprocessedChanges.Count);

		var unprocessedChangesObservable = fileChangeMonitorService.Tracker.UnprocessedChanges.ObserveCountChanged();
		if (SynchronizationContext.Current != null) {
			unprocessedChangesObservable = unprocessedChangesObservable.ObserveOnCurrentSynchronizationContext();
		}

		unprocessedChangesObservable
			.Subscribe(this.ApplyUnprocessedChanges)
			.AddTo(this.CompositeDisposable);

		this.HasAvailableUpdate = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.UpdateNotificationLabel = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.UpdateNotificationToolTip = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.ApplyAvailableUpdate(FilterSkipped(appUpdateService.AvailableUpdate.CurrentValue, environmentConfig.SkippedUpdateVersion.Value));

		// スキップしたバージョンはボタンを出さない（バージョン情報の画面からは開ける）
		var updateObservable = appUpdateService.AvailableUpdate.AsObservable()
			.CombineLatest(environmentConfig.SkippedUpdateVersion.AsObservable(), FilterSkipped);
		if (SynchronizationContext.Current != null) {
			updateObservable = updateObservable.ObserveOnCurrentSynchronizationContext();
		}

		updateObservable
			.Subscribe(this.ApplyAvailableUpdate)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 未処理のファイル変更件数をナビゲーションメニューの通知プロパティへ反映します。
	/// </summary>
	/// <param name="count">未処理のファイル変更件数</param>
	private void ApplyUnprocessedChanges(int count) {
		if (count > 0) {
			this.HasUnprocessedChanges.Value = true;
			this.SyncNotificationLabel.Value = this._stringProvider.GetString("NavMenu_SyncNotificationFormat", count);
			this.SyncNotificationToolTip.Value = this._stringProvider.GetPluralString("NavMenu_SyncNotification_ToolTipFormat", count);
		} else {
			this.HasUnprocessedChanges.Value = false;
			this.SyncNotificationLabel.Value = string.Empty;
			this.SyncNotificationToolTip.Value = string.Empty;
		}
	}

	/// <summary>
	/// 更新情報がスキップしたバージョンのものであれば <c>null</c> に置き換えます。
	/// </summary>
	/// <param name="updateInfo">更新情報</param>
	/// <param name="skippedVersion">スキップしたバージョン</param>
	/// <returns>表示する更新情報</returns>
	private static Composition.Objects.AppUpdateInfo? FilterSkipped(Composition.Objects.AppUpdateInfo? updateInfo, string skippedVersion) {
		return (updateInfo != null) && updateInfo.IsSkippedVersion(skippedVersion) ? null : updateInfo;
	}

	/// <summary>
	/// 更新情報をナビゲーションメニューの通知プロパティへ反映します。
	/// </summary>
	/// <param name="updateInfo">更新情報</param>
	private void ApplyAvailableUpdate(Composition.Objects.AppUpdateInfo? updateInfo) {
		if (updateInfo != null) {
			this.HasAvailableUpdate.Value = true;
			if (string.IsNullOrWhiteSpace(updateInfo.VersionText)) {
				this.UpdateNotificationLabel.Value = this._stringProvider.GetString("NavMenu_UpdateAvailable");
				this.UpdateNotificationToolTip.Value = this._stringProvider.GetString("NavMenu_UpdateNotification_ToolTip");
			} else {
				this.UpdateNotificationLabel.Value = this._stringProvider.GetString("NavMenu_UpdateAvailableFormat", updateInfo.VersionText);
				this.UpdateNotificationToolTip.Value = this._stringProvider.GetString("NavMenu_UpdateNotification_ToolTipFormat", updateInfo.VersionText);
			}
		} else {
			this.HasAvailableUpdate.Value = false;
			this.UpdateNotificationLabel.Value = string.Empty;
			this.UpdateNotificationToolTip.Value = string.Empty;
		}
	}
}