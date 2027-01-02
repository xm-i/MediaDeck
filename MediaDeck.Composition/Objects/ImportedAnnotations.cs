using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.Composition.Objects;

/// <summary>
/// ファイルに書かれた評価とキーワードを取り込んで、データベースに保存した内容。
/// </summary>
/// <param name="Rates">評価が付いたファイルの ID と、付いた評価</param>
/// <param name="Tags">タグが付いたファイルの ID と、新しく付いたタグ</param>
public sealed record ImportedAnnotations(IReadOnlyDictionary<long, int> Rates, IReadOnlyDictionary<long, IReadOnlyList<ITagModel>> Tags);