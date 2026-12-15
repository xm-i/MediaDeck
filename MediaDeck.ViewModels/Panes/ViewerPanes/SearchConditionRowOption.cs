using MediaDeck.Core.Models.Files.SearchConditions;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// 左ペインなどから検索条件の適用先を選ぶメニューの 1 項目を表します。
/// </summary>
/// <param name="Target">適用先のターゲット。</param>
/// <param name="Label">メニューに表示するラベル。</param>
public sealed record SearchConditionRowOption(SearchConditionRowTarget Target, string Label);