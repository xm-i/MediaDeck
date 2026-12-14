using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// サイドバーの「タグ」タブに並べるタグ 1 件。
/// </summary>
/// <param name="Model">タグ。</param>
/// <param name="TagName">表示するタグ名。</param>
/// <param name="UsageCount">このタグが付いているアイテム数。</param>
public sealed record TagRepositoryItem(ITagModel Model, string TagName, int UsageCount);