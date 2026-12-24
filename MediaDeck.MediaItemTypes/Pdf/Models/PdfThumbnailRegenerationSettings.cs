using MediaDeck.Composition.Objects;

namespace MediaDeck.MediaItemTypes.Pdf.Models;

/// <summary>
/// PDF のサムネイルを作り直すときの設定値です。
/// </summary>
/// <param name="PageNumber">対象ページ番号 (1 始まり)。</param>
public sealed record PdfThumbnailRegenerationSettings(int PageNumber) : ThumbnailRegenerationSettings;