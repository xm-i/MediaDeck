namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// キー操作で評価やお気に入りを変えた結果として、画面に短い時間だけ出す内容。
/// </summary>
/// <param name="Text">結果（例: <c>★★★（12 件）</c>）。</param>
/// <param name="Note">結果の下に添える補足。ない場合は <c>null</c>。</param>
/// <param name="Announcement">スクリーンリーダーに読み上げさせる文。</param>
public sealed record RateFeedback(string Text, string? Note, string Announcement);