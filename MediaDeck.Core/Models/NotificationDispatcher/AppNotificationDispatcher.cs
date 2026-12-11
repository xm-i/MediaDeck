using MediaDeck.Composition.Objects;

namespace MediaDeck.Core.Models.NotificationDispatcher;

/// <summary>
/// アプリケーション全体の通知を配信するディスパッチャー（UI非依存）
/// </summary>
/// <remarks>
/// 設定・状態ファイルの読み込みはウィンドウ（通知の表示先）が作られる前に行われるため、
/// その時点の通知は購読者がおらず <see cref="Notify"/> だけでは失われます。
/// そこで、最初に <see cref="TakePendingNotifications"/> が呼ばれるまでの通知を保留として保持します。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
public class AppNotificationDispatcher {
	/// <summary>
	/// 保留する通知の上限件数。表示先が現れないまま通知が溜まり続けることを防ぎます。
	/// </summary>
	internal const int MaxPendingNotifications = 50;

	private readonly Lock _pendingLock = new();
	private readonly CompositeDisposable _subscriptions = new();
	private List<AppNotification>? _pendingNotifications = [];

	/// <summary>
	/// <see cref="AppNotificationDispatcher"/> クラスの新しいインスタンスを初期化し、保留通知の収集を開始します。
	/// </summary>
	public AppNotificationDispatcher() {
		// 保留終了後は AddPendingNotification 内で何もしないため、購読はディスパッチャーと同じ寿命で保持する
		this.Notify.Subscribe(this.AddPendingNotification).AddTo(this._subscriptions);
	}

	/// <summary>
	/// 通知を発行するSubject
	/// </summary>
	public Subject<AppNotification> Notify {
		get;
	} = new();

	/// <summary>
	/// 表示先ができる前に発行された通知を取り出し、以降の保留を終了します。
	/// 2 回目以降の呼び出しでは空を返します。
	/// 取りこぼしを防ぐため、呼び出し元は <see cref="Notify"/> を購読してからこのメソッドを呼んでください。
	/// </summary>
	/// <returns>保留されていた通知（発行順）。</returns>
	public IReadOnlyList<AppNotification> TakePendingNotifications() {
		List<AppNotification>? pending;
		lock (this._pendingLock) {
			pending = this._pendingNotifications;
			this._pendingNotifications = null;
		}
		return pending ?? [];
	}

	/// <summary>
	/// 保留中であれば通知を保留リストに追加します。
	/// </summary>
	/// <param name="notification">発行された通知。</param>
	private void AddPendingNotification(AppNotification notification) {
		lock (this._pendingLock) {
			if (this._pendingNotifications is { } pending && pending.Count < MaxPendingNotifications) {
				pending.Add(notification);
			}
		}
	}
}