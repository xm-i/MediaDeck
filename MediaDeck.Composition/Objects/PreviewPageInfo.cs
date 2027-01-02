using MediaDeck.Composition.Tables.Metadata;

namespace MediaDeck.Composition.Objects;

/// <summary>
/// ビューアに表示しているページ（アーカイブ内の画像）の情報。
/// </summary>
/// <param name="FileName">ファイル名。アーカイブの中のフォルダは含みません。</param>
/// <param name="FileSize">展開した後の大きさ（バイト）。</param>
/// <param name="Resolution">表示したときの大きさ。読み取れない場合は <c>null</c>。</param>
/// <param name="Metadata">メタデータ。対応していない形式や壊れた画像で、読み取れない場合は空です。</param>
public sealed record PreviewPageInfo(string FileName, long FileSize, ComparableSize? Resolution, MediaMetadata Metadata);