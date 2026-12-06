using System.Threading.Tasks;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.Pdf.Models;
using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.Pdf.ViewModels;

[Inject(InjectServiceLifetime.Transient)]
public class PdfThumbnailPickerViewModel(BaseThumbnailPickerModel thumbnailPickerModel, IPdfDocumentOperator pdfDocumentOperator, ILogger<PdfThumbnailPickerViewModel> logger, IFilePickerService filePickerService, ConfigModel config) : BaseThumbnailPickerViewModel<BaseThumbnailPickerModel>(thumbnailPickerModel, filePickerService, config) {
	private readonly IPdfDocumentOperator _pdfDocumentOperator = pdfDocumentOperator;
	private readonly ILogger<PdfThumbnailPickerViewModel> _logger = logger;

	public BindableReactiveProperty<int> PageNumber {
		get;
	} = new(1);

	public override async Task RecreateThumbnailAsync() {
		if (this.targetFileViewModel is null) {
			return;
		}
		try {
			int? largeSize = this._config.ThumbnailConfig.CreateLargeThumbnail.Value
				? this._config.ThumbnailConfig.LargeThumbnailSize.Value
				: null;
			var result = await this._pdfDocumentOperator.CreateThumbnailsAsync(
				this.targetFileViewModel.FilePath,
				this._config.ThumbnailConfig.ThumbnailSize.Value,
				largeSize,
				this.PageNumber.Value);
			this.CandidateThumbnail.Value = result.Small;
			this.candidateLargeThumbnail = result.Large;
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to recreate pdf thumbnail for file {FilePath} at page {PageNumber}", this.targetFileViewModel.FilePath, this.PageNumber.Value);
			this.CandidateThumbnail.Value = null;
			this.candidateLargeThumbnail = null;
		}
	}
}