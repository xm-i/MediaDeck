namespace MediaDeck.Composition.Enum;

/// <summary>
/// クラウドにしかないファイル（OneDrive の「オンラインのみ」など）をスキャンでどう扱うか。設定ファイルには番号で保存する。
/// </summary>
public enum CloudOnlyFileScanMode {
	/// <summary>
	/// ダウンロードせずに、名前・サイズ・日時だけで登録する。
	/// </summary>
	RegisterWithoutDownload = 0,

	/// <summary>
	/// スキャンの対象にしない。
	/// </summary>
	Exclude = 1,

	/// <summary>
	/// ダウンロードして、サムネイルやメタデータも読み込む。
	/// </summary>
	Download = 2,
}