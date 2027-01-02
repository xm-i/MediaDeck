namespace MediaDeck.Core.Services.AnnotationImport;

/// <summary>
/// 取り込めるものがあるファイル。
/// </summary>
/// <param name="File">ファイル</param>
/// <param name="Rate">付けられる評価。ない場合は <c>null</c></param>
/// <param name="Keywords">付けるタグを選ぶキーワード。当てはまるタグのどれかが既に付いているものは含まない</param>
public sealed record AnnotationImportFile(AnnotationTargetFile File, int? Rate, IReadOnlyList<KeywordMatch> Keywords);

/// <summary>
/// 1 つのファイルに取り込むことにした内容。
/// </summary>
/// <param name="MediaItemId">ファイルの ID</param>
/// <param name="Rate">付ける評価。付けない場合は <c>null</c></param>
/// <param name="Tags">付けるタグ</param>
public sealed record AnnotationImportSelection(long MediaItemId, int? Rate, IReadOnlyCollection<AnnotationTag> Tags);

/// <summary>
/// 取り込んだ結果。
/// </summary>
/// <param name="RatedFileCount">評価が付いたファイルの数</param>
/// <param name="TaggedFileCount">タグが付いたファイルの数</param>
public sealed record AnnotationImportResult(int RatedFileCount, int TaggedFileCount);