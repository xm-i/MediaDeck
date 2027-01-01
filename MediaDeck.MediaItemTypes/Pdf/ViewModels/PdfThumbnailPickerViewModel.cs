using System.Threading.Tasks;
using MediaDeck.Common.Extensions;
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
	private readonly Random _random;

	/// <summary>
	/// <see cref="PdfThumbnailPickerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="thumbnailPickerModel">サムネイルピッカーモデル。</param>
	/// <param name="pdfDocumentOperator">PDF ドキュメント操作クラス。</param>
	/// <param name="logger">ロガー。</param>
	/// <param name="filePickerService">ファイル選択サービス。</param>
	/// <param name="config">アプリケーション設定モデル。</param>
	/// <param name="random">ページをランダムに選ぶときの乱数（省略時は共有の乱数）。</param>
	public PdfThumbnailPickerViewModel(
		BaseThumbnailPickerModel thumbnailPickerModel,
		IPdfDocumentOperator pdfDocumentOperator,
		ILogger<PdfThumbnailPickerViewModel> logger,
		IFilePickerService filePickerService,
		ConfigModel config,
		Random? random = null)
		: base(thumbnailPickerModel, filePickerService, config) {
		this._pdfDocumentOperator = pdfDocumentOperator;
		this._logger = logger;
		this._random = random ?? Random.Shared;
		this.PageNumber = new BindableReactiveProperty<int>(1).AddTo(this.CompositeDisposable);
		this.PageCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.MaxPageNumber = new BindableReactiveProperty<double>(int.MaxValue).AddTo(this.CompositeDisposable);
		this.HasPageCount = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.RandomThumbnailCommand = this.IsBusy
			.CombineLatest(this.HasPageCount, (isBusy, hasPageCount) => !isBusy && hasPageCount)
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.RandomThumbnailCommand.SubscribeAwait(async (_, _) => await this.RunBusyAsync(this.CreateFromRandomPageAsync), AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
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

	/// <summary>
	/// ページをランダムに選び、そのページから候補サムネイルを作るコマンドを取得します。総ページ数が分からない場合は実行できません。
	/// </summary>
	public ReactiveCommand RandomThumbnailCommand {
		get;
	}

	/// <summary>
	/// 対象の PDF を読み込み、記録済みのサムネイルのページがあればそのページを初期値にします。
	/// </summary>
	/// <param name="fileViewModel">対象メディアアイテムの ViewModel。</param>
	public override async Task LoadAsync(IMediaItemViewModel fileViewModel) {
		await base.LoadAsync(fileViewModel);
		this.PageNumber.Value = GetInitialPageNumber(fileViewModel.FileModel.ThumbnailPage, null);
		try {
			var props = await this._pdfDocumentOperator.GetPdfPropertiesAsync(fileViewModel.FilePath);
			if (props is { PageCount: > 0 }) {
				this.PageCount.Value = props.PageCount;
				this.MaxPageNumber.Value = props.PageCount;
				this.HasPageCount.Value = true;
				this.PageNumber.Value = GetInitialPageNumber(fileViewModel.FileModel.ThumbnailPage, props.PageCount);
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
	public override Task RecreateThumbnailAsync() {
		return this.CreateCandidateAsync(this.PageNumber.Value);
	}

	/// <summary>
	/// ページをランダムに選び、ページ番号の入力欄を合わせて、候補サムネイルを作ります。ほかにページがあれば、入力欄のページは選びません。
	/// </summary>
	private Task CreateFromRandomPageAsync() {
		var pageNumber = this._random.NextOtherIndex(this.PageCount.Value, this.PageNumber.Value - 1) + 1;
		this.PageNumber.Value = pageNumber;
		return this.CreateCandidateAsync(pageNumber);
	}

	/// <summary>
	/// 指定したページから候補サムネイルを作ります。失敗した場合は候補を消して、画面に失敗を表示します。
	/// </summary>
	/// <param name="pageNumber">ページの番号（1 始まり）。作っている間に入力欄が変わっても、記録するページと画像が食い違わないように引数で受け取ります。</param>
	private async Task CreateCandidateAsync(int pageNumber) {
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
				pageNumber);
			this.SetCandidateThumbnails(result.Small, result.Large, thumbnailPage: pageNumber);
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to recreate pdf thumbnail for file {FilePath} at page {PageNumber}", this.targetFileViewModel.FilePath, pageNumber);
			this.SetCandidateThumbnails(null);
			this.HasError.Value = true;
		}
	}

	/// <summary>
	/// ピッカーを開いたときのページ番号を求めます。記録済みのページがあればそのページにし、
	/// 総ページ数が分かっている場合はその範囲に収めます。記録がない場合は 1 ページ目にします。
	/// </summary>
	/// <param name="thumbnailPage">記録済みのサムネイルのページ番号（1 始まり）。ない場合は null。</param>
	/// <param name="pageCount">総ページ数。分からない場合は null。</param>
	/// <returns>ページ番号（1 始まり）。</returns>
	public static int GetInitialPageNumber(int? thumbnailPage, int? pageCount) {
		var page = thumbnailPage is { } p && p >= 1 ? p : 1;
		if (pageCount is { } count && count >= 1) {
			page = Math.Min(page, count);
		}
		return page;
	}
}