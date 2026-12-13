using MediaDeck.Core.Services.DuplicateFileDetector;

namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// 重複ファイル検出画面のグループ一覧に表示する 1 グループ分の項目。
/// </summary>
/// <param name="Group">重複グループ</param>
/// <param name="ThumbnailUri">代表ファイルのサムネイルの URI</param>
public sealed record DuplicateGroupListItem(DuplicateFileGroup Group, string ThumbnailUri);