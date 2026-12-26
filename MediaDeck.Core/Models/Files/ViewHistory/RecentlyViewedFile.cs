namespace MediaDeck.Core.Models.Files.ViewHistory;

/// <summary>
/// 最近開いたファイル。
/// </summary>
/// <param name="ViewHistoryId">最後に開いた記録の ID。続きを読み込むときの目印になる。</param>
/// <param name="MediaItemId">メディアアイテムの ID。</param>
/// <param name="FilePath">ファイルパス。</param>
/// <param name="ViewedTime">最後に開いた日時。</param>
/// <param name="ThumbnailFileName">サムネイルのファイル名（サムネイルのフォルダからの相対パス）。ない場合は <c>null</c>。</param>
/// <param name="ThumbnailSize">サムネイルのサイズ。</param>
public sealed record RecentlyViewedFile(long ViewHistoryId, long MediaItemId, string FilePath, DateTime ViewedTime, string? ThumbnailFileName, int ThumbnailSize);