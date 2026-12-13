namespace MediaDeck.ViewModels.Tools;

/// <summary>
/// 重複グループ内で、あるファイルのどの項目を強調するかを表します。
/// </summary>
/// <param name="IsRateBest">評価がグループ内で最も高い</param>
/// <param name="IsTagCountBest">タグ数がグループ内で最も多い</param>
/// <param name="IsUsageCountBest">使用回数がグループ内で最も多い</param>
/// <param name="IsOldestModified">更新日時がグループ内で最も古い</param>
public readonly record struct DuplicateFileHighlight(bool IsRateBest, bool IsTagCountBest, bool IsUsageCountBest, bool IsOldestModified);