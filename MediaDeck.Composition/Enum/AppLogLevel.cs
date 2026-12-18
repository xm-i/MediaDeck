namespace MediaDeck.Composition.Enum;

/// <summary>
/// アプリ内ログバッファで扱うログレベル。値が大きいほど重要度が高い。
/// </summary>
public enum AppLogLevel {
	/// <summary>
	/// 詳細なトレース
	/// </summary>
	Verbose = 0,

	/// <summary>
	/// デバッグ用の情報
	/// </summary>
	Debug = 1,

	/// <summary>
	/// 通常の動作情報
	/// </summary>
	Information = 2,

	/// <summary>
	/// 警告
	/// </summary>
	Warning = 3,

	/// <summary>
	/// エラー
	/// </summary>
	Error = 4,

	/// <summary>
	/// 致命的なエラー
	/// </summary>
	Fatal = 5
}