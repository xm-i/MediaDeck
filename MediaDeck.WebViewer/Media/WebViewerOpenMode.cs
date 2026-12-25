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
	/// 動画としてブラウザの video 要素でそのまま再生する（再生できなかった場合は変換しながら再生する）
	/// </summary>
	Video,

	/// <summary>
	/// ブラウザで再生できない形式の動画を、HLS に変換しながら再生する
	/// </summary>
	Stream,

	/// <summary>
	/// 1 ページずつ画像にして、めくりながら読む
	/// </summary>
	Pages,

	/// <summary>
	/// ブラウザでは表示せず、ダウンロードや外部アプリで開く
	/// </summary>
	File
}