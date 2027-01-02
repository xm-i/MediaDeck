using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.ViewModels.Dialogs;
using MediaDeck.ViewModels.Panes.DetailPanes;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

/// <summary>
/// ビューアの右に出す、表示中のページ（アーカイブ内のファイル）の情報の ViewModel。
/// サイドバーを開いている間だけ情報を読み取り、ページをめくると、そのページの情報に入れ替えます。
/// </summary>
/// <remarks>開いているかどうかは保存しないため、アプリを起動したときは閉じています。</remarks>
[Inject(InjectServiceLifetime.Transient)]
public class PreviewPageInfoViewModel : ViewModelBase, IMetadataItemActions {
	/// <summary>
	/// 読み取りに時間がかかるときに、読み取り中の表示を出すまでの時間。すぐに終わるときに、表示がちらつかないようにする。
	/// </summary>
	private static readonly TimeSpan LoadingIndicatorDelay = TimeSpan.FromMilliseconds(300);

	private readonly IStringProvider _stringProvider;
	private readonly IClipboardService _clipboardService;
	private readonly ILogger<PreviewPageInfoViewModel> _logger;
	private readonly ReactiveProperty<IPreviewPage?> _page = new(null);
	private readonly ReactiveProperty<bool> _isReading = new(false);

	/// <summary>
	/// <see cref="PreviewPageInfoViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="clipboardService">クリップボード操作サービス。</param>
	/// <param name="logger">ロガー。</param>
	public PreviewPageInfoViewModel(IStringProvider stringProvider, IClipboardService clipboardService, ILogger<PreviewPageInfoViewModel> logger) {
		this._stringProvider = stringProvider;
		this._clipboardService = clipboardService;
		this._logger = logger;
		this._page.AddTo(this.CompositeDisposable);
		this._isReading.AddTo(this.CompositeDisposable);
		this.IsAvailable.AddTo(this.CompositeDisposable);
		this.IsOpen.AddTo(this.CompositeDisposable);
		this.Content.AddTo(this.CompositeDisposable);
		this.HasError.AddTo(this.CompositeDisposable);
		this.IsVisible = this.IsAvailable
			.CombineLatest(this.IsOpen, (isAvailable, isOpen) => isAvailable && isOpen)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsLoading = this._isReading
			.Select(isReading => isReading
				? Observable.Timer(LoadingIndicatorDelay).Select(_ => true)
				: Observable.Return(false))
			.Switch()
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsContentVisible = this.Content
			.CombineLatest(this.IsLoading, (content, isLoading) => content is not null && !isLoading)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this._page
			.CombineLatest(this.IsVisible, (page, isVisible) => isVisible ? page : null)
			.DistinctUntilChanged()
			.SubscribeAwait(async (page, ct) => await this.ReadAsync(page, ct), AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 表示中のファイルが、ページの情報を出せる種類（アーカイブ）かどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsAvailable {
		get;
	} = new(false);

	/// <summary>
	/// 利用者がサイドバーを開いているかどうか。ページの情報を出せない種類のファイルへ移っても変わらず、アーカイブに戻ると再び表示します。
	/// </summary>
	public BindableReactiveProperty<bool> IsOpen {
		get;
	} = new(false);

	/// <summary>
	/// サイドバーを表示しているかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsVisible {
		get;
	}

	/// <summary>
	/// 読み取ったページの情報。次のページの情報を読み取り終えるまでは、前のページの内容のままです。読み取れなかった場合と、表示していない場合は <c>null</c>。
	/// </summary>
	public BindableReactiveProperty<PreviewPageInfoContent?> Content {
		get;
	} = new(null);

	/// <summary>
	/// <see cref="Content"/> を表示するかどうか。読み取りに時間がかかっている間は、前のページの内容を今のページのものと見間違えないように隠します。
	/// </summary>
	public BindableReactiveProperty<bool> IsContentVisible {
		get;
	}

	/// <summary>
	/// 読み取りに時間がかかっていることを示すかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsLoading {
		get;
	}

	/// <summary>
	/// ページの情報を読み取れなかったかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> HasError {
		get;
	} = new(false);

	/// <summary>
	/// 表示中のページを伝えます。サイドバーを表示していれば、そのページの情報を読み取ります。
	/// </summary>
	/// <param name="page">表示中のページ。まだ表示していない場合は <c>null</c>。</param>
	public void SetPage(IPreviewPage? page) {
		// タブを閉じると、ViewModel を破棄したあとに、画面から表示を終えた通知が届くことがある
		if (this.DisposeState == DisposeState.NotDisposed) {
			this._page.Value = page;
		}
	}

	/// <inheritdoc />
	public void CopyMetadata(MetadataDetailItem item) {
		ArgumentNullException.ThrowIfNull(item);
		this._clipboardService.SetText(item.Value);
	}

	/// <inheritdoc />
	public MetadataValueDialogViewModel CreateMetadataValueDialogViewModel(MetadataDetailItem item) {
		ArgumentNullException.ThrowIfNull(item);
		return new MetadataValueDialogViewModel(item.Key, item.Value, this._clipboardService, this._stringProvider);
	}

	/// <summary>
	/// ページの情報を読み取って表示します。
	/// </summary>
	/// <param name="page">対象のページ。<c>null</c> の場合は、表示している情報を消します。</param>
	/// <param name="cancellationToken">別のページに移ったときと、サイドバーを閉じたときに取り消されるトークン。</param>
	/// <returns>読み取りが終わるまでのタスク。</returns>
	private async Task ReadAsync(IPreviewPage? page, CancellationToken cancellationToken) {
		if (page is null) {
			this.Show(null, hasError: false);
			return;
		}
		// 続けてめくったときも、読み取りを始めてからの時間で表示を決めるため、いったん終わったことにする
		this._isReading.Value = false;
		this._isReading.Value = true;
		try {
			var info = await page.ReadInfoAsync(cancellationToken);
			if (!cancellationToken.IsCancellationRequested) {
				this.Show(this.CreateContent(info), hasError: false);
			}
		} catch (Exception ex) {
			// 取り消されたあとは、次のページの表示を変えないように何もしない
			if (!cancellationToken.IsCancellationRequested) {
				this._logger.LogWarning(ex, "Failed to read page info");
				this.Show(null, hasError: true);
			}
		}
	}

	/// <summary>
	/// 読み取りの結果を表示します。
	/// </summary>
	/// <param name="content">ページの情報。ない場合は <c>null</c>。</param>
	/// <param name="hasError">読み取れなかったかどうか。</param>
	private void Show(PreviewPageInfoContent? content, bool hasError) {
		this._isReading.Value = false;
		this.HasError.Value = hasError;
		this.Content.Value = content;
	}

	/// <summary>
	/// 読み取った情報から、サイドバーに並べる内容を作ります。値のない項目は含めません。
	/// </summary>
	/// <param name="info">読み取った情報。</param>
	/// <returns>並べる内容。</returns>
	private PreviewPageInfoContent CreateContent(PreviewPageInfo info) {
		var properties = new List<MetadataDetailItem> {
			this.CreatePropertyItem("DisplayItem_FileName", info.FileName)
		};
		if (info.Resolution is { } resolution) {
			properties.Add(this.CreatePropertyItem("Details_Property_Resolution", resolution.ToString()));
		}
		properties.Add(this.CreatePropertyItem("Details_Property_FileSize", FileSizeText.Format(info.FileSize)));
		// アーカイブ内のファイルは検索の対象ではないため、値で検索するボタンは出さない
		return new PreviewPageInfoContent(properties, [.. info.Metadata.Entries.Select(x => new MetadataDetailItem(x.Key, x.Value, canSearch: false))]);
	}

	/// <summary>
	/// メタデータ以外の 1 項目を作ります。
	/// </summary>
	/// <param name="nameKey">項目名のリソースキー。</param>
	/// <param name="value">値。</param>
	/// <returns>項目。</returns>
	private MetadataDetailItem CreatePropertyItem(string nameKey, string value) {
		return new MetadataDetailItem(this._stringProvider.GetString(nameKey), value, canSearch: false);
	}
}