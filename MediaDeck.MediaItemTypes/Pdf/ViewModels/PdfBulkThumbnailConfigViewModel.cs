using System.Threading.Tasks;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.Pdf.Models;

namespace MediaDeck.MediaItemTypes.Pdf.ViewModels;

/// <summary>
/// PDF 用の一括サムネイル再生成設定ViewModel。抽出するページ番号を指定可能。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class PdfBulkThumbnailConfigViewModel : BulkThumbnailConfigViewModelBase {
	private readonly IPdfDocumentOperator _pdfDocumentOperator;

	public PdfBulkThumbnailConfigViewModel(IPdfDocumentOperator pdfDocumentOperator, BaseThumbnailPickerModel thumbnailPickerModel, ConfigModel config)
		: base(MediaType.Pdf, thumbnailPickerModel, config) {
		this._pdfDocumentOperator = pdfDocumentOperator;
	}

	/// <summary>
	/// 対象ページ番号 (1 始まり)。
	/// </summary>
	public BindableReactiveProperty<int> PageNumber {
		get;
	} = new(1);

	protected override async Task<ThumbnailGenerationResult?> GenerateThumbnailsAsync(IMediaItemViewModel target) {
		var page = Math.Max(1, this.PageNumber.Value);
		int? largeSize = this._config.ThumbnailConfig.CreateLargeThumbnail.Value
			? this._config.ThumbnailConfig.LargeThumbnailSize.Value
			: null;
		var result = await this._pdfDocumentOperator.CreateThumbnailsAsync(target.FilePath, this._config.ThumbnailConfig.ThumbnailSize.Value, largeSize, page);
		return result with {
			ThumbnailPage = page
		};
	}
}