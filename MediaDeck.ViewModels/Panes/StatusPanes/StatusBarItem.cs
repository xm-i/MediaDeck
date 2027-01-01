using MediaDeck.Core.Models.DisplayItems;

namespace MediaDeck.ViewModels.Panes.StatusPanes;

/// <summary>
/// ステータスバーに並べる、選択中のファイルの情報 1 つ分。
/// </summary>
/// <param name="ItemId">項目の ID。アイコンの種類を決めるのに使う</param>
/// <param name="Content">表示する内容</param>
/// <param name="ToolTip">ツールチップ（出さない場合は <see langword="null"/>）</param>
/// <param name="IsPrimary">目立たせるかどうか（ファイル名と、選択中の件数）</param>
/// <param name="CanShrink">幅が足りないときに縮めてよいかどうか</param>
public sealed record StatusBarItem(string ItemId, MediaCardItemText Content, string? ToolTip, bool IsPrimary, bool CanShrink);