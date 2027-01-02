using MediaDeck.Composition.Objects;

namespace MediaDeck.Core.Services.AnnotationImport;

/// <summary>
/// ファイルに書かれた評価とキーワードを調べた結果。
/// </summary>
/// <param name="Files">取り込めるものがあったファイル</param>
/// <param name="ScannedCount">調べたファイルの数</param>
/// <param name="FailedCount">ファイルがない・開けないなどで、読めなかったファイルの数</param>
public sealed record AnnotationScanResult(IReadOnlyList<ScannedAnnotations> Files, int ScannedCount, int FailedCount);

/// <summary>
/// 1 つのファイルから取り込めるもの。
/// </summary>
/// <param name="File">ファイル</param>
/// <param name="Rate">取り込む評価（1〜5）。書かれていない場合と、既に評価を付けている場合は <c>null</c></param>
/// <param name="Keywords">書かれているキーワード</param>
/// <param name="TagIds">既に付いているタグの ID</param>
public sealed record ScannedAnnotations(AnnotationTargetFile File, int? Rate, IReadOnlyList<KeywordPath> Keywords, IReadOnlySet<int> TagIds);

/// <summary>
/// 取り込みの対象のファイル。
/// </summary>
/// <param name="MediaItemId">ファイルの ID</param>
/// <param name="FilePath">ファイルのパス</param>
/// <param name="ThumbnailFileName">サムネイルのファイル名（サムネイルのフォルダからの相対パス）。ない場合は <c>null</c></param>
/// <param name="ThumbnailSize">サムネイルの大きさ</param>
public sealed record AnnotationTargetFile(long MediaItemId, string FilePath, string? ThumbnailFileName, int ThumbnailSize);

/// <summary>
/// 調べている途中の進み具合。
/// </summary>
/// <param name="ScannedCount">調べ終わったファイルの数</param>
/// <param name="TotalCount">調べるファイルの数</param>
public readonly record struct AnnotationScanProgress(int ScannedCount, int TotalCount);