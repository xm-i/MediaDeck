using System.Threading.Tasks;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.Pdf.Models;
using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.Pdf.ViewModels;

/// <summary>
/// PDF メディアアイテムのサムネイルピッカー ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class PdfThumbnailPickerViewModel : BaseThumbnailPickerViewModel<BaseThumbnailPickerModel> {
	private readonly IPdfDocumentOperator _pdfDocumentOperator;
	private readonly ILogger<PdfThumbnailPickerViewModel> _logger;

	/// <summary>
	/// <see cref="PdfThumbnailPickerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="thumbnailPickerModel">サムネイルピッカーモデル。</param>
	/// <param name="pdfDocumentOperator">PDF ドキュメント操作クラス。</param>
	/// <param name="logger">ロガー。</param>
	/// <param name="filePickerService">ファイル選択サービス。</param>
	/// <param name="config">アプリケーション設定モデル。</param>
	public PdfThumbnailPickerViewModel(
		BaseThumbnailPickerModel thumbnailPickerModel,
		IPdfDocumentOperator pdfDocumentOperator,
		ILogger<PdfThumbnailPickerViewModel> logger,
		IFilePickerService filePickerService,
		ConfigModel config)
		: base(thumbnailPickerModel, filePickerService, config) {
		this._pdfDocumentOperator = pdfDocumentOperator;
		this._logger = logger;
		this.PageNumber = new BindableReactiveProperty<int>(1).AddTo(this.CompositeDisposable);
		this.PageCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.MaxPageNumber = new BindableReactiveProperty<double>(int.MaxValue).AddTo(this.CompositeDisposable);
		this.HasPageCount = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 抽出対象のページ番号（1 始まり）を取得します。
	/// </summary>
	public BindableReactiveProperty<int> PageNumber {
		get;
	}

	/// <summary>
	/// PDF の総ページ数を取得します。取得できない場合は 0 です。
	/// </summary>
	public BindableReactiveProperty<int> PageCount {
		get;
	}

	/// <summary>
	/// ページ番号入力の最大値を取得します。
	/// </summary>
	public BindableReactiveProperty<double> MaxPageNumber {
		get;
	}

	/// <summary>
	/// 総ページ数が取得できたかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasPageCount {
		get;
	}

	/// <inheritdoc />
	public override async Task LoadAsync(IMediaItemViewModel fileViewModel) {
		await base.LoadAsync(fileViewModel);
		this.PageNumber.Value = 1;
		try {
			var props = await this._pdfDocumentOperator.GetPdfPropertiesAsync(fileViewModel.FilePath);
			if (props is { PageCount: > 0 }) {
				this.PageCount.Value = props.PageCount;
				this.MaxPageNumber.Value = props.PageCount;
				this.HasPageCount.Value = true;
			} else {
				this.PageCount.Value = 0;
				this.MaxPageNumber.Value = int.MaxValue;
				this.HasPageCount.Value = false;
			}
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "Failed to get PDF properties for file {FilePath}", fileViewModel.FilePath);
			this.PageCount.Value = 0;
			this.MaxPageNumber.Value = int.MaxValue;
			this.HasPageCount.Value = false;
		}
	}

	/// <inheritdoc />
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
			this.SetCandidateThumbnails(result.Small, result.Large);
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to recreate pdf thumbnail for file {FilePath} at page {PageNumber}", this.targetFileViewModel.FilePath, this.PageNumber.Value);
			this.SetCandidateThumbnails(null);
			this.HasError.Value = true;
		}
	}
}