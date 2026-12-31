namespace MediaDeck.Composition.Interfaces.Tags;

/// <summary>
/// タグが別のタグに統合されたことを表します。
/// </summary>
/// <param name="Source">統合されて消えるタグ</param>
/// <param name="Target">統合先のタグ</param>
public sealed record TagMergedEvent(ITagModel Source, ITagModel Target);