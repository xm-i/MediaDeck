using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Pdf.Models;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Storage.Streams;

namespace MediaDeck.MediaItemTypes.UI.Pdf.Views;

/// <summary>
/// 詳細ビューアでの PDF プレビュー。
/// 高速送り中は 300px サムネイルだけを表示してファイルを開かず、停止後に文書を開いて 1 ページ目（または指定したページ）を表示領域の大きさで描画します。
/// PageUp / PageDown・マウスホイールでページをめくれ、前後のページを先読みします。
/// </summary>
public sealed partial class PdfDetailViewerPreviewControlView : PdfDetailViewerPreviewControlViewUserControl, IPagedPreview, IDeferredDetailPreview {
	private static readonly TimeSpan ResizeDebounceInterval = TimeSpan.FromMilliseconds(120);
	private static readonly TimeSpan DocumentIdleReleaseDelay = TimeSpan.FromSeconds(15);

	private readonly ILogger<PdfDetailViewerPreviewControlView>? _logger = Ioc.Default.GetService<ILogger<PdfDetailViewerPreviewControlView>>();
	private PdfPageSession? _session;
	private CancellationTokenSource? _loadCts;
	private CancellationTokenSource? _prefetchCts;
	private DispatcherQueueTimer? _resizeDebounceTimer;
	private DispatcherQueueTimer? _idleReleaseTimer;
	private XamlRoot? _attachedXamlRoot;
	private string? _filePath;
	private int _pageCount;
	private int _pageIndex;
	private int _lastPageDelta = 1;
	private int _pendingPageDelta;
	private int? _pendingPageNumber;
	private int _wheelDeltaAccumulator;
	private bool _isLoaded;
	private bool _deferDocumentOpenOnNextViewModelChange;
	private bool _isDocumentOpenDeferred;
	private bool _isOpeningDocument;
	private PdfRenderedPage? _displayedPage;

	/// <summary>
	/// <see cref="PdfDetailViewerPreviewControlView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public PdfDetailViewerPreviewControlView() {
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <inheritdoc/>
	public PastEndTracker PastEnd {
		get;
	} = new();

	/// <inheritdoc/>
	public void ShowStagedPreview(IMediaItemViewModel item) {
		this._deferDocumentOpenOnNextViewModelChange = true;
		try {
			if (ReferenceEquals(this.ViewModel, item)) {
				this.ResetPages(item, startDocumentOpenImmediately: false);
			} else {
				this.ViewModel = item;
			}
		} finally {
			this._deferDocumentOpenOnNextViewModelChange = false;
		}
	}

	/// <inheritdoc/>
	public void PromotePreview() {
		if (!this._isDocumentOpenDeferred) {
			return;
		}
		this._isDocumentOpenDeferred = false;
		if (this.CanStartDocumentLoad()) {
			this.StartDocumentLoad();
		}
	}

	/// <inheritdoc/>
	protected override void OnViewModelChanged(IMediaItemViewModel? oldViewModel, IMediaItemViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this.ResetPages(newViewModel, startDocumentOpenImmediately: !this._deferDocumentOpenOnNextViewModelChange);
	}

	/// <inheritdoc/>
	public bool MovePage(int delta, bool isContinued = false) {
		if (!isContinued) {
			this.PastEnd.BeginOperation();
		}
		if (this._filePath is null) {
			return false;
		}
		if (this._isDocumentOpenDeferred) {
			this._pendingPageDelta += delta;
			this.PromotePreview();
			return true;
		}
		if (this._isOpeningDocument) {
			this._pendingPageDelta += delta;
			return true;
		}
		if (this._session is not { } session) {
			return false;
		}
		if (this.PastEnd.TryTurn(this._pageIndex, delta, this._pageCount)) {
			return true;
		}
		if (this._pageCount <= 1) {
			return false;
		}

		var index = PagedPreviewNavigation.MovePage(this._pageIndex, delta, this._pageCount);
		if (index != this._pageIndex) {
			this._lastPageDelta = delta < 0 ? -1 : 1;
			this._pageIndex = index;
			this.PastEnd.NotifyTurned(index, this._pageCount);
			_ = this.ShowPageAsync(session, index, this.RestartLoading());
		}
		return true;
	}

	/// <inheritdoc/>
	public void TurnByWheel(int wheelDelta) {
		this.PastEnd.NotifyWheel();
		this._wheelDeltaAccumulator += wheelDelta;
		const int notch = 120;
		while (Math.Abs(this._wheelDeltaAccumulator) >= notch) {
			var step = this._wheelDeltaAccumulator > 0 ? -1 : 1;
			this._wheelDeltaAccumulator += step * notch;
			this.MovePage(step, isContinued: true);
		}
	}

	/// <inheritdoc/>
	/// <remarks>PDF はエントリを持たないため、常に false を返します。</remarks>
	public bool ShowEntry(string entryName) {
		return false;
	}

	/// <inheritdoc/>
	public bool ShowPage(int pageNumber) {
		if (this._filePath is null) {
			return false;
		}
		if (this._isDocumentOpenDeferred || this._isOpeningDocument || this._session is not { } session || this._pageCount == 0) {
			// ページ数を読み込み終えてから表示する。それまでのページ送りの指定は、このページの指定で置き換える
			this._pendingPageNumber = pageNumber;
			this._pendingPageDelta = 0;
			this.PromotePreview();
			return true;
		}

		this.PastEnd.Leave();
		var index = PagedPreviewNavigation.ToPageIndex(pageNumber, this._pageCount);
		if (index != this._pageIndex) {
			this._lastPageDelta = index < this._pageIndex ? -1 : 1;
			this._pageIndex = index;
			_ = this.ShowPageAsync(session, index, this.RestartLoading());
		}
		return true;
	}

	/// <summary>
	/// コントロールロード時の初期化処理。保留解除済みの PDF があれば読み込みを開始します。
	/// </summary>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this._isLoaded = true;
		this.AttachXamlRoot();
		if (!this._isDocumentOpenDeferred && this.CanStartDocumentLoad()) {
			this.StartDocumentLoad();
		}
	}

	/// <summary>
	/// コントロールアンロード時の破棄処理。読み込みのキャンセル、セッションおよびタイマーの解放を行います。
	/// </summary>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		// Unloaded は遅れて届くため、すでに表示へ戻っている場合は解除しない（表示中なのに更新されなくなるため）
		if (this.IsLoaded) {
			return;
		}
		this._isLoaded = false;
		this.DetachXamlRoot();
		this.ResetPages(null, startDocumentOpenImmediately: false);
	}

	/// <summary>
	/// ホイール 1 ノッチで 1 ページめくります。下へ回すと次のページです。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Root_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		if (!this._isDocumentOpenDeferred && !this._isOpeningDocument && this._pageCount <= 1) {
			return;
		}
		e.Handled = true;
		this.TurnByWheel(e.GetCurrentPoint(this).Properties.MouseWheelDelta);
	}

	/// <summary>
	/// 表示領域のサイズ変更時に、必要に応じて現在ページの描き直しをスケジュールします。
	/// </summary>
	private void Root_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.ScheduleResizeRerenderCheck();
	}

	/// <summary>
	/// 文書の読み込みを始められる状態（表示中で、読み込み中でなく、まだページ数を読んでいない）かどうかを判定します。
	/// </summary>
	/// <returns>読み込みを始められる場合は <c>true</c>。</returns>
	private bool CanStartDocumentLoad() {
		return this._isLoaded
			&& this._filePath != null
			&& !this._isOpeningDocument
			&& this._pageCount == 0;
	}

	/// <summary>
	/// 表示状態を初期化し、必要に応じて文書の読み込みを開始します。
	/// </summary>
	/// <param name="item">対象のアイテム。null の場合はすべてクリアします。</param>
	/// <param name="startDocumentOpenImmediately">文書の読み込みを即座に開始するかどうか。</param>
	private void ResetPages(IMediaItemViewModel? item, bool startDocumentOpenImmediately) {
		this.StopResizeDebounceTimer();
		this.StopIdleReleaseTimer();
		this.CancelLoading();
		this.DisposeSession();

		this._filePath = item?.FilePath;
		this._pageCount = 0;
		this._pageIndex = 0;
		this._lastPageDelta = 1;
		this._pendingPageDelta = 0;
		this._pendingPageNumber = null;
		this._wheelDeltaAccumulator = 0;
		this.PastEnd.Leave();
		this._isOpeningDocument = false;
		this._isDocumentOpenDeferred = item != null && !startDocumentOpenImmediately;
		this._displayedPage = null;

		this.PageImage.Source = null;
		this.PageImage.Visibility = Visibility.Collapsed;
		this.PageErrorText.Visibility = Visibility.Collapsed;
		this.FallbackThumbnailPreview.Visibility = Visibility.Visible;
		this.FallbackThumbnailPreview.SetItem(item, startStage2Immediately: false);
		this.PageIndicator.Visibility = Visibility.Collapsed;

		if (startDocumentOpenImmediately && this.CanStartDocumentLoad()) {
			this.StartDocumentLoad();
		}
	}

	/// <summary>
	/// セッションを作成し、文書を開いて最初のページの表示を開始します。
	/// </summary>
	private void StartDocumentLoad() {
		if (this._filePath is not { } filePath || this._isOpeningDocument) {
			return;
		}

		this.DisposeSession();
		var session = new PdfPageSession(filePath);
		this._session = session;
		this._isOpeningDocument = true;
		var token = this.RestartLoading();
		_ = this.OpenAndShowInitialPageAsync(session, token);
	}

	/// <summary>
	/// 文書を開いてページ数を取得し、最初に表示するページを描画します。
	/// </summary>
	private async Task OpenAndShowInitialPageAsync(PdfPageSession session, CancellationToken token) {
		try {
			var pageCount = await session.OpenAsync(token);
			if (token.IsCancellationRequested || !ReferenceEquals(this._session, session)) {
				return;
			}

			this._isOpeningDocument = false;
			this._pageCount = pageCount;
			if (pageCount == 0) {
				this.FallbackThumbnailPreview.Promote();
				return;
			}

			var targetIndex = this.TakePendingPageIndex(pageCount);
			this._pageIndex = targetIndex;
			await this.ShowPageAsync(session, targetIndex, token);
		} catch (OperationCanceledException) {
			if (ReferenceEquals(this._session, session)) {
				this._isOpeningDocument = false;
			}
		} catch (Exception ex) {
			if (ReferenceEquals(this._session, session)) {
				this._isOpeningDocument = false;
				// 開けない PDF（パスワード付き・破損など）は代表サムネイル（Stage 2 へ昇格）を表示する
				this.FallbackThumbnailPreview.Promote();
			}
			this._logger?.LogWarning(ex, "Failed to open PDF: {FilePath}", session.FilePath);
		}
	}

	/// <summary>
	/// 読み込み中に受け付けたページの指定とページ送りを、読み込んだページ数に当てはめて最初に表示するページを決めます。
	/// ページの指定があればそのページから、さらにページ送りの指定があればそこから送ったページにします。
	/// 受け付けた指定はここで消します。
	/// </summary>
	/// <param name="pageCount">ページ数。</param>
	/// <returns>最初に表示するページの位置（0 始まり）。</returns>
	private int TakePendingPageIndex(int pageCount) {
		var pageNumber = this._pendingPageNumber;
		var delta = this._pendingPageDelta;
		this._pendingPageNumber = null;
		this._pendingPageDelta = 0;

		var index = pageNumber is { } number ? PagedPreviewNavigation.ToPageIndex(number, pageCount) : 0;
		if (delta != 0) {
			index = PagedPreviewNavigation.MovePage(index, delta, pageCount);
			this._lastPageDelta = delta < 0 ? -1 : 1;
			this.PastEnd.NotifyTurned(index, pageCount);
		} else if (index > 0) {
			this._lastPageDelta = 1;
		}
		return index;
	}

	/// <summary>
	/// 指定されたページを描画して表示し、前後のページの先読みとアイドル解放タイマーを更新します。表示できないページでは、その旨を表示します。
	/// </summary>
	private async Task ShowPageAsync(PdfPageSession session, int index, CancellationToken token) {
		if (this._pageCount == 0) {
			return;
		}
		this.UpdatePageIndicator();
		try {
			var (viewportWidth, viewportHeight) = this.GetViewportPixelSize();
			var page = await session.RenderPageAsync(index, viewportWidth, viewportHeight, token);
			if (!this.IsCurrentPage(session, index, token)) {
				return;
			}
			await this.DisplayPageAsync(session, page, token);
		} catch (OperationCanceledException) {
			// 別のページやファイルに切り替わった
			return;
		} catch (Exception ex) {
			this._logger?.LogWarning(ex, "Failed to render PDF page {Index} of {FilePath}", index, session.FilePath);
			if (this.IsCurrentPage(session, index, token)) {
				this.ShowPageError(index);
			}
		}

		if (this.IsCurrentPage(session, index, token)) {
			this.StartPrefetch(session, index);
			this.ScheduleIdleRelease();
		}
	}

	/// <summary>
	/// 描画を始めたときのページを、今も表示しようとしているかどうかを判定します。
	/// </summary>
	/// <param name="session">描画に使っているセッション。</param>
	/// <param name="index">描画しているページの位置（0 始まり）。</param>
	/// <param name="token">描画のキャンセルトークン。</param>
	/// <returns>別のページやファイルに切り替わっていない場合は <c>true</c>。</returns>
	private bool IsCurrentPage(PdfPageSession session, int index, CancellationToken token) {
		return !token.IsCancellationRequested && ReferenceEquals(this._session, session) && this._pageIndex == index;
	}

	/// <summary>
	/// 前のページの絵を消して、このページを表示できないことを示します。表示中のページを描き直せなかっただけの場合は、今の絵を残します。
	/// </summary>
	/// <param name="index">表示できなかったページの位置（0 始まり）。</param>
	private void ShowPageError(int index) {
		if (this._displayedPage?.Index == index) {
			return;
		}
		this._displayedPage = null;
		this.PageImage.Source = null;
		this.PageImage.Visibility = Visibility.Collapsed;
		this.FallbackThumbnailPreview.Visibility = Visibility.Collapsed;
		this.PageErrorText.Visibility = Visibility.Visible;
	}

	/// <summary>
	/// 描画したページの画像を表示します。
	/// </summary>
	private async Task DisplayPageAsync(PdfPageSession session, PdfRenderedPage page, CancellationToken token) {
		using var stream = new InMemoryRandomAccessStream();
		await stream.WriteAsync(page.Bytes.AsBuffer());
		stream.Seek(0);

		var bitmap = new BitmapImage();
		await bitmap.SetSourceAsync(stream);
		if (!this.IsCurrentPage(session, page.Index, token)) {
			return;
		}

		this.PageImage.Source = bitmap;
		this.PageImage.Visibility = Visibility.Visible;
		this.FallbackThumbnailPreview.Visibility = Visibility.Collapsed;
		this.PageErrorText.Visibility = Visibility.Collapsed;
		this._displayedPage = page;
	}

	/// <summary>
	/// 表示領域の大きさを物理ピクセルで取得します。レイアウト前で大きさが分からない場合は 0 を返します。
	/// </summary>
	/// <returns>表示領域の幅と高さ（物理ピクセル）。</returns>
	private (double Width, double Height) GetViewportPixelSize() {
		var scale = this.XamlRoot?.RasterizationScale ?? 1.0;
		return (this.ActualWidth * scale, this.ActualHeight * scale);
	}

	/// <summary>
	/// 進行方向を優先して前後のページをバックグラウンドで先読みします。
	/// </summary>
	private void StartPrefetch(PdfPageSession session, int currentIndex) {
		this.CancelPrefetch();
		var indices = PagedPreviewNavigation.GetPrefetchPageIndices(currentIndex, this._lastPageDelta, this._pageCount);
		if (indices.Count == 0) {
			return;
		}

		var cts = new CancellationTokenSource();
		this._prefetchCts = cts;
		var (viewportWidth, viewportHeight) = this.GetViewportPixelSize();
		_ = this.RunPrefetchAsync(session, indices, viewportWidth, viewportHeight, cts.Token);
	}

	/// <summary>
	/// 指定したページを順に描画してセッションのキャッシュに入れます。
	/// </summary>
	private async Task RunPrefetchAsync(PdfPageSession session, IReadOnlyList<int> indices, double viewportWidth, double viewportHeight, CancellationToken token) {
		try {
			foreach (var index in indices) {
				if (token.IsCancellationRequested || !ReferenceEquals(this._session, session)) {
					return;
				}
				await session.PrefetchPageAsync(index, viewportWidth, viewportHeight, token);
			}
		} catch (OperationCanceledException) {
			// 先読みキャンセル
		} catch (Exception ex) {
			this._logger?.LogDebug(ex, "Prefetch failed for PDF: {FilePath}", session.FilePath);
		}
	}

	/// <summary>
	/// ウィンドウの拡大や DPI の変化で表示中のページが粗くなる場合、デバウンス後に表示領域の大きさで描き直します。
	/// </summary>
	private void ScheduleResizeRerenderCheck() {
		if (!this._isLoaded || this._session is null || this._displayedPage is not { } current) {
			return;
		}

		var (viewportWidth, viewportHeight) = this.GetViewportPixelSize();
		var (width, height) = PdfRenderSize.FitViewport(current.PageWidth, current.PageHeight, viewportWidth, viewportHeight);
		if (!PdfRenderSize.ShouldRerender(current.PixelWidth, current.PixelHeight, width, height)) {
			return;
		}

		if (this._resizeDebounceTimer is null) {
			this._resizeDebounceTimer = this.DispatcherQueue.CreateTimer();
			this._resizeDebounceTimer.Interval = ResizeDebounceInterval;
			this._resizeDebounceTimer.IsRepeating = false;
			this._resizeDebounceTimer.Tick += this.OnResizeDebounceTimerTick;
		}
		this._resizeDebounceTimer.Stop();
		this._resizeDebounceTimer.Start();
	}

	private void OnResizeDebounceTimerTick(DispatcherQueueTimer sender, object args) {
		if (!this._isLoaded || this._session is not { } session || this._pageIndex < 0 || this._pageIndex >= this._pageCount) {
			return;
		}
		_ = this.ShowPageAsync(session, this._pageIndex, this.RestartLoading());
	}

	private void StopResizeDebounceTimer() {
		this._resizeDebounceTimer?.Stop();
	}

	/// <summary>
	/// 一定時間操作がなければ、描画済みのキャッシュを残したまま文書とファイルを閉じるタイマーを開始します。
	/// </summary>
	private void ScheduleIdleRelease() {
		if (this._session is null || !this._isLoaded || this.DispatcherQueue == null) {
			return;
		}

		if (this._idleReleaseTimer is null) {
			this._idleReleaseTimer = this.DispatcherQueue.CreateTimer();
			this._idleReleaseTimer.Interval = DocumentIdleReleaseDelay;
			this._idleReleaseTimer.IsRepeating = false;
			this._idleReleaseTimer.Tick += this.OnIdleReleaseTimerTick;
		}
		this._idleReleaseTimer.Stop();
		this._idleReleaseTimer.Start();
	}

	private void StopIdleReleaseTimer() {
		this._idleReleaseTimer?.Stop();
	}

	private void OnIdleReleaseTimerTick(DispatcherQueueTimer sender, object args) {
		if (this._session is { } session && !session.TryReleaseDocument()) {
			// 描画中で閉じられなかった場合は、しばらくしてからもう一度試す
			this.ScheduleIdleRelease();
		}
	}

	private void AttachXamlRoot() {
		this.DetachXamlRoot();
		this._attachedXamlRoot = this.XamlRoot;
		this._attachedXamlRoot?.Changed += this.OnXamlRootChanged;
	}

	private void DetachXamlRoot() {
		this._attachedXamlRoot?.Changed -= this.OnXamlRootChanged;
		this._attachedXamlRoot = null;
	}

	private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) {
		this.ScheduleResizeRerenderCheck();
	}

	/// <summary>
	/// 「今のページ / ページ数」の表示を更新します。1 ページしかないときは表示しません。
	/// </summary>
	private void UpdatePageIndicator() {
		if (this._pageCount <= 1) {
			this.PageIndicator.Visibility = Visibility.Collapsed;
			return;
		}
		this.PageIndicatorText.Text = string.Create(CultureInfo.CurrentCulture, $"{this._pageIndex + 1} / {this._pageCount}");
		this.PageIndicator.Visibility = Visibility.Visible;
	}

	/// <summary>
	/// 読み込み中および先読み中の処理を取り消し、新しい取り消し用トークンを返します。
	/// </summary>
	/// <returns>新しいトークン。</returns>
	private CancellationToken RestartLoading() {
		this.CancelLoading();
		var cts = new CancellationTokenSource();
		this._loadCts = cts;
		return cts.Token;
	}

	/// <summary>
	/// 読み込み中および先読み中の処理を取り消します。
	/// </summary>
	private void CancelLoading() {
		this.CancelPrefetch();
		if (this._loadCts is { } cts) {
			this._loadCts = null;
			cts.Cancel();
			cts.Dispose();
		}
	}

	private void CancelPrefetch() {
		if (this._prefetchCts is { } cts) {
			this._prefetchCts = null;
			cts.Cancel();
			cts.Dispose();
		}
	}

	private void DisposeSession() {
		if (this._session is { } session) {
			this._session = null;
			session.Dispose();
		}
	}
}

/// <summary>
/// <see cref="PdfDetailViewerPreviewControlView"/> のジェネリック基底クラス。
/// </summary>
public class PdfDetailViewerPreviewControlViewUserControl : UserControlBase<IMediaItemViewModel>;