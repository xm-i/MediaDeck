namespace MediaDeck.Composition.Objects;

/// <summary>
/// 通知に付けるボタンの操作
/// </summary>
public enum NotificationAction {
	/// <summary>指定なし（警告・エラーの通知には、ログコンソールを開くボタンが付く）</summary>
	None,

	/// <summary>通知を表示したウィンドウのタブで検索し直す</summary>
	SearchAgain
}