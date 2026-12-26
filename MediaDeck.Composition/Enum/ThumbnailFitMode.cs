namespace MediaDeck.Composition.Enum;

/// <summary>
/// 縦横比が枠と違うサムネイルを、一覧の枠にどう合わせるか。
/// </summary>
public enum ThumbnailFitMode {
	/// <summary>
	/// 長い辺を枠に合わせ、全体を表示する。余った部分は空白になる。
	/// </summary>
	Contain = 0,

	/// <summary>
	/// 短い辺を枠に合わせ、枠いっぱいに表示する。はみ出した部分は切り取られる。
	/// </summary>
	Cover = 1,

	/// <summary>
	/// 縦横比を変えて、枠いっぱいに引き伸ばす。全体が見えるが、縦や横にゆがむ。
	/// </summary>
	Fill = 2,
}