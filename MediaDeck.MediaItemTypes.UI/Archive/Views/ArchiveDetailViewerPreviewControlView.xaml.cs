using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.MediaItemTypes.Archive;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.UI.Base.Controls;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace MediaDeck.MediaItemTypes.UI.Archive.Views;

/// <summary>
/// 詳細ビューアでのアーカイブのプレビュー。
/// 高速送り中は 300px サムネイルのみ表示してファイルを開かず、停止後に 1 回のアーカイブオープンでページ一覧と 1 ページ目を読み出します。
/// 表示領域サイズへの縮小デコード・前後ページの先読みキャッシュ・閲覧中リーダーの一時保持によりページめくりを高速化します。
/// </summary>
public sealed partial class ArchiveDetailViewerPreviewControlView : ArchiveDetailViewerPreviewControlViewUserControl, IPagedPreview, IPageInfoPreview, IDeferredDetailPreview {
	private static readonly TimeSpan ResizeDebounceInterval = TimeSpan.FromMilliseconds(120);
	private static readonly TimeSpan ReaderIdleReleaseDelay = TimeSpan.FromSeconds(15);

	private readonly ArchivePageReader? _pageReader = Ioc.Default.GetService<ArchivePageReader>();
	private readonly ILogger<ArchiveDetailViewerPreviewControlView>? _logger = Ioc.Default.GetService<ILogger<ArchiveDetailViewerPreviewControlView>>();
	private readonly SerialDisposable _fileReleaseRegistration = new();
	private ArchivePageSession? _session;
	private CancellationTokenSource? _loadCts;
	private CancellationTokenSource? _prefetchCts;
	private DispatcherQueueTimer? _resizeDebounceTimer;
	private DispatcherQueueTimer? _idleReleaseTimer;
	private XamlRoot? _attachedXamlRoot;
	private IReadOnlyList<string> _pages = [];
	private string? _filePath;
	private int _pageIndex;
	private int _lastPageDelta = 1;
	private int _pendingPageDelta;
	private string? _pendingEntry;
	private int _wheelDeltaAccumulator;
	private bool _isLoaded;
	private bool _deferArchiveOpenOnNextViewModelChange;
	private bool _isArchiveOpenDeferred;
	private bool _isOpeningArchive;
	private DetailImageDecodePlan? _appliedPagePlan;
	private int _currentPagePixelWidth;
	private int _currentPagePixelHeight;
	private int? _displayedPageIndex;

	/// <summary>
	/// <see cref="ArchiveDetailViewerPreviewControlView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ArchiveDetailViewerPreviewControlView() {
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <inheritdoc/>
	public event EventHandler? CurrentPageChanged;

	/// <inheritdoc/>
	public PastEndTracker PastEnd {
		get;
	} = new();

	/// <inheritdoc/>
	public IPreviewPage? CurrentPage {
		get;
		private set {
			if (Equals(field, value)) {
				return;
			}
			field = value;
			this.CurrentPageChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <inheritdoc/>
	public void ShowStagedPreview(IMediaItemViewModel item) {
		this._deferArchiveOpenOnNextViewModelChange = true;
		try {
			if (ReferenceEquals(this.ViewModel, item)) {
				this.ApplyViewModel(item, startArchiveOpenImmediately: false);
			} else {
				this.ViewModel = item;
			}
		} finally {
			this._deferArchiveOpenOnNextViewModelChange = false;
		}
	}

	/// <inheritdoc/>
	public void PromotePreview() {
		if (!this._isArchiveOpenDeferred) {
			return;
		}
		this._isArchiveOpenDeferred = false;
		if (this._isLoaded
			&& this._filePath != null
			&& this._pageReader != null
			&& !this._isOpeningArchive
			&& this._pages.Count == 0) {
			this.StartArchiveLoad();
		}
	}

	/// <inheritdoc/>
	protected override void OnViewModelChanged(IMediaItemViewModel? oldViewModel, IMediaItemViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this.ApplyViewModel(newViewModel, startArchiveOpenImmediately: !this._deferArchiveOpenOnNextViewModelChange);
	}

	/// <inheritdoc/>
	public bool MovePage(int delta, bool isContinued = false) {
		if (!isContinued) {
			this.PastEnd.BeginOperation();
		}
		if (this._filePath is null) {
			return false;
		}
		if (this._isArchiveOpenDeferred) {
			this._pendingPageDelta += delta;
			this.PromotePreview();
			return true;
		}
		if (this._isOpeningArchive) {
			this._pendingPageDelta += delta;
			return true;
		}
		if (this._session is not { } session) {
			return false;
		}
		if (this.PastEnd.TryTurn(this._pageIndex, delta, this._pages.Count)) {
			return true;
		}
		if (this._pages.Count <= 1) {
			return false;
		}

		var index = ArchivePageReader.MovePage(this._pageIndex, delta, this._pages.Count);
		if (index != this._pageIndex) {
			this._lastPageDelta = delta < 0 ? -1 : 1;
			this._pageIndex = index;
			this.PastEnd.NotifyTurned(index, this._pages.Count);
			_ = this.ShowPageAsync(session, index, null, this.RestartLoading());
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
	public bool ShowEntry(string entryName) {
		ArgumentNullException.ThrowIfNull(entryName);
		if (this._filePath is null) {
			return false;
		}
		if (this._isArchiveOpenDeferred || this._isOpeningArchive || this._session is not { } session || this._pages.Count == 0) {
			// ページの一覧を読み込み終えてから表示する。それまでのページ送りの指定は、このエントリの指定で置き換える
			this._pendingEntry = entryName;
			this._pendingPageDelta = 0;
			this.PromotePreview();
			return true;
		}

		this.PastEnd.Leave();
		var index = ArchiveMediaItemTypeProvider.FindEntryPage(this._pages, entryName) - 1;
		if (index != this._pageIndex) {
			this._lastPageDelta = index < this._pageIndex ? -1 : 1;
			this._pageIndex = index;
			_ = this.ShowPageAsync(session, index, null, this.RestartLoading());
		}
		return true;
	}

	/// <summary>
	/// コントロールロード時の初期化処理。保留解除済みのアーカイブがあれば読み込みを開始します。
	/// </summary>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this._isLoaded = true;
		this.AttachXamlRoot();
		if (!this._isArchiveOpenDeferred
			&& this._filePath != null
			&& this._pageReader != null
			&& !this._isOpeningArchive
			&& this._pages.Count == 0) {
			this.StartArchiveLoad();
		}
	}

	/// <summary>
	/// コントロールアンロード時の破棄処理。読み込みキャンセル・セッションおよびタイマーの解放を行います。
	/// </summary>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		// Unloaded は遅れて届くため、すでに表示へ戻っている場合は解除しない（表示中なのに更新されなくなるため）
		if (this.IsLoaded) {
			return;
		}
		this._isLoaded = false;
		this.DetachXamlRoot();
		this.ResetPages(null, startArchiveOpenImmediately: false);
	}

	/// <summary>
	/// ホイール 1 ノッチで 1 ページめくります。下へ回すと次のページです。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Root_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		if (!this._isArchiveOpenDeferred && !this._isOpeningArchive && this._pages.Count <= 1) {
			return;
		}
		e.Handled = true;
		this.TurnByWheel(e.GetCurrentPoint(this).Properties.MouseWheelDelta);
	}

	/// <summary>
	/// 表示領域のサイズ変更時に、必要に応じて現在ページの再デコードをスケジュールします。
	/// </summary>
	private void Root_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.ScheduleResizeUpgradeCheck();
	}

	/// <summary>
	/// 対象アイテムを適用し、代表サムネイルの即時表示と必要に応じてアーカイブ展開の開始を行います。
	/// </summary>
	/// <param name="item">表示対象のメディアアイテム ViewModel。</param>
	/// <param name="startArchiveOpenImmediately">アーカイブの展開を即座に開始するかどうか。</param>
	private void ApplyViewModel(IMediaItemViewModel? item, bool startArchiveOpenImmediately) {
		this.ResetPages(item, startArchiveOpenImmediately);
	}

	/// <summary>
	/// 表示状態を初期化し、必要に応じてアーカイブの段階的読み込みを設定します。
	/// </summary>
	/// <param name="item">対象のアイテム。null の場合はすべてクリアします。</param>
	/// <param name="startArchiveOpenImmediately">アーカイブ展開を即座に開始するかどうか。</param>
	private void ResetPages(IMediaItemViewModel? item, bool startArchiveOpenImmediately) {
		this.StopResizeDebounceTimer();
		this.StopReaderIdleReleaseTimer();
		this.CancelLoading();
		this.DisposeSession();

		this._filePath = item?.FilePath;
		this._pages = [];
		this._pageIndex = 0;
		this._lastPageDelta = 1;
		this._pendingPageDelta = 0;
		this._pendingEntry = null;
		this._wheelDeltaAccumulator = 0;
		this.PastEnd.Leave();
		this._isOpeningArchive = false;
		this._isArchiveOpenDeferred = item != null && !startArchiveOpenImmediately;
		this._appliedPagePlan = null;
		this._currentPagePixelWidth = 0;
		this._currentPagePixelHeight = 0;
		this._displayedPageIndex = null;
		this.CurrentPage = null;

		this.PageImage.Source = null;
		this.PageImage.Visibility = Visibility.Collapsed;
		this.PageErrorText.Visibility = Visibility.Collapsed;
		this.FallbackThumbnailPreview.Visibility = Visibility.Visible;
		this.FallbackThumbnailPreview.SetItem(item, startStage2Immediately: false);
		this.PageIndicator.Visibility = Visibility.Collapsed;

		if (startArchiveOpenImmediately && this._isLoaded && this._filePath != null && this._pageReader != null) {
			this.StartArchiveLoad();
		}
	}

	/// <summary>
	/// アーカイブセッションを作成し、1 回のオープンでページ一覧と 1 ページ目の読み込みを開始します。
	/// </summary>
	private void StartArchiveLoad() {
		if (this._filePath is not { } filePath || this._pageReader is null || this._isOpeningArchive) {
			return;
		}

		this.DisposeSession();
		var session = this._pageReader.CreateSession(filePath);
		this._session = session;
		// 7z などを開いている間はファイルの名前の変更や移動ができないため、その前に閉じる
		this._fileReleaseRegistration.Disposable = Ioc.Default.GetService<IOpenFileReleaseService>()?.Register(filePaths => {
			if (filePaths.Contains(session.FilePath)) {
				session.ReleaseReader();
			}
		});
		this._isOpeningArchive = true;
		var token = this.RestartLoading();
		_ = this.OpenAndShowInitialPageAsync(session, token);
	}

	/// <summary>
	/// 1 回のアーカイブオープンでページ一覧と 1 ページ目を取得して表示します。
	/// </summary>
	private async Task OpenAndShowInitialPageAsync(ArchivePageSession session, CancellationToken token) {
		try {
			var result = await session.OpenAndReadFirstPageAsync(token);
			if (token.IsCancellationRequested || !ReferenceEquals(this._session, session)) {
				return;
			}

			this._isOpeningArchive = false;
			this._pages = result.Pages;

			if (result.Pages.Count == 0) {
				this.FallbackThumbnailPreview.Promote();
				return;
			}

			var targetIndex = this.TakePendingPageIndex(result.Pages);
			this._pageIndex = targetIndex;
			await this.ShowPageAsync(session, targetIndex, targetIndex == 0 ? result.FirstPageBytes : null, token);
		} catch (OperationCanceledException) {
			if (ReferenceEquals(this._session, session)) {
				this._isOpeningArchive = false;
			}
		} catch (Exception ex) {
			if (ReferenceEquals(this._session, session)) {
				this._isOpeningArchive = false;
				// 開けないアーカイブは代表サムネイル（Stage 2 へ昇格）を表示する
				this.FallbackThumbnailPreview.Promote();
			}
			this._logger?.LogWarning(ex, "Failed to read archive pages: {FilePath}", session.FilePath);
		}
	}

	/// <summary>
	/// 読み込み中に受け付けたエントリの指定とページ送りを、読み込んだページの一覧に当てはめて最初に表示するページを決めます。
	/// エントリの指定があればそのページから、さらにページ送りの指定があればそこから送ったページにします。
	/// 受け付けた指定はここで消します。
	/// </summary>
	/// <param name="pages">読み込んだページ（画像エントリ）の一覧。</param>
	/// <returns>最初に表示するページの位置（0 始まり）。</returns>
	private int TakePendingPageIndex(IReadOnlyList<string> pages) {
		var entry = this._pendingEntry;
		var delta = this._pendingPageDelta;
		this._pendingEntry = null;
		this._pendingPageDelta = 0;

		var index = entry is null ? 0 : ArchiveMediaItemTypeProvider.FindEntryPage(pages, entry) - 1;
		if (delta != 0) {
			index = ArchivePageReader.MovePage(index, delta, pages.Count);
			this._lastPageDelta = delta < 0 ? -1 : 1;
			this.PastEnd.NotifyTurned(index, pages.Count);
		} else if (index > 0) {
			this._lastPageDelta = 1;
		}
		return index;
	}

	/// <summary>
	/// 指定されたページを読み込んで表示し、隣接ページの先読みとアイドル解放タイマーを更新します。表示できないページでは、その旨を表示します。
	/// </summary>
	/// <param name="session">ページを読むセッション。</param>
	/// <param name="index">表示するページの位置（0 始まり）。</param>
	/// <param name="loadedBytes">読み込み済みのページの内容。まだ読んでいない場合は null。</param>
	/// <param name="token">キャンセルトークン。</param>
	private async Task ShowPageAsync(ArchivePageSession session, int index, byte[]? loadedBytes, CancellationToken token) {
		if (this._pages.Count == 0) {
			return;
		}
		this.UpdatePageIndicator();
		try {
			var bytes = loadedBytes ?? await session.ReadPageAsync(index, token);
			if (!this.IsCurrentPage(session, index, token)) {
				return;
			}
			// 表示用に変換する前に知らせて、変換を待たずに、読み込んだ内容から情報を読み取れるようにする
			this.CurrentPage = new ArchivePage(session, index);
			await this.DisplayPageAsync(session, index, bytes, token);
		} catch (OperationCanceledException) {
			// 別のページやファイルに切り替わった
			return;
		} catch (Exception ex) {
			this._logger?.LogWarning(ex, "Failed to show archive page {Index} of {FilePath}", index, session.FilePath);
			if (this.IsCurrentPage(session, index, token)) {
				this.CurrentPage = new ArchivePage(session, index);
				this.ShowPageError(index);
			}
		}

		if (this.IsCurrentPage(session, index, token)) {
			this.StartPrefetch(session, index);
			this.ScheduleReaderIdleRelease();
		}
	}

	/// <summary>
	/// 読み込みを始めたときのページを、今も表示しようとしているかどうかを判定します。
	/// </summary>
	/// <param name="session">読み込みに使っているセッション。</param>
	/// <param name="index">読み込んでいるページの位置（0 始まり）。</param>
	/// <param name="token">読み込みのキャンセルトークン。</param>
	/// <returns>別のページやファイルに切り替わっていない場合は <c>true</c>。</returns>
	private bool IsCurrentPage(ArchivePageSession session, int index, CancellationToken token) {
		return !token.IsCancellationRequested && ReferenceEquals(this._session, session) && this._pageIndex == index;
	}

	/// <summary>
	/// 前のページの絵を消して、このページを表示できないことを示します。表示中のページを描き直せなかっただけの場合は、今の絵を残します。
	/// </summary>
	/// <param name="index">表示できなかったページの位置（0 始まり）。</param>
	private void ShowPageError(int index) {
		if (this._displayedPageIndex == index) {
			return;
		}
		this._displayedPageIndex = null;
		this._appliedPagePlan = null;
		this.PageImage.Source = null;
		this.PageImage.Visibility = Visibility.Collapsed;
		this.FallbackThumbnailPreview.Visibility = Visibility.Collapsed;
		this.PageErrorText.Visibility = Visibility.Visible;
	}

	/// <summary>
	/// ページの内容を表示します。Windows が標準で読めない形式（HEIC・PSD・TGA など）は、JPEG に変換してから表示します。
	/// </summary>
	/// <param name="session">ページを読んだセッション。</param>
	/// <param name="index">ページの位置（0 始まり）。</param>
	/// <param name="bytes">ページの内容。</param>
	/// <param name="token">キャンセルトークン。</param>
	private async Task DisplayPageAsync(ArchivePageSession session, int index, byte[] bytes, CancellationToken token) {
		var entryName = this._pages[index];
		try {
			await this.DisplayPageBytesAsync(session, index, entryName, bytes, token);
		} catch (Exception ex) when (ex is not OperationCanceledException) {
			this._logger?.LogDebug(ex, "Converting archive page {Index} of {FilePath} to JPEG", index, session.FilePath);
			var jpeg = await session.ConvertPageToJpegAsync(index, bytes, token);
			await this.DisplayPageBytesAsync(session, index, entryName, jpeg, token);
		}
	}

	/// <summary>
	/// バイト列からヘッダ解像度を取得し、表示領域サイズに合わせてデコードした画像をページへ適用します。
	/// </summary>
	private async Task DisplayPageBytesAsync(
		ArchivePageSession session,
		int pageIndex,
		string entryName,
		byte[] bytes,
		CancellationToken token) {
		using var stream = new InMemoryRandomAccessStream();
		await stream.WriteAsync(bytes.AsBuffer());
		stream.Seek(0);

		var pixelWidth = 0;
		var pixelHeight = 0;
		if (!DetailImageLoadPlanner.IsAnimatedImagePath(entryName)) {
			try {
				var decoder = await BitmapDecoder.CreateAsync(stream);
				pixelWidth = (int)decoder.PixelWidth;
				pixelHeight = (int)decoder.PixelHeight;
			} catch {
				// 特殊形式等でデコーダ初期化に失敗した場合は縮小指定なしでフォールバック
			}
			stream.Seek(0);
		}

		if (!this.IsCurrentPage(session, pageIndex, token)) {
			return;
		}

		var scale = this.XamlRoot?.RasterizationScale ?? 1.0;
		var (decodeWidth, decodeHeight, isFullResolution) = DetailImageLoadPlanner.CalculateViewportFitDecodeSize(
			entryName,
			pixelWidth,
			pixelHeight,
			this.ActualWidth,
			this.ActualHeight,
			scale);

		var bitmap = new BitmapImage {
			DecodePixelType = DecodePixelType.Physical,
		};
		if (decodeWidth > 0) {
			bitmap.DecodePixelWidth = decodeWidth;
		}
		if (decodeHeight > 0) {
			bitmap.DecodePixelHeight = decodeHeight;
		}

		await bitmap.SetSourceAsync(stream);
		if (!this.IsCurrentPage(session, pageIndex, token)) {
			return;
		}

		// ページごとのサムネイルはなく、名前では分からないため、ページの内容から調べる
		TransparencyBackground.SetIsTransparent(this.PageBackdrop, ImageFileReader.HasAlphaChannel(bytes, entryName));
		this.PageImage.Source = bitmap;
		this.PageImage.Visibility = Visibility.Visible;
		this.FallbackThumbnailPreview.Visibility = Visibility.Collapsed;
		this.PageErrorText.Visibility = Visibility.Collapsed;
		this._displayedPageIndex = pageIndex;
		this._currentPagePixelWidth = pixelWidth;
		this._currentPagePixelHeight = pixelHeight;
		this._appliedPagePlan = new DetailImageDecodePlan(
			entryName,
			isFullResolution ? DetailImageLoadStage.FullResolution : DetailImageLoadStage.ViewportFitted,
			decodeWidth,
			decodeHeight,
			isFullResolution);
	}

	/// <summary>
	/// 進行方向を優先して隣接ページをバックグラウンド先読みします。
	/// </summary>
	private void StartPrefetch(ArchivePageSession session, int currentIndex) {
		this.CancelPrefetch();
		var indices = ArchivePageReader.GetPrefetchPageIndices(currentIndex, this._lastPageDelta, this._pages.Count);
		if (indices.Count == 0) {
			return;
		}

		var cts = new CancellationTokenSource();
		this._prefetchCts = cts;
		_ = this.RunPrefetchAsync(session, indices, cts.Token);
	}

	private async Task RunPrefetchAsync(ArchivePageSession session, IReadOnlyList<int> indices, CancellationToken token) {
		try {
			foreach (var idx in indices) {
				if (token.IsCancellationRequested || !ReferenceEquals(this._session, session)) {
					return;
				}
				await session.PrefetchPageAsync(idx, token);
			}
		} catch (OperationCanceledException) {
			// 先読みキャンセル
		} catch (Exception ex) {
			this._logger?.LogDebug(ex, "Prefetch failed for archive: {FilePath}", session.FilePath);
		}
	}

	/// <summary>
	/// ウィンドウ拡大や DPI 変化に応じて、より高解像度な再デコードが必要であればデバウンス後に実行します。
	/// </summary>
	private void ScheduleResizeUpgradeCheck() {
		if (!this._isLoaded
			|| this._session is null
			|| this._appliedPagePlan is not { IsFullResolution: false } currentPlan
			|| this._currentPagePixelWidth <= 0
			|| this._currentPagePixelHeight <= 0) {
			return;
		}

		var scale = this.XamlRoot?.RasterizationScale ?? 1.0;
		var (decodeWidth, decodeHeight, isFullResolution) = DetailImageLoadPlanner.CalculateViewportFitDecodeSize(
			currentPlan.Uri,
			this._currentPagePixelWidth,
			this._currentPagePixelHeight,
			this.ActualWidth,
			this.ActualHeight,
			scale);

		var candidatePlan = new DetailImageDecodePlan(
			currentPlan.Uri,
			isFullResolution ? DetailImageLoadStage.FullResolution : DetailImageLoadStage.ViewportFitted,
			decodeWidth,
			decodeHeight,
			isFullResolution);

		if (!DetailImageLoadPlanner.ShouldUpgradeDecodeSize(currentPlan, candidatePlan)) {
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
		if (!this._isLoaded || this._session is not { } session || this._pageIndex < 0 || this._pageIndex >= this._pages.Count) {
			return;
		}

		_ = this.ShowPageAsync(session, this._pageIndex, null, this.RestartLoading());
	}

	private void StopResizeDebounceTimer() {
		this._resizeDebounceTimer?.Stop();
	}

	/// <summary>
	/// 一定時間操作がなければ、ページ一覧とキャッシュを残したままファイルハンドルだけを閉じるタイマーを開始します。
	/// </summary>
	private void ScheduleReaderIdleRelease() {
		if (this._session is null || !this._isLoaded || this.DispatcherQueue == null) {
			return;
		}

		if (this._idleReleaseTimer is null) {
			this._idleReleaseTimer = this.DispatcherQueue.CreateTimer();
			this._idleReleaseTimer.Interval = ReaderIdleReleaseDelay;
			this._idleReleaseTimer.IsRepeating = false;
			this._idleReleaseTimer.Tick += this.OnIdleReleaseTimerTick;
		}
		this._idleReleaseTimer.Stop();
		this._idleReleaseTimer.Start();
	}

	private void StopReaderIdleReleaseTimer() {
		this._idleReleaseTimer?.Stop();
	}

	private void OnIdleReleaseTimerTick(DispatcherQueueTimer sender, object args) {
		if (this._session is { } session && !session.ReleaseReader()) {
			// 先読み中で閉じられなかった場合は、しばらくしてからもう一度試す
			this.ScheduleReaderIdleRelease();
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
		this.ScheduleResizeUpgradeCheck();
	}

	/// <summary>
	/// 「今のページ / ページ数」の表示を更新します。1 ページしかないときは表示しません。
	/// </summary>
	private void UpdatePageIndicator() {
		if (this._pages.Count <= 1) {
			this.PageIndicator.Visibility = Visibility.Collapsed;
			return;
		}
		this.PageIndicatorText.Text = string.Create(CultureInfo.CurrentCulture, $"{this._pageIndex + 1} / {this._pages.Count}");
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
			this._fileReleaseRegistration.Disposable = null;
			session.Dispose();
		}
	}
}

/// <summary>
/// <see cref="ArchiveDetailViewerPreviewControlView"/> の基底クラス。
/// </summary>
public class ArchiveDetailViewerPreviewControlViewUserControl : UserControlBase<IMediaItemViewModel> {
}