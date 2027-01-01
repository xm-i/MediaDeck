namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 動画の再生が終わったとき、または自動で移った動画を開けなかったときに、ビューアが続けて行うこと。
/// </summary>
public enum VideoEndStep {
	/// <summary>
	/// 何もしない。
	/// </summary>
	None,

	/// <summary>
	/// 全画面表示と、重ねて開いた内部ビューアを閉じる。
	/// </summary>
	Close,

	/// <summary>
	/// 表示中の動画（次の動画に移ったあとなら、その動画）を再生する。
	/// </summary>
	Play,
}