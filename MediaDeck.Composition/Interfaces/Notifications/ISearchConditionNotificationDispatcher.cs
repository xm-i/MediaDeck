using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Composition.Interfaces.Notifications;

/// <summary>
/// 検索条件変更の中央通知ハブ。
/// </summary>
public interface ISearchConditionNotificationDispatcher : IDisposable {
	/// <summary>検索条件の追加リクエスト</summary>
	public Subject<ISearchCondition> AddRequest {
		get;
	}

	/// <summary>検索条件の削除リクエスト</summary>
	public Subject<ISearchCondition> RemoveRequest {
		get;
	}

	/// <summary>検索条件リストの更新リクエスト</summary>
	public Subject<Action<ObservableList<ISearchCondition>>> UpdateRequest {
		get;
	}

	/// <summary>
	/// 検索条件リストの自動書き換えリクエスト。
	/// アルバムのリネームへの追従や、戻る・進むでの復元など、利用者の新しい操作ではない書き換えに使い、戻る・進むの履歴には積まない。
	/// </summary>
	public Subject<Action<ObservableList<ISearchCondition>>> RewriteRequest {
		get;
	}

	/// <summary>検索条件リストの更新通知</summary>
	public Subject<Unit> SearchConditionChanged {
		get;
	}

	/// <summary>ソート条件変更通知</summary>
	public Subject<Unit> SortChanged {
		get;
	}

	/// <summary>グルーピング条件変更通知</summary>
	public Subject<Unit> GroupChanged {
		get;
	}

	/// <summary>フィルター条件変更通知</summary>
	public Subject<Unit> FilterChanged {
		get;
	}

	/// <summary>手動リロードリクエスト（即時発火）</summary>
	public Subject<Unit> ReloadRequested {
		get;
	}

	/// <summary>
	/// ソート・フィルター・検索ワードのすべての変更通知を統合したストリーム。
	/// </summary>
	public Observable<Unit> SearchRequested {
		get;
	}
}