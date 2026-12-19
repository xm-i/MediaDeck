namespace MediaDeck.WebViewer.Media;

/// <summary>
/// Web ビューアでファイルを開く方法
/// </summary>
internal enum WebViewerOpenMode {
	/// <summary>
	/// 画像としてブラウザに表示する（ブラウザが対応していない形式は JPEG に変換して返す）
	/// </summary>
	Image,

	/// <summary>
	/// 動画としてブラウザの video 要素でそのまま再生する
	/// </summary>
	Video,

	/// <summary>
	/// ブラウザでは表示せず、ダウンロードや外部アプリで開く
	/// </summary>
	File
}