namespace MediaDeck.Composition.Enum;

/// <summary>
/// 内蔵プレイヤーで動画を最後まで再生したあとの動き。設定ファイルには番号で保存する。
/// </summary>
public enum VideoEndAction {
	/// <summary>
	/// 何もしない。最後のところで止まったままにする。
	/// </summary>
	None = 0,

	/// <summary>
	/// 全画面表示と、重ねて開いた内部ビューアを閉じる。
	/// </summary>
	Close = 1,

	/// <summary>
	/// 同じ動画を繰り返し再生する。
	/// </summary>
	LoopFile = 2,

	/// <summary>
	/// 検索結果の次の動画を再生し、最後まで行ったら先頭に戻る。
	/// </summary>
	LoopSearchResults = 3,
}