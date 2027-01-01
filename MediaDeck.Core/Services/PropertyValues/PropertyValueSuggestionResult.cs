namespace MediaDeck.Core.Services.PropertyValues;

/// <summary>
/// プロパティ値サジェスト候補の取得結果を表します。
/// </summary>
/// <param name="Values">候補の値一覧。</param>
/// <param name="IsComplete">該当するすべての値が <paramref name="Values"/> に含まれているかどうか。</param>
public sealed record PropertyValueSuggestionResult(IReadOnlyList<string> Values, bool IsComplete);