namespace MediaDeck.Composition.Enum;

/// <summary>
/// メディアアイテムをどこで開いたか。値はデータベースに保存されるため、変更しないこと。
/// </summary>
public enum MediaViewSource {
	/// <summary>
	/// 詳細ビューア（全画面表示・スライドショーを含む）。
	/// </summary>
	DetailViewer = 1,

	/// <summary>
	/// 外部のアプリ。
	/// </summary>
	ExternalProgram = 2,

	/// <summary>
	/// LAN 内 Web ビューア。
	/// </summary>
	WebViewer = 3
}