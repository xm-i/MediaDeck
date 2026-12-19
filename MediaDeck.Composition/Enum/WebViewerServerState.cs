namespace MediaDeck.Composition.Enum;

/// <summary>
/// LAN 内 Web ビューアのサーバーの稼働状態
/// </summary>
public enum WebViewerServerState {
	/// <summary>
	/// 停止中
	/// </summary>
	Stopped = 0,

	/// <summary>
	/// 開始処理中
	/// </summary>
	Starting = 1,

	/// <summary>
	/// 稼働中
	/// </summary>
	Running = 2,

	/// <summary>
	/// 開始に失敗した
	/// </summary>
	Failed = 3
}