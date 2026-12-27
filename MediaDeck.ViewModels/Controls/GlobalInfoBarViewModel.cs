using System.Collections.Concurrent;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.ViewModels.Controls;

/// <summary>
/// アプリケーション全体の通知を InfoBar で表示するための ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class GlobalInfoBarViewModel : ViewModelBase {
	private readonly ConcurrentQueue<InfoBarNotification> _notificationQueue = new();
	private readonly SerialDisposable _autoCloseTimer = new();
	private readonly IStringProvider _stringProvider;
	private readonly Guid? _windowId;
	private InfoBarNotification? _currentNotification;

	/// <summary>
	/// InfoBar が開いているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsOpen {
		get;
	}

	/// <summary>
	/// 表示中の通知タイトル
	/// </summary>
	public BindableReactiveProperty<string?> Title {
		get;
	}

	/// <summary>
	/// 表示中の通知メッセージ
	/// </summary>
	public BindableReactiveProperty<string> Message {
		get;
	}

	/// <summary>
	/// 表示中の通知の重要度
	/// </summary>
	public BindableReactiveProperty<NotificationSeverity> Severity {
		get;
	}

	/// <summary>
	/// 表示中の通知に操作のボタンを出すかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasActionButton {
		get;
	}

	/// <summary>
	/// 操作のボタンの文言
	/// </summary>
	public BindableReactiveProperty<string> ActionButtonText {
		get;
	}

	/// <summary>
	/// 操作のボタンのツールチップ。出さない場合は <c>null</c>
	/// </summary>
	public BindableReactiveProperty<string?> ActionButtonToolTip {
		get;
	}

	/// <summary>
	/// 操作のボタンが、検索し直すボタンかどうか。<c>false</c> の場合は、ログコンソールを開くボタン
	/// </summary>
	public BindableReactiveProperty<bool> IsSearchAgainAction {
		get;
	}

	/// <summary>
	/// 通知を閉じて、このウィンドウのタブで検索し直すコマンド
	/// </summary>
	public ReactiveCommand SearchAgainCommand {
		get;
	}

	/// <summary>
	/// InfoBar が閉じられたときのコマンド
	/// </summary>
	public ReactiveCommand ClosedCommand {
		get;
	}

	/// <summary>
	/// GlobalInfoBarViewModel の新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dispatcher">アプリケーション通知ディスパッチャー</param>
	/// <param name="windowStateProvider">ウィンドウ状態プロバイダー</param>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	public GlobalInfoBarViewModel(AppNotificationDispatcher dispatcher, WindowStateProvider windowStateProvider, IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this._windowId = windowStateProvider.State?.WindowId;

		this.IsOpen = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.Title = new BindableReactiveProperty<string?>().AddTo(this.CompositeDisposable);
		this.Message = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.Severity = new BindableReactiveProperty<NotificationSeverity>(NotificationSeverity.Informational).AddTo(this.CompositeDisposable);
		this.HasActionButton = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ActionButtonText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.ActionButtonToolTip = new BindableReactiveProperty<string?>().AddTo(this.CompositeDisposable);
		this.IsSearchAgainAction = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this._autoCloseTimer.AddTo(this.CompositeDisposable);

		this.ClosedCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ClosedCommand.Subscribe(_ => this.OnClosed()).AddTo(this.CompositeDisposable);

		this.SearchAgainCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.SearchAgainCommand.Subscribe(_ => this.IsOpen.Value = false).AddTo(this.CompositeDisposable);

		var notifyObservable = dispatcher.Notify.AsObservable();
		if (SynchronizationContext.Current != null) {
			notifyObservable = notifyObservable.ObserveOnCurrentSynchronizationContext();
		}

		notifyObservable
			.Where(this.IsTargetedToThisWindow)
			.Subscribe(appNotification => {
				var infoBarNotification = InfoBarNotification.FromAppNotification(appNotification);
				this.EnqueueNotification(infoBarNotification);
			})
			.AddTo(this.CompositeDisposable);

		// 設定・状態ファイルの破損通知など、ウィンドウができる前に発行された通知を表示する。
		// 取りこぼしを防ぐため、購読を開始した後に取り出す（最初に作られたウィンドウだけが受け取る）
		foreach (var pending in dispatcher.TakePendingNotifications().Where(this.IsTargetedToThisWindow)) {
			this.EnqueueNotification(InfoBarNotification.FromAppNotification(pending));
		}
	}

	/// <summary>
	/// 通知の原因をログで確認できる重要度（警告・エラー）かどうかを判定します。
	/// </summary>
	/// <param name="severity">通知の重要度</param>
	/// <returns>警告・エラーであれば <c>true</c></returns>
	internal static bool IsLogRelevant(NotificationSeverity severity) {
		return severity is NotificationSeverity.Warning or NotificationSeverity.Error;
	}

	/// <summary>
	/// 通知がこのウィンドウで表示すべきものかどうかを判定します。
	/// </summary>
	/// <param name="appNotification">判定する通知</param>
	/// <returns>ブロードキャスト通知、または自身のウィンドウ宛ての通知であれば <c>true</c>。</returns>
	private bool IsTargetedToThisWindow(AppNotification appNotification) {
		// ブロードキャスト通知なら表示
		if (appNotification.TargetWindowId == null) {
			return true;
		}

		// 自身の Window への通知なら表示
		return this._windowId != null && appNotification.TargetWindowId == this._windowId;
	}

	/// <summary>
	/// 通知をキューに追加し、表示処理を開始します。
	/// 操作のボタンが付いた通知は、同じものが表示中か表示待ちであれば、1 回の操作で足りるため加えません。
	/// </summary>
	/// <param name="notification">表示する通知</param>
	public void EnqueueNotification(InfoBarNotification notification) {
		if (notification.Action != NotificationAction.None && this.IsShownOrQueued(notification)) {
			return;
		}
		this._notificationQueue.Enqueue(notification);
		this.ShowNextNotification();
	}

	/// <summary>
	/// 同じ内容の通知が、表示中か表示待ちかどうかを判定します。
	/// </summary>
	/// <param name="notification">判定する通知</param>
	/// <returns>表示中か表示待ちの場合は <c>true</c>。ボタンを押すなどして閉じ始めたものは含みません。</returns>
	private bool IsShownOrQueued(InfoBarNotification notification) {
		return (this.IsOpen.Value && notification == this._currentNotification) || this._notificationQueue.Contains(notification);
	}

	/// <summary>
	/// 通知に付ける操作のボタンを切り替えます。
	/// </summary>
	/// <param name="notification">表示する通知</param>
	private void UpdateActionButton(InfoBarNotification notification) {
		var isSearchAgain = notification.Action == NotificationAction.SearchAgain;
		this.IsSearchAgainAction.Value = isSearchAgain;
		this.ActionButtonText.Value = this._stringProvider.GetString(isSearchAgain ? "GlobalInfoBar_SearchAgain" : "GlobalInfoBar_ShowLog");
		this.ActionButtonToolTip.Value = isSearchAgain ? this._stringProvider.GetString("GlobalInfoBar_SearchAgain_ToolTip") : null;
		this.HasActionButton.Value = isSearchAgain || IsLogRelevant(notification.Severity);
	}

	/// <summary>
	/// キューから次の通知を取り出して表示します。
	/// </summary>
	private void ShowNextNotification() {
		if (this._currentNotification is not null) {
			return;
		}

		if (!this._notificationQueue.TryDequeue(out var notification)) {
			return;
		}

		this._currentNotification = notification;
		this._autoCloseTimer.Disposable = null;

		this.Title.Value = notification.Title;
		this.Message.Value = notification.Message;
		this.Severity.Value = notification.Severity;
		this.UpdateActionButton(notification);
		this.IsOpen.Value = true;

		if (notification.AutoCloseMilliseconds > 0) {
			var timerObservable = Observable.Timer(TimeSpan.FromMilliseconds(notification.AutoCloseMilliseconds));
			if (SynchronizationContext.Current != null) {
				timerObservable = timerObservable.ObserveOnCurrentSynchronizationContext();
			}

			this._autoCloseTimer.Disposable = timerObservable.Subscribe(_ => {
				this.IsOpen.Value = false;
			});
		}
	}

	/// <summary>
	/// InfoBar が閉じられたときの処理。次の通知の表示を開始します。
	/// </summary>
	public void OnClosed() {
		this._autoCloseTimer.Disposable = null;
		this._currentNotification = null;
		this.ShowNextNotification();
	}
}