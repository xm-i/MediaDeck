namespace MediaDeck.Composition.Objects;

/// <summary>
/// LAN 内 Web ビューアで閲覧した端末
/// </summary>
/// <param name="Id">端末を区別する ID（MediaDeck を起動している間だけ有効）</param>
/// <param name="Name">端末とブラウザーの種類（iPhone · Safari など）。分からない場合は空文字</param>
/// <param name="Address">端末の IP アドレス。前回の起動までにログインし、まだアクセスしていない端末の場合は空文字</param>
/// <param name="LastAccessedAt">最後にアクセスした日時（通信のたびではなく、一定の間隔で更新する）</param>
/// <param name="CanDisconnect">切断できるかどうか。PIN を必須にしていない場合は、切断してもそのまま見られるため false</param>
public sealed record WebViewerDevice(Guid Id, string Name, string Address, DateTimeOffset LastAccessedAt, bool CanDisconnect);