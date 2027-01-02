namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// 詳細ペインのメタデータ一覧に表示する 1 項目。
/// </summary>
/// <param name="Key">メタデータキー。</param>
/// <param name="Value">メタデータ値。</param>
/// <param name="CanSearch">この値で一致検索できるかどうか。</param>
public sealed record MetadataDetailItem(string Key, string Value, bool CanSearch);