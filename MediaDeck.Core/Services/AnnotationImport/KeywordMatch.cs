namespace MediaDeck.Core.Services.AnnotationImport;

/// <summary>
/// ファイルに書かれていたキーワード 1 つと、付けられるタグの対応。
/// </summary>
/// <param name="Name">キーワード</param>
/// <param name="Tags">
/// 付けられるタグ（1 つ以上）。今あるタグに当てはまる場合は、名前が同じタグ、エイリアスが同じタグを作った順、の順に並べたもの。
/// 当てはまるタグがない場合は、新しく作るタグだけ
/// </param>
public sealed record KeywordMatch(string Name, IReadOnlyList<AnnotationTag> Tags);