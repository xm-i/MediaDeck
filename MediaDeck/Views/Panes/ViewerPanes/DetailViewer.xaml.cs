using CommunityToolkit.WinUI;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.UI.Base.Controls;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Controls;
using MediaDeck.Views.Helpers;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.System;
using Windows.UI.Core;

using MediaItemUserControlBase = MediaDeck.MediaItemTypes.UI.Base.Views.UserControlBase<MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels.IMediaItemViewModel>;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// 詳細ビューアの View 実装。
/// </summary>
public sealed partial class DetailViewer {
	private const double ItemHorizontalMargin = 8.0;
	private const double ScrollSmoothingSpeed = 25.0;

	/// <summary>
	/// 全画面表示で、付けた評価を出す位置の下端からの距離。スライドショーの操作バー（下端から約 82px まで）と重ならない高さにする。
	/// </summary>
	private const double FullScreenRateFeedbackBottomMargin = 96.0;
	private static readonly TimeSpan PreviewSkipStep = TimeSpan.FromSeconds(5);
	private readonly SerialDisposable _viewModelDisposable = new();
	private readonly PointerEventHandler _pointerWheelHandler;
	private bool _isWheelHandlerAttached;
	private readonly DetailPreviewStagingCoordinator _stagingCoordinator = new();
	private readonly DetailPreviewViewPool<MediaType, FrameworkElement> _normalPreviewPool = new();
	private readonly WheelStepCounter _wheelStepCounter = new();
	private DateTime _lastRenderTime = DateTime.MinValue;
	private bool _isInitialLoaded;
	private bool _isAnimating;
	private double _currentOffset;
	private double _targetOffset;
	private ScrollViewer? _scrollViewer;
	private UIElement? _scrollViewerInnerRoot;
	private ItemsWrapGrid? _wrapGrid;
	private Microsoft.UI.Dispatching.DispatcherQueueTimer? _previewPromotionTimer;
	private long _promotionRenderVersion;
	private bool _promoteNextSelectionImmediately;
	private Popup? _fullScreenPopup;
	private Grid? _fullScreenRoot;
	private Image? _fullScreenQuickThumbnail;
	private Grid? _fullScreenPreviewHost;
	private DetailPreviewViewPool<MediaType, FrameworkElement>? _fullScreenPreviewPool;
	private AppWindow? _fullScreenAppWindow;
	private AppWindowPresenterKind _presenterKindBeforeFullScreen;
	private SlideshowControlBar? _slideshowBar;
	private RateFeedbackOverlay? _fullScreenRateFeedback;

	/// <summary>
	/// <see cref="DetailViewer"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DetailViewer() {
		this.InitializeComponent();
		this.RegisterListKeyboardShortcuts(this.List);
		this.RegisterDragOut(this.List);
		this._pointerWheelHandler = new PointerEventHandler(this.OnPointerWheelChanged);
		this.KeyDown += this.OnViewerKeyDown;
		this.PreviewKeyDown += this.OnViewerPreviewKeyDown;
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// コントロールロード時の初期化処理。
	/// </summary>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		// 解除されないまま再びロードされても、二重に登録しないようにする
		if (!this._isWheelHandlerAttached) {
			this.AddHandler(PointerWheelChangedEvent, this._pointerWheelHandler, handledEventsToo: false);
			this._isWheelHandlerAttached = true;
		}
		this.SubscribeViewModel(this.ViewModel);
		this.AttachScrollViewerWheelInterceptor();
		this.UpdatePanelSize();

		// 開いた直後に選択アイテムを中央へ配置（先頭なら一番左に自然に収まる）
		this.DispatcherQueue.TryEnqueue(() => {
			this._isInitialLoaded = true;
			this.AttachScrollViewerWheelInterceptor();
			this.UpdatePanelSize();
			if (this.List.SelectedIndex >= 0) {
				this.ScrollToIndexCenter(this.List.SelectedIndex, disableAnimation: true);
			}
		});
	}

	/// <summary>
	/// コントロールアンロード時の破棄処理。
	/// </summary>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
		if (this._isWheelHandlerAttached) {
			this.RemoveHandler(PointerWheelChangedEvent, this._pointerWheelHandler);
			this._isWheelHandlerAttached = false;
		}
		this.ExitFullScreen();
		this.DetachScrollViewerWheelInterceptor();
		this.StopScrollAnimation();
		this._viewModelDisposable.Disposable = null;
		this._promoteNextSelectionImmediately = false;
		this.StopPreviewPromotionTimer();
		this._promotionRenderVersion++;
		this.ApplyStagingAction(this._stagingCoordinator.Reset());
		ClearPreviewPool(this.PreviewHost, this._normalPreviewPool);
		this._isInitialLoaded = false;
		this._scrollViewer = null;
		this._wrapGrid = null;
	}

	/// <summary>
	/// ScrollViewer 自身の標準ホイールスクロールが発火する前にホイールイベントを捕捉して抑止します。
	/// </summary>
	private void AttachScrollViewerWheelInterceptor() {
		var scrollViewer = this.GetScrollViewer();
		if (scrollViewer == null) {
			return;
		}

		var innerRoot = VisualTreeHelper.GetChildrenCount(scrollViewer) > 0
			? VisualTreeHelper.GetChild(scrollViewer, 0) as UIElement
			: scrollViewer.Content as UIElement;

		if (innerRoot == null || ReferenceEquals(this._scrollViewerInnerRoot, innerRoot)) {
			return;
		}

		this.DetachScrollViewerWheelInterceptor();
		this._scrollViewerInnerRoot = innerRoot;
		this._scrollViewerInnerRoot.AddHandler(PointerWheelChangedEvent, this._pointerWheelHandler, handledEventsToo: false);
	}

	/// <summary>
	/// ScrollViewer 内部ルートからホイールイベントハンドラを解除します。
	/// </summary>
	private void DetachScrollViewerWheelInterceptor() {
		this._scrollViewerInnerRoot?.RemoveHandler(PointerWheelChangedEvent, this._pointerWheelHandler);
		this._scrollViewerInnerRoot = null;
	}

	/// <summary>
	/// ItemsWrapGrid ロード時にパネル参照を保持し、セルサイズを初期化します。
	/// </summary>
	private void WrapGrid_Loaded(object sender, RoutedEventArgs e) {
		this._wrapGrid = (ItemsWrapGrid)sender;
		this.AttachScrollViewerWheelInterceptor();
		this.UpdatePanelSize();
		if (this._isInitialLoaded && this.List.SelectedIndex >= 0) {
			this.ScrollToIndexCenter(this.List.SelectedIndex, disableAnimation: true);
		}
	}

	/// <summary>
	/// ListView / ItemsWrapGrid による選択時の自動 BringIntoView（左端への勝手なスクロール）を抑止します。
	/// </summary>
	private void List_BringIntoViewRequested(UIElement sender, BringIntoViewRequestedEventArgs args) {
		args.Handled = true;
	}

	/// <summary>
	/// ViewModel 変更時に ItemSize の購読を更新します。
	/// </summary>
	/// <param name="oldViewModel">変更前の ViewModel。</param>
	/// <param name="newViewModel">変更後の ViewModel。</param>
	protected override void OnViewModelChanged(DetailViewerViewModel? oldViewModel, DetailViewerViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this.IsLoaded) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// ViewModel の ItemSize および SelectedFile 変更を購読します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeViewModel(DetailViewerViewModel? viewModel) {
		if (viewModel == null) {
			this._viewModelDisposable.Disposable = null;
			this._promoteNextSelectionImmediately = false;
			this.StopPreviewPromotionTimer();
			this._promotionRenderVersion++;
			this.ApplyStagingAction(this._stagingCoordinator.Reset());
			return;
		}

		var cd = new CompositeDisposable();
		var selectedFileChangedDisposable = new SerialDisposable().AddTo(cd);

		viewModel.ItemSize
			.Subscribe(_ => this.OnItemSizeChanged())
			.AddTo(cd);

		viewModel.SelectedFile
			.Subscribe(file => {
				if (file != null && (file.FileModel.Changed != null || file.FileModel.ThumbnailChanged != null)) {
					var lastSnapshot = CreatePreviewStateSnapshot(file.FileModel);
					var fileChangedCd = new CompositeDisposable();
					void OnSelectedFileChanged(Unit _) {
						if (!ReferenceEquals(this.ViewModel?.SelectedFile.Value, file)) {
							return;
						}
						var nextSnapshot = CreatePreviewStateSnapshot(file.FileModel);
						if (nextSnapshot == lastSnapshot) {
							return;
						}
						lastSnapshot = nextSnapshot;
						this.ApplyStagingAction(this._stagingCoordinator.Reset());
						this.UpdatePreview(file, forceImmediate: true);
					}
					file.FileModel.Changed?.Subscribe(OnSelectedFileChanged).AddTo(fileChangedCd);
					file.FileModel.ThumbnailChanged?.Subscribe(OnSelectedFileChanged).AddTo(fileChangedCd);
					selectedFileChangedDisposable.Disposable = fileChangedCd;
				} else {
					selectedFileChangedDisposable.Disposable = null;
				}
				// 別のファイルに移ったら、そのファイル向けでない「指定位置から表示」の要求は取り下げる
				var library = viewModel.MediaContentLibraryViewModel;
				if (library.PendingPreviewStart.Value is { } pending && !ReferenceEquals(pending.File, file)) {
					library.PendingPreviewStart.Value = null;
				}
				this.UpdatePreview(file);
				this.TryStartPendingPreview();
			})
			.AddTo(cd);

		viewModel.MediaContentLibraryViewModel.PendingPreviewStart
			.Subscribe(_ => this.TryStartPendingPreview())
			.AddTo(cd);

		viewModel.StartRecordingViews().AddTo(cd);

		viewModel.Slideshow.AdvanceRequested
			.Subscribe(_ => this.AdvanceSlideshow())
			.AddTo(cd);

		viewModel.MediaContentLibraryViewModel.Files.CollectionChanged += this.OnFilesCollectionChanged;
		Disposable.Create(() => {
			viewModel.MediaContentLibraryViewModel.Files.CollectionChanged -= this.OnFilesCollectionChanged;
		}).AddTo(cd);

		this._viewModelDisposable.Disposable = cd;
	}

	private readonly record struct PreviewStateSnapshot(
		bool Exists,
		FileHealthStatus HealthStatus,
		string? ErrorMessage,
		string? ThumbnailFilePath,
		DateTime ModifiedTime,
		long FileSize,
		ComparableSize? Resolution);

	/// <summary>
	/// プレビュー再描画の要否を判定するための状態スナップショットを作成します。
	/// </summary>
	/// <param name="model">対象のメディアアイテムモデル。</param>
	/// <returns>現在のプレビュー関連状態スナップショット。</returns>
	private static PreviewStateSnapshot CreatePreviewStateSnapshot(IMediaItemModel model) {
		return new PreviewStateSnapshot(
			model.Exists,
			model.HealthStatus,
			model.ErrorMessage,
			model.ThumbnailFilePath,
			model.ModifiedTime,
			model.FileSize,
			model.Resolution);
	}

	/// <summary>
	/// 上部プレビュー領域の表示アイテムを更新します。
	/// 高速送り時は共通 300px サムネイルを即座に表示し、操作停止後に本プレビューへ昇格させます。
	/// </summary>
	/// <param name="file">選択されたファイル ViewModel。null の場合はプレビューをクリアします。</param>
	/// <param name="forceImmediate">待機せずに即座に本プレビューへ昇格するかどうか。</param>
	private void UpdatePreview(IMediaItemViewModel? file, bool forceImmediate = false) {
		if (this._promoteNextSelectionImmediately) {
			forceImmediate = true;
			this._promoteNextSelectionImmediately = false;
		}
		var action = this._stagingCoordinator.Select(file, forceImmediate);
		this.ApplyStagingAction(action);
	}

	/// <summary>
	/// ステージング待機中からプール上のプレビューコントロール自身で 300px 表示を行えるメディア種別かどうかを判定します。
	/// すべてのメディア種別で 0ms 時点から最終レイアウト枠を確定させ、高さのかくつきや二重サムネイルを防ぎます。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>自前で段階表示を行える場合は <c>true</c>。</returns>
	private static bool SupportsDeferredPreview(MediaType mediaType) {
		return mediaType is MediaType.Video
			or MediaType.Image
			or MediaType.Archive
			or MediaType.Pdf
			or MediaType.FolderGroup
			or MediaType.Unknown;
	}

	/// <summary>
	/// ステージング状態遷移のアクションを UI に適用します。
	/// </summary>
	/// <param name="action">適用するアクション。</param>
	private void ApplyStagingAction(DetailPreviewAction action) {
		// 全画面表示中は全画面側だけに表示する（動画を二重に再生しないため）
		var targetHost = this._fullScreenPreviewHost ?? this.PreviewHost;
		var targetPool = this._fullScreenPreviewPool ?? this._normalPreviewPool;
		var targetThumbnail = this._fullScreenQuickThumbnail ?? this.QuickThumbnailImage;

		if (action.CancelTimer) {
			this.StopPreviewPromotionTimer();
		}

		// 動画・画像は操作バーやズーム枠を含めた最終レイアウトのまま 300px を即表示する
		if (action.StartTimer
			&& action.ThumbnailItem is { } stagedItem
			&& SupportsDeferredPreview(stagedItem.MediaType)) {
			this._promotionRenderVersion++;
			ClearQuickThumbnail(targetThumbnail);
			this.ShowStagedPreview(targetHost, targetPool, stagedItem);
			this.StartPreviewPromotionTimer();
			return;
		}

		if (action.ClearPromotedPreview) {
			this._promotionRenderVersion++;
			this.ShowPreview(targetHost, targetPool, null);
		}

		if (action.UpdateThumbnail) {
			if (action.ThumbnailItem is { } thumbItem && SupportsDeferredPreview(thumbItem.MediaType)) {
				ClearQuickThumbnail(targetThumbnail);
			} else {
				SetQuickThumbnail(targetThumbnail, action.ThumbnailItem);
			}
		}

		if (action.PromoteItem is { } promotedItem) {
			if (targetPool.ActiveView is IDeferredDetailPreview deferred
				&& targetPool.ActiveView is MediaItemUserControlBase activeControl
				&& ReferenceEquals(activeControl.ViewModel, promotedItem)) {
				deferred.PromotePreview();
			} else {
				this.ShowPreview(targetHost, targetPool, promotedItem);
				var version = ++this._promotionRenderVersion;
				this.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => {
					if (this._promotionRenderVersion == version && !this._stagingCoordinator.IsStaging) {
						ClearQuickThumbnail(targetThumbnail);
					}
				});
			}
		}

		if (action.StartTimer) {
			this.StartPreviewPromotionTimer();
		}
	}

	/// <summary>
	/// 共通サムネイル層に 300px サムネイルを表示します。
	/// </summary>
	/// <param name="target">表示先の Image コントロール。透明な部分の下に模様を敷くため、<see cref="Border"/> で囲んでおきます。</param>
	/// <param name="item">表示対象のファイル ViewModel。null の場合はクリアします。</param>
	private static void SetQuickThumbnail(Image target, IMediaItemViewModel? item) {
		if (item == null) {
			ClearQuickThumbnail(target);
			return;
		}

		var thumbPlan = DetailImageLoadPlanner.CreateThumbnailPlan(
			item.ThumbnailFilePath.Value,
			item.FileModel.ThumbnailSize,
			(int?)item.FileModel.Resolution?.Width,
			(int?)item.FileModel.Resolution?.Height);

		if (!Uri.TryCreate(thumbPlan.Uri, UriKind.Absolute, out var uri)) {
			ClearQuickThumbnail(target);
			return;
		}

		var bitmap = new BitmapImage {
			DecodePixelType = DecodePixelType.Physical,
		};
		if (thumbPlan.DecodePixelWidth > 0) {
			bitmap.DecodePixelWidth = thumbPlan.DecodePixelWidth;
		}
		if (thumbPlan.DecodePixelHeight > 0) {
			bitmap.DecodePixelHeight = thumbPlan.DecodePixelHeight;
		}
		bitmap.UriSource = uri;

		if (target.Parent is Border backdrop) {
			TransparencyBackground.SetThumbnailPath(backdrop, item.ThumbnailFilePath.Value);
		}
		target.Source = bitmap;
		target.Visibility = Visibility.Visible;
	}

	/// <summary>
	/// 共通サムネイル層の表示をクリアします。
	/// </summary>
	/// <param name="target">クリア対象の Image コントロール。</param>
	private static void ClearQuickThumbnail(Image target) {
		target.Source = null;
		target.Visibility = Visibility.Collapsed;
	}

	/// <summary>
	/// プレビュー昇格待機タイマーを開始（またはリセット）します。
	/// </summary>
	private void StartPreviewPromotionTimer() {
		if (this._previewPromotionTimer is null) {
			this._previewPromotionTimer = this.DispatcherQueue.CreateTimer();
			this._previewPromotionTimer.Interval = DetailPreviewStagingCoordinator.DefaultPromotionDelay;
			this._previewPromotionTimer.IsRepeating = false;
			this._previewPromotionTimer.Tick += this.OnPreviewPromotionTimerTick;
		}
		this._previewPromotionTimer.Stop();
		this._previewPromotionTimer.Start();
	}

	/// <summary>
	/// プレビュー昇格待機タイマーを停止します。
	/// </summary>
	private void StopPreviewPromotionTimer() {
		this._previewPromotionTimer?.Stop();
	}

	/// <summary>
	/// 昇格待機タイマー満了時に、本プレビューへ昇格させます。
	/// </summary>
	private void OnPreviewPromotionTimerTick(Microsoft.UI.Dispatching.DispatcherQueueTimer sender, object args) {
		if (!this.IsLoaded) {
			return;
		}
		this.ApplyStagingAction(this._stagingCoordinator.OnTimerElapsed());
	}

	/// <summary>
	/// 待機中のプレビューを即座に本プレビューへ昇格させます。
	/// </summary>
	private void PromotePreviewImmediately() {
		this.ApplyStagingAction(this._stagingCoordinator.PromoteImmediately());
	}

	/// <summary>
	/// プレビュー領域のホイール操作時、画像の昇格待ち中であれば即座に昇格させてズーム操作を受け付けられるようにします。
	/// </summary>
	private void PreviewArea_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		this.HandleStagingPreviewWheel(e);
	}

	/// <summary>
	/// プレビュー領域のダブルタップ時、画像の昇格待ち中であれば即座に昇格させます。
	/// </summary>
	private void PreviewArea_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		this.HandleStagingPreviewDoubleTap();
	}

	/// <summary>
	/// 全画面表示中のホイール操作時、画像の昇格待ち中であれば即座に昇格させます。
	/// </summary>
	private void FullScreenRoot_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		this.HandleStagingPreviewWheel(e);
	}

	/// <summary>
	/// 全画面表示中のダブルタップ時、画像の昇格待ち中であれば即座に昇格させます。
	/// </summary>
	private void FullScreenRoot_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		this.HandleStagingPreviewDoubleTap();
	}

	/// <summary>
	/// ステージング待機中の画像プレビューに対するホイール操作を処理します。
	/// </summary>
	private void HandleStagingPreviewWheel(PointerRoutedEventArgs e) {
		if (e.Handled
			|| IsKeyDown(VirtualKey.Control)
			|| !this._stagingCoordinator.IsStaging
			|| this._stagingCoordinator.CurrentItem?.MediaType != MediaType.Image) {
			return;
		}
		e.Handled = true;
		this.PromotePreviewImmediately();
	}

	/// <summary>
	/// ステージング待機中の画像プレビューに対するダブルタップ操作を処理します。
	/// </summary>
	private void HandleStagingPreviewDoubleTap() {
		if (this._stagingCoordinator.IsStaging && this._stagingCoordinator.CurrentItem?.MediaType == MediaType.Image) {
			this.PromotePreviewImmediately();
		}
	}

	/// <summary>
	/// 指定したプレビューホストおよびプールに対して、ファイルの種類に合ったプレビューを表示します。
	/// メディア種別ごとの View インスタンスをプールで再利用し、切り替え時の破棄・再構築コストを抑えます。
	/// </summary>
	/// <param name="host">表示先の Grid ホスト。</param>
	/// <param name="pool">プレビュー View プール。</param>
	/// <param name="file">表示するファイル。null の場合は現在のプレビューを非アクティブ化します。</param>
	private void ShowPreview(Grid host, DetailPreviewViewPool<MediaType, FrameworkElement> pool, IMediaItemViewModel? file) {
		if (file == null) {
			this.HideReadErrorPreviewOverlay();
			pool.DeactivateCurrent(DeactivatePreviewElement);
			return;
		}
		if (file.ShowReadErrorOverlay) {
			pool.DeactivateCurrent(DeactivatePreviewElement);
			this.ShowReadErrorPreviewOverlay(file);
			return;
		}
		this.HideReadErrorPreviewOverlay();

		pool.Activate(
			file.MediaType,
			factory: () => this.CreatePreviewElement(file, host),
			onAdded: element => {
				element.Visibility = Visibility.Collapsed;
				host.Children.Add(element);
			},
			onDeactivate: DeactivatePreviewElement,
			onActivate: element => ActivatePreviewElement(element, file));
	}

	/// <summary>
	/// 指定したプレビューホストおよびプールに対して、軽量プレビュー（Stage 1）のみを即表示し高解像度読み込みは保留します。
	/// </summary>
	/// <param name="host">表示先の Grid ホスト。</param>
	/// <param name="pool">プレビュー View プール。</param>
	/// <param name="file">表示するファイル。</param>
	private void ShowStagedPreview(Grid host, DetailPreviewViewPool<MediaType, FrameworkElement> pool, IMediaItemViewModel file) {
		if (file.ShowReadErrorOverlay) {
			pool.DeactivateCurrent(DeactivatePreviewElement);
			this.ShowReadErrorPreviewOverlay(file);
			return;
		}
		this.HideReadErrorPreviewOverlay();

		pool.Activate(
			file.MediaType,
			factory: () => this.CreatePreviewElement(file, host),
			onAdded: element => {
				element.Visibility = Visibility.Collapsed;
				host.Children.Add(element);
			},
			onDeactivate: DeactivatePreviewElement,
			onActivate: element => ActivateStagedPreviewElement(element, file));
	}

	/// <summary>
	/// 指定されたメディア種別に対応するプレビュー要素をテンプレートセレクタから生成します。
	/// </summary>
	/// <param name="file">対象のファイル ViewModel。</param>
	/// <param name="container">テンプレート選択時のコンテナ。</param>
	/// <returns>生成されたプレビュー要素。</returns>
	private FrameworkElement CreatePreviewElement(IMediaItemViewModel file, DependencyObject container) {
		var selector = (Application.Current.Resources.TryGetValue("MediaItemDetailTplSel", out var appRes) ? appRes as DataTemplateSelector : null)
			?? (this.Resources.TryGetValue("MediaItemDetailTplSel", out var res) ? res as DataTemplateSelector : null);

		var template = selector?.SelectTemplate(file, container);
		return template?.LoadContent() as FrameworkElement ?? new Grid();
	}

	/// <summary>
	/// 読み込みエラー状態のファイルに対して、プレビュー領域にエラー表示オーバーレイを表示します。
	/// </summary>
	/// <param name="file">対象のファイル ViewModel。</param>
	private void ShowReadErrorPreviewOverlay(IMediaItemViewModel file) {
		this.ReadErrorPreviewMessage?.Text = string.IsNullOrWhiteSpace(file.ErrorMessage)
				? this._stringProvider.GetString("Details_ReadError_UnknownReason")
				: file.ErrorMessage;
		this.ReadErrorPreviewOverlay?.Visibility = Visibility.Visible;
	}

	/// <summary>
	/// プレビュー領域の読み込みエラー表示オーバーレイを非表示にします。
	/// </summary>
	private void HideReadErrorPreviewOverlay() {
		this.ReadErrorPreviewOverlay?.Visibility = Visibility.Collapsed;
	}

	/// <summary>
	/// プール内のプレビュー要素を表示状態にし、対象 ViewModel を設定します。
	/// </summary>
	/// <param name="element">対象のプレビュー要素。</param>
	/// <param name="file">表示するファイル ViewModel。</param>
	private static void ActivatePreviewElement(FrameworkElement element, IMediaItemViewModel file) {
		element.Visibility = Visibility.Visible;
		if (element is MediaItemUserControlBase control) {
			if (ReferenceEquals(control.ViewModel, file)) {
				if (element is IDeferredDetailPreview deferred) {
					deferred.PromotePreview();
				}
			} else {
				control.ViewModel = file;
			}
		} else {
			element.DataContext = file;
		}
	}

	/// <summary>
	/// プール内のプレビュー要素を表示状態にし、Stage 1（300px）のみ即表示して Stage 2 を保留します。
	/// </summary>
	/// <param name="element">対象のプレビュー要素。</param>
	/// <param name="file">表示するファイル ViewModel。</param>
	private static void ActivateStagedPreviewElement(FrameworkElement element, IMediaItemViewModel file) {
		element.Visibility = Visibility.Visible;
		if (element is IDeferredDetailPreview deferred) {
			deferred.ShowStagedPreview(file);
		} else if (element is MediaItemUserControlBase control) {
			control.ViewModel = file;
		} else {
			element.DataContext = file;
		}
	}

	/// <summary>
	/// プール内のプレビュー要素から ViewModel を切り離し、非表示状態にします。
	/// </summary>
	/// <param name="element">対象のプレビュー要素。</param>
	private static void DeactivatePreviewElement(FrameworkElement element) {
		if (element is MediaItemUserControlBase control) {
			control.ViewModel = null;
		} else {
			element.ClearValue(FrameworkElement.DataContextProperty);
		}
		element.Visibility = Visibility.Collapsed;
	}

	/// <summary>
	/// 指定されたプレビュープール内の全要素を非アクティブ化し、ホストから取り除きます。
	/// </summary>
	/// <param name="host">ホスト Grid。</param>
	/// <param name="pool">クリア対象のプール。</param>
	private static void ClearPreviewPool(Grid host, DetailPreviewViewPool<MediaType, FrameworkElement> pool) {
		pool.Clear(
			DeactivatePreviewElement,
			element => host.Children.Remove(element));
	}

	/// <inheritdoc />
	protected override RateFeedbackOverlay? ActiveRateFeedbackOverlay {
		get {
			return this._fullScreenRateFeedback ?? this.RateFeedbackView;
		}
	}

	/// <summary>
	/// 表示中のファイルに評価を付けます。設定がオンのときは、続けて次のファイルへ進みます。
	/// </summary>
	/// <param name="rateShortcut">数字キーで評価を付ける操作の ViewModel。</param>
	/// <param name="rate">付ける評価。</param>
	/// <returns>画面に出す結果。表示中のファイルがない場合は <c>null</c>。</returns>
	protected override RateFeedback? ApplyRate(RateShortcutViewModel rateShortcut, int rate) {
		if (this.ViewModel is not { } vm || vm.SelectedFile.Value is not { } file) {
			return null;
		}
		var advance = rateShortcut.DecideAdvance(this.List.SelectedIndex, this.List.Items.Count, vm.Slideshow.IsRunning.Value);
		// 評価の対象を決めてから進む
		var feedback = rateShortcut.Apply([file], rate, advance);
		if (advance == RateAdvance.Next) {
			this.MoveSelection(1);
		}
		return feedback;
	}

	/// <summary>
	/// 詳細ビューアのキー操作。← → で前後のファイルへ移り、PageUp / PageDown でアーカイブと PDF のページをめくり、数字キーで評価を付けます。
	/// サムネイル列や入力欄など、キーを自分で処理する要素にフォーカスがある場合はその処理を優先します。
	/// </summary>
	private void OnViewerKeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Handled || IsAnyModifierKeyDown() || this.TryHandleRateKey(e)) {
			return;
		}
		switch (e.Key) {
			case VirtualKey.Left:
				this.MoveSelection(-1);
				e.Handled = true;
				break;
			case VirtualKey.Right:
				this.MoveSelection(1);
				e.Handled = true;
				break;
			case VirtualKey.PageUp or VirtualKey.PageDown:
				e.Handled = this.MovePreviewPage(e.Key == VirtualKey.PageDown ? 1 : -1);
				break;
			default:
				break;
		}
	}

	/// <summary>
	/// F11 キーのアクセラレータ。通常表示中に全画面表示へ切り替えます。
	/// </summary>
	/// <param name="sender">イベント発生元のアクセラレータ。</param>
	/// <param name="args">イベント引数。</param>
	private void FullScreenAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		if (!this.CanHandleGlobalViewerShortcut()) {
			return;
		}
		this.EnterFullScreen();
		args.Handled = true;
	}

	/// <summary>
	/// F5 キーのアクセラレータ。通常表示中に選択中のファイルからスライドショーを開始します。
	/// </summary>
	/// <param name="sender">イベント発生元のアクセラレータ。</param>
	/// <param name="args">イベント引数。</param>
	private void SlideshowAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		if (!this.CanHandleGlobalViewerShortcut()) {
			return;
		}
		this.StartSlideshow();
		args.Handled = true;
	}

	/// <summary>
	/// 詳細ビューア全体で有効にするキーボードショートカット（F11 / F5）を今受け付けてよいかどうかを判定します。
	/// アンロード中・全画面表示中・ファイル 0 件・ダイアログやメニュー等のポップアップ表示中は対象外とします。
	/// </summary>
	/// <returns>ショートカットを受け付けてよい場合は <c>true</c>。</returns>
	private bool CanHandleGlobalViewerShortcut() {
		return this.IsLoaded
			&& this._fullScreenPopup == null
			&& this.List.Items.Count > 0
			&& this.XamlRoot != null
			&& !KeyboardInputHelper.HasOpenPopup(this.XamlRoot);
	}

	/// <summary>
	/// Shift + ← / → で、表示中の動画の再生位置を 5 秒戻す・進めます。
	/// サムネイル列が Shift + ← / → を選択の移動に使う前に受け取るため、トンネルイベントで処理します。入力欄にフォーカスがあるときは何もしません。
	/// </summary>
	private void OnViewerPreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Handled || e.OriginalSource is TextBox) {
			return;
		}
		if (this.TrySkipPreview(e)) {
			e.Handled = true;
		}
	}

	/// <summary>
	/// Shift + ← / → のとき、再生位置を動かせるプレビュー（動画）を表示中なら、5 秒戻す・進めます。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	/// <returns>プレビューが操作を受け付けた場合は true。</returns>
	private bool TrySkipPreview(KeyRoutedEventArgs e) {
		if (e.Key is not (VirtualKey.Left or VirtualKey.Right)
			|| !IsKeyDown(VirtualKey.Shift)
			|| IsKeyDown(VirtualKey.Control)
			|| IsKeyDown(VirtualKey.Menu)) {
			return false;
		}
		return this.SkipPreview(e.Key == VirtualKey.Left);
	}

	/// <summary>
	/// 「指定位置から表示」の要求があり、その対象を選択中であれば、プレビューを指定位置から表示します。
	/// 動画は指定した再生位置から再生し、アーカイブは指定したエントリのページを、PDF は指定したページを表示します。
	/// 対象をまだ選択していない場合や、対象のプレビューをまだ表示していない場合は、
	/// 選択されてプレビューを表示したときに改めて呼ばれるまで要求を残します。
	/// </summary>
	private void TryStartPendingPreview() {
		if (this.ViewModel is not { } viewModel
			|| viewModel.MediaContentLibraryViewModel.PendingPreviewStart.Value is not { } request
			|| !ReferenceEquals(viewModel.SelectedFile.Value, request.File)) {
			return;
		}
		// 高速送り用の仮表示のままだと再生やページ移動ができないため、すぐに本表示へ切り替える
		if (this._stagingCoordinator.IsStaging && ReferenceEquals(this._stagingCoordinator.CurrentItem, request.File)) {
			this.PromotePreviewImmediately();
		}
		var activePool = this._fullScreenPreviewPool ?? this._normalPreviewPool;
		if (activePool.ActiveView is not MediaItemUserControlBase activeControl
			|| !ReferenceEquals(activeControl.ViewModel, request.File)) {
			return;
		}
		if (request.Position.Time is { } time) {
			if (activePool.ActiveView is not ISeekablePreview seekable) {
				return;
			}
			viewModel.MediaContentLibraryViewModel.PendingPreviewStart.Value = null;
			seekable.PlayFrom(time);
		} else if (request.Position.Entry is { } entry) {
			if (activePool.ActiveView is not IPagedPreview paged) {
				return;
			}
			viewModel.MediaContentLibraryViewModel.PendingPreviewStart.Value = null;
			paged.ShowEntry(entry);
		} else if (request.Position.Page is { } page) {
			if (activePool.ActiveView is not IPagedPreview paged) {
				return;
			}
			viewModel.MediaContentLibraryViewModel.PendingPreviewStart.Value = null;
			paged.ShowPage(page);
		} else {
			// プレビューで扱える位置がない要求は、残しておいても実行できないため取り下げる
			viewModel.MediaContentLibraryViewModel.PendingPreviewStart.Value = null;
		}
	}

	/// <summary>
	/// 再生位置を動かせるプレビュー（動画）を表示中なら、5 秒戻す・進めます。
	/// </summary>
	/// <param name="backward">戻す場合は <c>true</c>。</param>
	/// <returns>プレビューが操作を受け付けた場合は true。</returns>
	private bool SkipPreview(bool backward) {
		if (this._stagingCoordinator.IsStaging && this._stagingCoordinator.CurrentItem?.MediaType == MediaType.Video) {
			this.PromotePreviewImmediately();
		}
		var activePool = this._fullScreenPreviewPool ?? this._normalPreviewPool;
		var delta = backward ? -PreviewSkipStep : PreviewSkipStep;
		return activePool.ActiveView is ISeekablePreview seekable && seekable.SkipBy(delta);
	}

	/// <summary>
	/// Shift + ← / → のアクセラレータ。フォーカスが詳細ビューアの外（サイドバーなど）にあっても動画を 5 秒戻す・進めます。
	/// 文字の入力欄にフォーカスがあるときは、選択範囲の操作を優先して何もしません。
	/// </summary>
	/// <param name="sender">イベント発生元のアクセラレータ。</param>
	/// <param name="args">イベント引数。</param>
	private void SkipAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		if (!this.CanHandleGlobalViewerShortcut()
			|| KeyboardInputHelper.IsTextInput(FocusManager.GetFocusedElement(this.XamlRoot))) {
			return;
		}
		args.Handled = this.SkipPreview(sender.Key == VirtualKey.Left);
	}

	/// <summary>
	/// ページをめくれるプレビュー（アーカイブ・PDF）を表示中なら、ページを進めます（負なら戻します）。
	/// </summary>
	/// <param name="delta">進めるページ数。</param>
	/// <returns>ページをめくれるプレビューが操作を受け付けた場合は true。</returns>
	private bool MovePreviewPage(int delta) {
		if (this._stagingCoordinator.IsStaging && this._stagingCoordinator.CurrentItem?.MediaType is MediaType.Archive or MediaType.Pdf) {
			this.PromotePreviewImmediately();
		}
		var activePool = this._fullScreenPreviewPool ?? this._normalPreviewPool;
		return activePool.ActiveView is IPagedPreview paged && paged.MovePage(delta);
	}

	/// <summary>
	/// 全画面表示中のキー操作。← → で前後のファイルへ移り、Shift + ← → で動画を 5 秒戻す・進め、PageUp / PageDown でアーカイブと PDF のページをめくり、F5 でスライドショー、数字キーで評価を付け、F11 または Esc で全画面表示を終えます。
	/// </summary>
	private void FullScreenRoot_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key is VirtualKey.F11 or VirtualKey.Escape) {
			this.ExitFullScreen();
			e.Handled = true;
			return;
		}
		if (e.Handled) {
			return;
		}
		if (this.TrySkipPreview(e)) {
			e.Handled = true;
			return;
		}
		if (IsAnyModifierKeyDown() || this.TryHandleRateKey(e, this._fullScreenPopup)) {
			return;
		}
		if (e.Key == VirtualKey.Left) {
			this.MoveSelection(-1);
			e.Handled = true;
		} else if (e.Key == VirtualKey.Right) {
			this.MoveSelection(1);
			e.Handled = true;
		} else if (e.Key is VirtualKey.PageUp or VirtualKey.PageDown) {
			e.Handled = this.MovePreviewPage(e.Key == VirtualKey.PageDown ? 1 : -1);
		} else if (e.Key == VirtualKey.F5) {
			this.StartSlideshow();
			e.Handled = true;
		}
	}

	/// <summary>
	/// スライドショー中の Space で、一時停止と再開を切り替えます。
	/// 映像をクリックしたあとは動画プレイヤーが Space を再生 / 一時停止に使うため、先に受け取れるトンネルイベントで処理します。操作バーのボタンと入力欄では、それぞれの操作を優先します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">キー入力のイベント引数。</param>
	private void FullScreenRoot_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Handled
			|| e.Key != VirtualKey.Space
			|| e.OriginalSource is ButtonBase
			|| KeyboardInputHelper.IsTextInput(e.OriginalSource)
			|| IsAnyModifierKeyDown()
			|| this.ViewModel?.Slideshow is not { IsRunning.Value: true } slideshow) {
			return;
		}
		slideshow.TogglePause();
		this._slideshowBar?.Reveal();
		e.Handled = true;
	}

	/// <summary>
	/// Ctrl・Shift・Alt のいずれかが押されているかどうかを判定します。
	/// </summary>
	/// <returns>いずれかの修飾キーが押されている場合は <c>true</c>。</returns>
	private static bool IsAnyModifierKeyDown() {
		return IsKeyDown(VirtualKey.Control) || IsKeyDown(VirtualKey.Shift) || IsKeyDown(VirtualKey.Menu);
	}

	/// <summary>
	/// 指定したキーが押されているかどうかを判定します。
	/// </summary>
	/// <param name="key">判定するキー。</param>
	/// <returns>押されている場合は <c>true</c>。</returns>
	private static bool IsKeyDown(VirtualKey key) {
		return InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
	}

	/// <summary>
	/// スライドショーの開始ボタン。
	/// </summary>
	private void StartSlideshowButton_Click(object sender, RoutedEventArgs e) {
		this.StartSlideshow();
	}

	/// <summary>
	/// 選択中のファイルからスライドショーを始めます。全画面にして、下に操作バーを出します。
	/// </summary>
	private void StartSlideshow() {
		if (this.ViewModel is not { } vm || this.List.Items.Count == 0) {
			return;
		}
		this.EnterFullScreen();
		if (this._fullScreenRoot is not { } root) {
			return;
		}
		if (this._slideshowBar == null) {
			var bar = new SlideshowControlBar { ViewModel = vm.Slideshow };
			bar.CloseRequested += this.SlideshowBar_CloseRequested;
			root.Children.Add(bar);
			root.PointerMoved += (_, _) => bar.Reveal();
			this._slideshowBar = bar;
		}
		vm.Slideshow.Start();
		this._slideshowBar.Reveal();
	}

	/// <summary>
	/// 操作バーの終了ボタンで、スライドショーと全画面表示を終えます。
	/// </summary>
	private void SlideshowBar_CloseRequested(object? sender, EventArgs e) {
		this.ExitFullScreen();
	}

	/// <summary>
	/// スライドショーで次のファイルへ進みます。ランダム再生のときは今と別のファイルを選びます。
	/// </summary>
	private void AdvanceSlideshow() {
		if (this.ViewModel is not { } vm || !vm.Slideshow.IsRunning.Value) {
			return;
		}
		var next = SlideshowViewModel.GetNextIndex(this.List.SelectedIndex, this.List.Items.Count, vm.Slideshow.IsRandom.Value, Random.Shared);
		if (next >= 0 && next != this.List.SelectedIndex) {
			this._promoteNextSelectionImmediately = true;
			this.List.SelectedIndex = next;
		}
	}

	/// <summary>
	/// 今のウィンドウを全画面にし、選択中のファイルのプレビューだけを表示します。
	/// </summary>
	private void EnterFullScreen() {
		if (this._fullScreenPopup != null || this.XamlRoot is not { } xamlRoot) {
			return;
		}

		var appWindow = AppWindow.GetFromWindowId(xamlRoot.ContentIslandEnvironment.AppWindowId);
		if (appWindow == null) {
			return;
		}
		this._fullScreenAppWindow = appWindow;
		this._presenterKindBeforeFullScreen = appWindow.Presenter.Kind;
		appWindow.SetPresenter(AppWindowPresenterKind.FullScreen);

		var quickThumbnail = new Image {
			Stretch = Stretch.Uniform,
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			Visibility = Visibility.Collapsed,
		};
		var quickThumbnailBackdrop = new Border {
			HorizontalAlignment = HorizontalAlignment.Center,
			VerticalAlignment = VerticalAlignment.Center,
			IsHitTestVisible = false,
			Child = quickThumbnail,
		};
		var fullScreenPreviewHost = new Grid {
			HorizontalAlignment = HorizontalAlignment.Stretch,
			VerticalAlignment = VerticalAlignment.Stretch,
		};
		var root = new Grid {
			Background = new SolidColorBrush(Colors.Black),
			RequestedTheme = ElementTheme.Dark,
			IsTabStop = true,
			Width = xamlRoot.Size.Width,
			Height = xamlRoot.Size.Height,
		};
		var rateFeedback = new RateFeedbackOverlay {
			Margin = new Thickness(0, 0, 0, FullScreenRateFeedbackBottomMargin),
		};
		root.Children.Add(quickThumbnailBackdrop);
		root.Children.Add(fullScreenPreviewHost);
		root.Children.Add(rateFeedback);
		root.PreviewKeyDown += this.FullScreenRoot_PreviewKeyDown;
		root.AddHandler(KeyDownEvent, new KeyEventHandler(this.FullScreenRoot_KeyDown), handledEventsToo: true);
		root.AddHandler(PointerWheelChangedEvent, new PointerEventHandler(this.FullScreenRoot_PointerWheelChanged), handledEventsToo: false);
		root.AddHandler(DoubleTappedEvent, new DoubleTappedEventHandler(this.FullScreenRoot_DoubleTapped), handledEventsToo: false);

		// 通常表示側のプレビュー・タイマーを外してから全画面側に表示する
		var file = this.ViewModel?.SelectedFile.Value;
		this.ApplyStagingAction(this._stagingCoordinator.Reset());

		this._fullScreenQuickThumbnail = quickThumbnail;
		this._fullScreenPreviewHost = fullScreenPreviewHost;
		this._fullScreenPreviewPool = new DetailPreviewViewPool<MediaType, FrameworkElement>();
		this._fullScreenRoot = root;
		this._fullScreenRateFeedback = rateFeedback;
		this._fullScreenPopup = new Popup {
			XamlRoot = xamlRoot,
			Child = root,
			IsLightDismissEnabled = false,
		};
		xamlRoot.Changed += this.OnFullScreenXamlRootChanged;

		this.UpdatePreview(file, forceImmediate: true);
		this._fullScreenPopup.IsOpen = true;
		root.Focus(FocusState.Programmatic);
	}

	/// <summary>
	/// 全画面表示を終え、ウィンドウとプレビューを元に戻します。
	/// </summary>
	private void ExitFullScreen() {
		if (this._fullScreenPopup is not { } popup) {
			return;
		}

		if (popup.XamlRoot is { } xamlRoot) {
			xamlRoot.Changed -= this.OnFullScreenXamlRootChanged;
		}
		this.ApplyStagingAction(this._stagingCoordinator.Reset());
		if (this._fullScreenPreviewHost != null && this._fullScreenPreviewPool != null) {
			ClearPreviewPool(this._fullScreenPreviewHost, this._fullScreenPreviewPool);
		}
		this.ViewModel?.Slideshow.Stop();
		if (this._slideshowBar is { } bar) {
			bar.CloseRequested -= this.SlideshowBar_CloseRequested;
			bar.ViewModel = null;
			this._slideshowBar = null;
		}
		popup.IsOpen = false;
		popup.Child = null;
		this._fullScreenPopup = null;
		this._fullScreenRoot = null;
		this._fullScreenRateFeedback = null;
		this._fullScreenQuickThumbnail = null;
		this._fullScreenPreviewHost = null;
		this._fullScreenPreviewPool = null;

		if (this._fullScreenAppWindow is { } appWindow && appWindow.Presenter.Kind == AppWindowPresenterKind.FullScreen) {
			appWindow.SetPresenter(this._presenterKindBeforeFullScreen == AppWindowPresenterKind.FullScreen
				? AppWindowPresenterKind.Overlapped
				: this._presenterKindBeforeFullScreen);
		}
		this._fullScreenAppWindow = null;

		if (this.IsLoaded) {
			this.UpdatePreview(this.ViewModel?.SelectedFile.Value, forceImmediate: true);
			this.List.Focus(FocusState.Programmatic);
		}
	}

	/// <summary>
	/// 全画面表示中にウィンドウの大きさが変わったら、表示領域を合わせます。
	/// </summary>
	private void OnFullScreenXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) {
		if (this._fullScreenRoot is { } root) {
			root.Width = sender.Size.Width;
			root.Height = sender.Size.Height;
		}
	}

	private void OnFilesCollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) {
		if (e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Reset) {
			this.StopScrollAnimation();
			this._currentOffset = 0;
			this._targetOffset = 0;
			this.GetScrollViewer()?.ChangeView(0, null, null, disableAnimation: true);
		}
	}

	/// <summary>
	/// アイテム表示サイズ変更時にパネルのセルサイズとスクロール位置を更新します。
	/// </summary>
	private void OnItemSizeChanged() {
		if (!this.IsLoaded) {
			return;
		}
		this.UpdatePanelSize();
		this.List.UpdateLayout();
		if (this.List.SelectedIndex >= 0) {
			this.ScrollToIndexCenter(this.List.SelectedIndex, disableAnimation: true);
		}
	}

	/// <summary>
	/// リストの表示領域サイズ変更時に選択アイテムの中央位置を再計算します。
	/// </summary>
	private void List_SizeChanged(object sender, SizeChangedEventArgs e) {
		if (!this._isInitialLoaded || this.List.SelectedIndex < 0) {
			return;
		}
		this.ScrollToIndexCenter(this.List.SelectedIndex, disableAnimation: true);
	}

	/// <summary>
	/// ItemsWrapGrid のセルサイズを現在の ItemSize に揃えます。
	/// </summary>
	private void UpdatePanelSize() {
		var wrapGrid = this.GetWrapGrid();
		if (wrapGrid == null) {
			return;
		}
		var size = this.GetItemSize();
		wrapGrid.ItemWidth = size + ItemHorizontalMargin;
		wrapGrid.ItemHeight = size;
	}

	/// <summary>
	/// 現在のアイテムサイズ（幅・高さ共通）を取得します。
	/// </summary>
	private double GetItemSize() {
		var size = this.ViewModel?.ItemSize.Value ?? 100;
		return size > 0 ? size : 100;
	}

	/// <summary>
	/// リスト内部の ScrollViewer を取得します。
	/// </summary>
	private ScrollViewer? GetScrollViewer() {
		return this._scrollViewer ??= this.List.FindDescendant<ScrollViewer>();
	}

	/// <summary>
	/// リスト内部の ItemsWrapGrid を取得します。
	/// </summary>
	private ItemsWrapGrid? GetWrapGrid() {
		return this._wrapGrid ??= this.List.ItemsPanelRoot as ItemsWrapGrid ?? this.List.FindDescendant<ItemsWrapGrid>();
	}

	/// <summary>
	/// マウスホイール操作ハンドラ。
	/// Ctrlキー押下時はアイテムサイズ変更、通常時は1ノッチにつき1つずつ選択を前後に移動します。
	/// </summary>
	private void OnPointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		if (e.Handled) {
			return;
		}

		var ctrlKeyState = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control);
		if (ctrlKeyState.HasFlag(CoreVirtualKeyStates.Down)) {
			// Ctrl+ホイール: サムネイルサイズ変更
			this._wheelStepCounter.Reset();
			var delta = e.GetCurrentPoint(this).Properties.MouseWheelDelta;
			this.ViewModel?.AdjustItemSize(delta);
			e.Handled = true;
			return;
		}

		var wheelDelta = e.GetCurrentPoint(this).Properties.MouseWheelDelta;
		if (wheelDelta == 0) {
			return;
		}

		// デフォルトの水平スクロール（ScrollViewer による勝手な横移動）を抑止
		e.Handled = true;

		var steps = this._wheelStepCounter.Add(wheelDelta);
		if (steps != 0) {
			this.MoveSelection(steps);
		}
	}

	/// <summary>
	/// 選択インデックスを指定ステップ数移動します。
	/// </summary>
	/// <param name="steps">移動ステップ数 (+: 右/次へ, -: 左/前へ)。</param>
	private void MoveSelection(int steps) {
		var count = this.List.Items.Count;
		if (count == 0) {
			return;
		}

		var currentIndex = this.List.SelectedIndex;
		int targetIndex;

		if (currentIndex < 0) {
			targetIndex = steps > 0 ? 0 : count - 1;
		} else {
			targetIndex = currentIndex + steps;
		}

		// 範囲外なら境界で停止
		targetIndex = Math.Clamp(targetIndex, 0, count - 1);

		if (targetIndex == currentIndex) {
			return;
		}

		this.List.SelectedIndex = targetIndex;
	}

	/// <inheritdoc />
	protected override void List_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		base.List_SelectionChanged(sender, e);
		if (sender is not ListView listView) {
			return;
		}
		if (listView.SelectedIndex == -1) {
			return;
		}

		var disableAnimation = !this._isInitialLoaded;
		this.ScrollToIndexCenter(listView.SelectedIndex, disableAnimation);
	}

	/// <summary>
	/// 指定されたインデックスのアイテムをリストの中央にスクロールします。
	/// ItemsWrapGrid の均一セル幅(stride)からインデックスの絶対オフセットを一意に計算し、
	/// 先頭付近は左端(0)、末尾付近は右端にクランプします。
	/// </summary>
	/// <param name="index">対象のインデックス。</param>
	/// <param name="disableAnimation">アニメーションを無効化するかどうか。</param>
	private void ScrollToIndexCenter(int index, bool disableAnimation) {
		var count = this.List.Items.Count;
		if (index < 0 || index >= count) {
			return;
		}

		var scrollViewer = this.GetScrollViewer();
		if (scrollViewer == null) {
			return;
		}

		var viewportWidth = scrollViewer.ViewportWidth > 0 ? scrollViewer.ViewportWidth : this.List.ActualWidth;
		if (viewportWidth <= 0) {
			return;
		}

		var itemSize = this.GetItemSize();
		var stride = itemSize + ItemHorizontalMargin;
		var paddingLeft = this.List.Padding.Left;
		var paddingRight = this.List.Padding.Right;

		var itemCenter = paddingLeft + (index * stride) + (stride / 2.0);
		var totalExtent = paddingLeft + paddingRight + (count * stride);
		var maxOffset = Math.Max(0.0, totalExtent - viewportWidth);
		var targetOffset = Math.Clamp(itemCenter - (viewportWidth / 2.0), 0.0, maxOffset);

		if (disableAnimation) {
			this.StopScrollAnimation();
			this._currentOffset = targetOffset;
			this._targetOffset = targetOffset;
			scrollViewer.ChangeView(targetOffset, null, null, disableAnimation: true);
			return;
		}

		this._targetOffset = targetOffset;
		this.StartScrollAnimation();
	}

	/// <summary>
	/// フレーム単位のスムーズスクロールアニメーションを開始します。
	/// </summary>
	private void StartScrollAnimation() {
		if (this._isAnimating) {
			return;
		}
		this._isAnimating = true;
		this._lastRenderTime = DateTime.UtcNow;
		CompositionTarget.Rendering += this.OnCompositionTargetRendering;
	}

	/// <summary>
	/// フレーム単位のスムーズスクロールアニメーションを停止します。
	/// </summary>
	private void StopScrollAnimation() {
		if (!this._isAnimating) {
			return;
		}
		this._isAnimating = false;
		CompositionTarget.Rendering -= this.OnCompositionTargetRendering;
	}

	/// <summary>
	/// 毎フレーム現在オフセットを目標オフセットへ指数減衰で補間し、ScrollViewer を同期更新します。
	/// </summary>
	private void OnCompositionTargetRendering(object? sender, object e) {
		var scrollViewer = this.GetScrollViewer();
		if (scrollViewer == null) {
			this.StopScrollAnimation();
			return;
		}

		var now = DateTime.UtcNow;
		var dt = Math.Clamp((now - this._lastRenderTime).TotalSeconds, 0.001, 0.05);
		this._lastRenderTime = now;

		var diff = this._targetOffset - this._currentOffset;
		if (Math.Abs(diff) < 0.5) {
			this._currentOffset = this._targetOffset;
			scrollViewer.ChangeView(this._targetOffset, null, null, disableAnimation: true);
			this.StopScrollAnimation();
			return;
		}

		var factor = 1.0 - Math.Exp(-ScrollSmoothingSpeed * dt);
		this._currentOffset += diff * factor;
		scrollViewer.ChangeView(this._currentOffset, null, null, disableAnimation: true);
	}
}