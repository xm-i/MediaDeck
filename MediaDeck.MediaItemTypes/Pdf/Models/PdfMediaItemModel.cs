using MediaDeck.Composition.Enum;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Pdf.Models;

/// <summary>
/// PDFのメディアアイテムモデル
/// </summary>
public class PdfMediaItemModel(PdfMediaItemOperator fileOperator, PdfMediaItemTypeProvider mediaItemTypeProvider, IServiceProvider scopedServiceProvider) : BaseMediaItemModel(fileOperator, MediaType.Pdf, mediaItemTypeProvider, scopedServiceProvider);