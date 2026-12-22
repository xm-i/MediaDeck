using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.Pdf.Models;

namespace MediaDeck.MediaItemTypes.Pdf.ViewModels;

/// <summary>
/// PDFのメディアアイテムViewModel
/// </summary>
public class PdfMediaItemViewModel(IStringProvider stringProvider) : BaseMediaItemViewModel(MediaType.Pdf) {
	private readonly IStringProvider _stringProvider = stringProvider;

	public int? FileCount {
		get;
		private set;
	}

	private BindableReactiveProperty<string>? _fileCountText;

	/// <summary>
	/// PDF のページ数表示テキスト
	/// </summary>
	public BindableReactiveProperty<string> FileCountText {
		get {
			return this._fileCountText ?? throw new InvalidOperationException($"{this.GetType().Name} is not initialized.");
		}
	}

	public override void Initialize(IMediaItemModel fileModel) {
		if (fileModel is PdfMediaItemModel pdfModel) {
			this.FileCount = pdfModel.FileCount;
		}
		this._fileCountText = new BindableReactiveProperty<string>(this.FormatFileCountText())
			.AddTo(this.CompositeDisposable);
		base.Initialize(fileModel);
	}

	/// <inheritdoc />
	protected override void OnModelChanged() {
		base.OnModelChanged();
		if (this.FileModel is PdfMediaItemModel pdfModel) {
			this.FileCount = pdfModel.FileCount;
			if (!this.FileCountText.IsCompletedOrDisposed) {
				this.FileCountText.Value = this.FormatFileCountText();
			}
		}
	}

	private string FormatFileCountText() {
		return this.FileCount is { } c ? this._stringProvider.GetPluralString("Pdf_PagesCountFormat", c) : string.Empty;
	}
}