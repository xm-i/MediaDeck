namespace MediaDeck.WebViewer.Security;

/// <summary>
/// ログイン済みの端末のセッション
/// </summary>
/// <param name="Key">セッション ID のハッシュ。端末が送ってきたセッション ID の照合に使う</param>
/// <param name="DeviceName">端末とブラウザーの種類。分からない場合は空文字</param>
/// <param name="LastUsedAt">最後に使った日時</param>
internal sealed record WebViewerSession(string Key, string DeviceName, DateTimeOffset LastUsedAt);