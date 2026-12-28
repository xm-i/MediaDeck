using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 検索欄に出す候補 1 件
/// </summary>
/// <param name="Condition">選んだときに追加する検索条件</param>
/// <param name="Count">タグが付いたファイルや、フォルダ・アルバムに含まれるファイルの数。数のない種類では <see langword="null"/></param>
/// <param name="IsRecent">最近使った条件として出す候補かどうか</param>
public sealed record SearchConditionSuggestion(ISearchCondition Condition, long? Count, bool IsRecent = false);