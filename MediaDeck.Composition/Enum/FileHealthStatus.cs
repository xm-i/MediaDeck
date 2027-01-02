namespace MediaDeck.Composition.Enum;

/// <summary>
/// メディアアイテムのファイル読み取り状態を表します。
/// </summary>
public enum FileHealthStatus {
	/// <summary>
	/// 正常に読み取り・登録された状態
	/// </summary>
	Normal = 0,

	/// <summary>
	/// ファイル破損や非対応形式などにより読み取りに失敗した状態
	/// </summary>
	ReadError = 1,

	/// <summary>
	/// クラウドにしかないファイルを、ダウンロードせずに登録した状態。サムネイルやメタデータはまだない
	/// </summary>
	NotRead = 2
}