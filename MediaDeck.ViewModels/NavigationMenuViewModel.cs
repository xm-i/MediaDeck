using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.FileChangeMonitor;

namespace MediaDeck.ViewModels;

/// <summary>
/// ナビゲーションメニュー（左下アクティビティバーの通知・メニューボタン）の ViewModel。
/// アプリ全体の共有状態のみを参照するためシングルトンとして管理します。
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class NavigationMenuViewModel : ViewModelBase {
	/// <summary>
	/// バッジに数値として表示する最大件数（これを超えると「…」アイコンに切り替えて、下のアイコンが隠れないようにします）。
	/// </summary>
	public const int MaxBadgeValue = 99;

	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// 未処理のファイル変更が存在するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasUnprocessedChanges {
		get;
	}

	/// <summary>
	/// 未処理のファイル変更件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> UnprocessedChangesCount {
		get;
	}

	/// <summary>
	/// ファイル変更通知バッジに渡す値を取得します。
	/// 1〜<see cref="MaxBadgeValue"/> 件はそのまま件数を返し、0 件または <see cref="MaxBadgeValue"/> 件を超える場合は <c>-1</c>（アイコン表示）を返します。
	/// </summary>
	public BindableReactiveProperty<int> SyncNotificationBadgeValue {
		get;
	}

	/// <summary>
	/// ファイル変更通知ボタンに表示するラベル（ツールチップおよび読み上げ名）を取得します。
	/// </summary>
	public BindableReactiveProperty<string> SyncNotificationLabel {
		get;
	}

	/// <summary>
	/// 利用可能なアプリケーション更新が存在するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasAvailableUpdate {
		get;
	}

	/// <summary>
	/// 更新通知ボタンに表示するラベル（ツールチップおよび読み上げ名）を取得します。
	/// </summary>
	public BindableReactiveProperty<string> UpdateNotificationLabel {
		get;
	}

	/// <summary>
	/// <see cref="NavigationMenuViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="fileChangeTracker">未処理のファイル変更を管理するトラッカー。</param>
	/// <param name="appUpdateService">アプリケーション更新サービス。</param>
	/// <param name="environmentConfig">環境設定（スキップしたバージョンの参照に使う）。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public NavigationMenuViewModel(
		FileChangeTracker fileChangeTracker,
		IAppUpdateService appUpdateService,
		EnvironmentConfigModel environmentConfig,
		IStringProvider stringProvider) {
		this._stringProvider = stringProvider;

		this.HasUnprocessedChanges = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.UnprocessedChangesCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.SyncNotificationBadgeValue = new BindableReactiveProperty<int>(-1).AddTo(this.CompositeDisposable);
		this.SyncNotificationLabel = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

		this.ApplyUnprocessedChanges(fileChangeTracker.UnprocessedChanges.Count);

		var unprocessedChangesObservable = fileChangeTracker.UnprocessedChanges.ObserveCountChanged();
		if (SynchronizationContext.Current != null) {
			unprocessedChangesObservable = unprocessedChangesObservable.ObserveOnCurrentSynchronizationContext();
		}

		unprocessedChangesObservable
			.Subscribe(this.ApplyUnprocessedChanges)
			.AddTo(this.CompositeDisposable);

		this.HasAvailableUpdate = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.UpdateNotificationLabel = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);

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
	/// <param name="count">未処理のファイル変更件数。</param>
	private void ApplyUnprocessedChanges(int count) {
		this.UnprocessedChangesCount.Value = count;
		this.SyncNotificationBadgeValue.Value = count is > 0 and <= MaxBadgeValue ? count : -1;
		if (count > 0) {
			this.HasUnprocessedChanges.Value = true;
			this.SyncNotificationLabel.Value = this._stringProvider.GetString("NavMenu_SyncNotificationFormat", count);
		} else {
			this.HasUnprocessedChanges.Value = false;
			this.SyncNotificationLabel.Value = string.Empty;
		}
	}

	/// <summary>
	/// 更新情報がスキップしたバージョンのものであれば <c>null</c> に置き換えます。
	/// </summary>
	/// <param name="updateInfo">更新情報。</param>
	/// <param name="skippedVersion">スキップしたバージョン。</param>
	/// <returns>表示する更新情報。</returns>
	private static Composition.Objects.AppUpdateInfo? FilterSkipped(Composition.Objects.AppUpdateInfo? updateInfo, string skippedVersion) {
		return (updateInfo != null) && updateInfo.IsSkippedVersion(skippedVersion) ? null : updateInfo;
	}

	/// <summary>
	/// 更新情報をナビゲーションメニューの通知プロパティへ反映します。
	/// </summary>
	/// <param name="updateInfo">更新情報。</param>
	private void ApplyAvailableUpdate(Composition.Objects.AppUpdateInfo? updateInfo) {
		if (updateInfo != null) {
			this.HasAvailableUpdate.Value = true;
			if (string.IsNullOrWhiteSpace(updateInfo.VersionText)) {
				this.UpdateNotificationLabel.Value = this._stringProvider.GetString("NavMenu_UpdateAvailable");
			} else {
				this.UpdateNotificationLabel.Value = this._stringProvider.GetString("NavMenu_UpdateAvailableFormat", updateInfo.VersionText);
			}
		} else {
			this.HasAvailableUpdate.Value = false;
			this.UpdateNotificationLabel.Value = string.Empty;
		}
	}
}