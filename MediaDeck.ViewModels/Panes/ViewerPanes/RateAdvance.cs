namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// キー操作で評価を付けたあとに、次のファイルへ進むかどうか。
/// </summary>
public enum RateAdvance {
	/// <summary>
	/// 今のファイルのままにする。
	/// </summary>
	Stay,

	/// <summary>
	/// 次のファイルへ進む。
	/// </summary>
	Next,

	/// <summary>
	/// 進む設定だが、読み込み済みの最後のファイルのため進めない。
	/// </summary>
	ReachedEnd
}