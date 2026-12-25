namespace MediaDeck.WebViewer.Media;

/// <summary>
/// ブラウザに返すページの画像
/// </summary>
/// <param name="Content">画像の内容</param>
/// <param name="ContentType">画像の Content-Type</param>
internal sealed record WebViewerPageImage(byte[] Content, string ContentType);