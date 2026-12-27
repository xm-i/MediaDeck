using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.Archive;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Base.Models;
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
public sealed partial class ArchiveDetailViewerPreviewControlView : ArchiveDetailViewerPreviewControlViewUserControl, IPagedPreview, IDeferredDetailPreview {
	private static readonly TimeSpan ResizeDebounceInterval = TimeSpan.FromMilliseconds(120);
	private static readonly TimeSpan ReaderIdleReleaseDelay = TimeSpan.FromSeconds(15);

	private readonly ArchivePageReader? _pageReader = Ioc.Default.GetService<ArchivePageReader>();
	private readonly ILogger<ArchiveDetailViewerPreviewControlView>? _logger = Ioc.Default.GetService<ILogger<ArchiveDetailViewerPreviewControlView>>();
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

	/// <summary>
	/// <see cref="ArchiveDetailViewerPreviewControlView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ArchiveDetailViewerPreviewControlView() {
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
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
	public bool MovePage(int delta) {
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
		if (this._pages.Count <= 1 || this._session is not { } session) {
			return false;
		}

		var index = ArchivePageReader.MovePage(this._pageIndex, delta, this._pages.Count);
		if (index != this._pageIndex) {
			this._lastPageDelta = delta < 0 ? -1 : 1;
			this._pageIndex = index;
			_ = this.ShowPageAsync(session, index, this.RestartLoading());
		}
		return true;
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

		var index = ArchiveMediaItemTypeProvider.FindEntryPage(this._pages, entryName) - 1;
		if (index != this._pageIndex) {
			this._lastPageDelta = index < this._pageIndex ? -1 : 1;
			this._pageIndex = index;
			_ = this.ShowPageAsync(session, index, this.RestartLoading());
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
		this._wheelDeltaAccumulator += e.GetCurrentPoint(this).Properties.MouseWheelDelta;
		const int notch = 120;
		while (Math.Abs(this._wheelDeltaAccumulator) >= notch) {
			var step = this._wheelDeltaAccumulator > 0 ? -1 : 1;
			this._wheelDeltaAccumulator += step * notch;
			this.MovePage(step);
		}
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
		this._isOpeningArchive = false;
		this._isArchiveOpenDeferred = item != null && !startArchiveOpenImmediately;
		this._appliedPagePlan = null;
		this._currentPagePixelWidth = 0;
		this._currentPagePixelHeight = 0;

		this.PageImage.Source = null;
		this.PageImage.Visibility = Visibility.Collapsed;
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

			if (result.Pages.Count == 0 || result.FirstPageBytes is null) {
				this.FallbackThumbnailPreview.Promote();
				return;
			}

			var targetIndex = this.TakePendingPageIndex(result.Pages);
			this._pageIndex = targetIndex;
			if (targetIndex == 0) {
				this.UpdatePageIndicator();
				await this.DisplayPageBytesAsync(session, 0, result.Pages[0], result.FirstPageBytes, token);
			} else {
				await this.ShowPageAsync(session, targetIndex, token);
			}

			if (!token.IsCancellationRequested && ReferenceEquals(this._session, session)) {
				this.StartPrefetch(session, this._pageIndex);
				this.ScheduleReaderIdleRelease();
			}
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
		} else if (index > 0) {
			this._lastPageDelta = 1;
		}
		return index;
	}

	/// <summary>
	/// 指定されたページを読み込んで表示し、隣接ページの先読みとアイドル解放タイマーを更新します。
	/// </summary>
	private async Task ShowPageAsync(ArchivePageSession session, int index, CancellationToken token) {
		if (this._pages.Count == 0) {
			return;
		}
		this.UpdatePageIndicator();
		try {
			var bytes = await session.ReadPageAsync(index, token);
			if (token.IsCancellationRequested || !ReferenceEquals(this._session, session) || this._pageIndex != index) {
				return;
			}

			await this.DisplayPageBytesAsync(session, index, this._pages[index], bytes, token);

			if (!token.IsCancellationRequested && ReferenceEquals(this._session, session) && this._pageIndex == index) {
				this.StartPrefetch(session, index);
				this.ScheduleReaderIdleRelease();
			}
		} catch (OperationCanceledException) {
			// 別のページやファイルに切り替わった
		} catch (Exception ex) {
			this._logger?.LogWarning(ex, "Failed to show archive page {Index} of {FilePath}", index, session.FilePath);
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

		if (token.IsCancellationRequested || !ReferenceEquals(this._session, session) || this._pageIndex != pageIndex) {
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
		if (token.IsCancellationRequested || !ReferenceEquals(this._session, session) || this._pageIndex != pageIndex) {
			return;
		}

		this.PageImage.Source = bitmap;
		this.PageImage.Visibility = Visibility.Visible;
		this.FallbackThumbnailPreview.Visibility = Visibility.Collapsed;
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

		var index = this._pageIndex;
		var entryName = this._pages[index];
		if (session.TryGetCachedPage(index, out var cachedBytes)) {
			var token = this.RestartCurrentLoadOnly();
			_ = this.DisplayPageBytesAsync(session, index, entryName, cachedBytes, token);
		} else {
			_ = this.ShowPageAsync(session, index, this.RestartLoading());
		}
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
		this._session?.ReleaseReader();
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
	/// 先読みは維持したまま現在ページの表示処理だけを取り消し、新しいトークンを返します。
	/// </summary>
	private CancellationToken RestartCurrentLoadOnly() {
		if (this._loadCts is { } cts) {
			this._loadCts = null;
			cts.Cancel();
			cts.Dispose();
		}
		var newCts = new CancellationTokenSource();
		this._loadCts = newCts;
		return newCts.Token;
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
/// <see cref="ArchiveDetailViewerPreviewControlView"/> の基底クラス。
/// </summary>
public class ArchiveDetailViewerPreviewControlViewUserControl : UserControlBase<IMediaItemViewModel> {
}