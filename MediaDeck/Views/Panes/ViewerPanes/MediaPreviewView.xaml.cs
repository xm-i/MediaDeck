using System.IO;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.WinUI;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using MediaDeck.MediaItemTypes.UI.Video.Views;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Controls;
using MediaDeck.Views.Helpers;
using MediaDeck.Views.Panes.DetailPanes;
using Microsoft.UI;
using Microsoft.UI.Input;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI.Core;

using MediaItemUserControlBase = MediaDeck.MediaItemTypes.UI.Base.Views.UserControlBase<MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels.IMediaItemViewModel>;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// 1 件のファイルを大きく表示するプレビュー。詳細ビューアと内部ビューアで共通です。
/// 種類に合ったプレビューの表示、表示中のページの情報、全画面表示、スライドショー、動画の再生が終わったあとの動き、PDF・アーカイブを最後まで見たあとの選択と、表示中のファイルへのキー操作を受け持ちます。
/// </summary>
public sealed partial class MediaPreviewView {
	/// <summary>
	/// 全画面表示で、付けた評価を出す位置の下端からの距離。スライドショーの操作バー（下端から約 82px まで）と重ならない高さにする。
	/// </summary>
	private const double FullScreenRateFeedbackBottomMargin = 96.0;
	/// <summary>
	/// ページの情報を出す幅。狭いウィンドウでも画像が見えるよう、全体の半分までにする。
	/// </summary>
	private const double MaxPageInfoWidth = 280.0;
	private static readonly TimeSpan PreviewSkipStep = TimeSpan.FromSeconds(5);
	private readonly IStringProvider _stringProvider;
	private readonly SerialDisposable _viewModelDisposable = new();
	private readonly DetailPreviewStagingCoordinator _stagingCoordinator = new();
	private readonly DetailPreviewViewPool<MediaType, FrameworkElement> _normalPreviewPool = new();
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
	private PagedEndOverlay? _fullScreenPagedEndOverlay;

	/// <summary>
	/// <see cref="MediaPreviewView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MediaPreviewView() {
		this._stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// 全画面表示を終えたときと、最後のページで次の操作を選ぶ表示を消したときに発生します。続けてキーで操作できるよう、表示するビューアがフォーカスを戻すために使います。
	/// </summary>
	public event EventHandler? FocusReturnRequested;

	/// <summary>
	/// ビューアを閉じるときに発生します。動画の再生が終わって設定に従うときと、PDF・アーカイブの最後のページで閉じることを選んだときです。全画面表示は、発生する前に終えています。
	/// </summary>
	public event EventHandler? CloseRequested;

	/// <summary>
	/// <see cref="CloseRequested"/> で閉じられるビューアかどうかを取得または設定します。
	/// 閉じられないビューアでは、PDF・アーカイブの最後のページで、閉じる代わりに全画面表示を終えることを選べるようにします。
	/// </summary>
	public bool IsClosable {
		get;
		set;
	}

	/// <summary>
	/// 表示するファイルがないときに、一覧からの選択を促す案内を出すかどうかを取得または設定します。
	/// </summary>
	public bool ShowsSelectionHint {
		get;
		set;
	} = true;

	/// <summary>
	/// 全画面表示中かどうかを取得します。
	/// </summary>
	public bool IsFullScreen {
		get {
			return this._fullScreenPopup != null;
		}
	}

	/// <summary>
	/// 付けた評価を出す表示を取得します。全画面表示中は全画面側の表示です。
	/// </summary>
	public RateFeedbackOverlay ActiveRateFeedbackOverlay {
		get {
			return this._fullScreenRateFeedback ?? this.RateFeedbackView;
		}
	}

	/// <summary>
	/// 表示中の、ページをめくれるプレビュー（アーカイブ・PDF）を取得します。ほかの種類を表示している場合は <c>null</c> です。
	/// </summary>
	private IPagedPreview? ActivePagedPreview {
		get {
			return (this._fullScreenPreviewPool ?? this._normalPreviewPool).ActiveView as IPagedPreview;
		}
	}

	/// <summary>
	/// 表示されたら、ViewModel の購読を始めます。
	/// </summary>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this.SubscribeViewModel(this.ViewModel);
	}

	/// <summary>
	/// 表示されなくなったら、全画面表示を終え、プレビューを破棄します。
	/// </summary>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
		this.ExitFullScreen();
		this.SubscribeViewModel(null);
		DetailPreviewHostHelper.ClearPreviewPool(this.PreviewHost, this._normalPreviewPool);
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(MediaPreviewViewModel? oldViewModel, MediaPreviewViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this.IsLoaded) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// 表示するファイルの変更、位置を指定した表示の要求、スライドショーを購読します。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。<c>null</c> の場合は購読を解除し、プレビューを止めます。</param>
	private void SubscribeViewModel(MediaPreviewViewModel? viewModel) {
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

		viewModel.SelectedFile
			.Subscribe(file => {
				if (file != null && (file.FileModel.Changed != null || file.FileModel.ThumbnailChanged != null)) {
					// クラウドのみのファイルも表示するとダウンロードされるため、クラウドのみかどうかが変わっただけでは表示し直さない
					var lastSnapshot = DetailPreviewHostHelper.CreateSnapshot(file.FileModel) with {
						IsCloudOnly = false
					};
					var fileChangedCd = new CompositeDisposable();
					void OnSelectedFileChanged(Unit _) {
						if (!ReferenceEquals(this.ViewModel?.SelectedFile.Value, file)) {
							return;
						}
						var nextSnapshot = DetailPreviewHostHelper.CreateSnapshot(file.FileModel) with {
							IsCloudOnly = false
						};
						if (nextSnapshot == lastSnapshot) {
							return;
						}
						// まだ読み込んでいなかった動画は、開いてダウンロードが済んだところで読み込まれる。見ている途中で再生を止めないよう、表示し直さない
						var isReadWhileOpened = lastSnapshot.HealthStatus == FileHealthStatus.NotRead
							&& (this._fullScreenPreviewPool ?? this._normalPreviewPool).ActiveView is VideoDetailViewerPreviewControlView { IsOpened: true };
						lastSnapshot = nextSnapshot;
						if (isReadWhileOpened) {
							return;
						}
						this.ApplyStagingAction(this._stagingCoordinator.Reset());
						this.UpdatePreview(file, forceImmediate: true);
					}
					file.FileModel.Changed?.Subscribe(OnSelectedFileChanged).AddTo(fileChangedCd);
					file.FileModel.ThumbnailChanged?.Subscribe(OnSelectedFileChanged).AddTo(fileChangedCd);
					selectedFileChangedDisposable.Disposable = fileChangedCd;
				} else {
					selectedFileChangedDisposable.Disposable = null;
				}
				// 別のファイルに移ったら、そのファイル向けでない「指定位置から表示」の要求は取り下げる。
				// 別のビューアを上に重ねている間は、そちらが要求を扱う
				var library = viewModel.Library;
				if (viewModel.IsActive.Value && library.PendingPreviewStart.Value is { } pending && !ReferenceEquals(pending.File, file)) {
					library.PendingPreviewStart.Value = null;
				}
				this.UpdatePreview(file);
				this.TryStartPendingPreview();
			})
			.AddTo(cd);

		viewModel.Library.PendingPreviewStart
			.Subscribe(_ => this.TryStartPendingPreview())
			.AddTo(cd);

		viewModel.StartRecordingViews().AddTo(cd);

		viewModel.Slideshow.AdvanceRequested
			.Subscribe(_ => this.AdvanceSlideshow())
			.AddTo(cd);

		viewModel.Slideshow.IsRunning
			.Where(isRunning => isRunning)
			.Subscribe(_ => this.TryLeavePastEnd())
			.AddTo(cd);

		// 別の ViewModel に替わったあとも、前の ViewModel が読み込み済みのアーカイブを持ち続けないようにする
		Disposable.Create(() => viewModel.PageInfo.SetPage(null)).AddTo(cd);

		this._viewModelDisposable.Disposable = cd;
		this.UpdatePageInfo();
	}

	/// <summary>
	/// 表示中のページを、ページの情報の ViewModel に伝えます。全画面表示では情報を出さないため、通常の表示だけを対象にします。
	/// </summary>
	private void UpdatePageInfo() {
		this.ViewModel?.PageInfo.SetPage((this._normalPreviewPool.ActiveView as IPageInfoPreview)?.CurrentPage);
	}

	/// <summary>
	/// ページの情報の幅を、全体の幅に合わせて変えます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Root_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.PageInfoView.Width = Math.Min(MaxPageInfoWidth, Math.Floor(e.NewSize.Width / 2));
	}

	/// <summary>
	/// プレビュー領域の表示アイテムを更新します。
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
			&& DetailPreviewHostHelper.SupportsDeferredPreview(stagedItem.MediaType)) {
			this._promotionRenderVersion++;
			DetailPreviewHostHelper.ClearQuickThumbnail(targetThumbnail);
			this.ShowStagedPreview(targetHost, targetPool, stagedItem);
			this.StartPreviewPromotionTimer();
			return;
		}

		if (action.ClearPromotedPreview) {
			this._promotionRenderVersion++;
			this.ShowPreview(targetHost, targetPool, null);
		}

		if (action.UpdateThumbnail) {
			if (action.ThumbnailItem is { } thumbItem && DetailPreviewHostHelper.SupportsDeferredPreview(thumbItem.MediaType)) {
				DetailPreviewHostHelper.ClearQuickThumbnail(targetThumbnail);
			} else {
				DetailPreviewHostHelper.SetQuickThumbnail(targetThumbnail, action.ThumbnailItem);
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
						DetailPreviewHostHelper.ClearQuickThumbnail(targetThumbnail);
					}
				});
			}
		}

		if (action.StartTimer) {
			this.StartPreviewPromotionTimer();
		}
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
	/// 1 ページだけのアーカイブ・PDF はホイールを使わずにここへ渡すため、最後のページからさらに進む操作として扱います。
	/// </summary>
	private void FullScreenRoot_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		this.HandleStagingPreviewWheel(e);
		if (!e.Handled) {
			this.TurnPreviewPageByWheel(e);
		}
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
			pool.DeactivateCurrent(DetailPreviewHostHelper.DeactivatePreviewElement);
			return;
		}
		if (file.ShowReadErrorOverlay) {
			pool.DeactivateCurrent(DetailPreviewHostHelper.DeactivatePreviewElement);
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
			onDeactivate: DetailPreviewHostHelper.DeactivatePreviewElement,
			onActivate: element => DetailPreviewHostHelper.ActivatePreviewElement(element, file));
	}

	/// <summary>
	/// 指定したプレビューホストおよびプールに対して、軽量プレビュー（Stage 1）のみを即表示し高解像度読み込みは保留します。
	/// </summary>
	/// <param name="host">表示先の Grid ホスト。</param>
	/// <param name="pool">プレビュー View プール。</param>
	/// <param name="file">表示するファイル。</param>
	private void ShowStagedPreview(Grid host, DetailPreviewViewPool<MediaType, FrameworkElement> pool, IMediaItemViewModel file) {
		if (file.ShowReadErrorOverlay) {
			pool.DeactivateCurrent(DetailPreviewHostHelper.DeactivatePreviewElement);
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
			onDeactivate: DetailPreviewHostHelper.DeactivatePreviewElement,
			onActivate: element => DetailPreviewHostHelper.ActivateStagedPreviewElement(element, file));
	}

	/// <summary>
	/// ファイルの種類に合ったプレビュー要素を作ります。再生できるプレビューでは、再生が終わったことと開けなかったことを受け取ります。
	/// ページをめくれるプレビューでは、最後のページからさらに進もうとしたことを受け取ります。ページの情報を読み取れるプレビューでは、表示中のページが変わったことを受け取ります。
	/// </summary>
	/// <param name="file">表示するファイル。</param>
	/// <param name="host">表示先の Grid ホスト。</param>
	/// <returns>作ったプレビュー要素。</returns>
	private FrameworkElement CreatePreviewElement(IMediaItemViewModel file, Grid host) {
		var element = DetailPreviewHostHelper.CreatePreviewElement(file, host, this.Resources);
		if (element is IPlayablePreview playable) {
			playable.PlaybackEnded += this.Preview_PlaybackEnded;
			playable.PlaybackFailed += this.Preview_PlaybackFailed;
		}
		if (element is IPagedPreview paged) {
			paged.PastEnd.IsEnabled = true;
			paged.PastEnd.IsPastEndChanged += (_, _) => this.UpdatePagedEndOverlay(paged);
		}
		if (element is IPageInfoPreview pageInfo && ReferenceEquals(host, this.PreviewHost)) {
			pageInfo.CurrentPageChanged += (_, _) => this.UpdatePageInfo();
		}
		return element;
	}

	/// <summary>
	/// 動画の再生が終わったら、設定に従って、閉じるか次の動画を再生します。
	/// </summary>
	private void Preview_PlaybackEnded(object? sender, EventArgs e) {
		this.FollowVideoEndAction(sender, (viewModel, file) => viewModel.HandleVideoEnded(file));
	}

	/// <summary>
	/// 自動で移った動画を開けなかったら、その次の動画を再生します。
	/// </summary>
	private void Preview_PlaybackFailed(object? sender, EventArgs e) {
		this.FollowVideoEndAction(sender, (viewModel, file) => viewModel.HandleVideoOpenFailed(file));
	}

	/// <summary>
	/// 表示中の動画について、ViewModel が決めたことを行います。表示していないプレビューからの通知と、利用者がほかの操作をしている間は何もしません。
	/// </summary>
	/// <param name="sender">通知したプレビュー。</param>
	/// <param name="decide">次に行うことを決める処理。次の動画へ移る場合は、この中で選択が変わります。</param>
	private void FollowVideoEndAction(object? sender, Func<MediaPreviewViewModel, IMediaItemViewModel, VideoEndStep> decide) {
		if (!this.IsLoaded
			|| this.ViewModel is not { } viewModel
			|| sender is not MediaItemUserControlBase { ViewModel: { } file }
			|| !ReferenceEquals((this._fullScreenPreviewPool ?? this._normalPreviewPool).ActiveView, sender)
			|| this.IsOperatingOnFile()) {
			return;
		}
		// 移った先は待たずに本プレビューを表示する。移らなかったときは、次の選択に持ち越さない
		this._promoteNextSelectionImmediately = true;
		var step = decide(viewModel, file);
		this._promoteNextSelectionImmediately = false;
		switch (step) {
			case VideoEndStep.Close:
				this.RequestClose();
				break;
			case VideoEndStep.Play:
				if ((this._fullScreenPreviewPool ?? this._normalPreviewPool).ActiveView is IPlayablePreview playable) {
					playable.Play();
				}
				break;
			default:
				break;
		}
	}

	/// <summary>
	/// 全画面表示を終え、表示しているビューアに閉じるよう伝えます。
	/// </summary>
	private void RequestClose() {
		this.ExitFullScreen();
		this.CloseRequested?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// 最後のページからさらに進もうとしたときに、次の操作を選ぶ表示を出します。最後のページに戻ったときや、別のファイルに移ったときは消します。
	/// スライドショー中は、スライドショーの送りを優先して出しません。
	/// </summary>
	/// <param name="preview">知らせてきたプレビュー。</param>
	private void UpdatePagedEndOverlay(IPagedPreview preview) {
		if (!preview.PastEnd.IsPastEnd) {
			this.HidePagedEndOverlay();
			return;
		}
		if (!this.IsLoaded
			|| this.ViewModel is not { Slideshow.IsRunning.Value: false } viewModel
			|| !ReferenceEquals(this.ActivePagedPreview, preview)) {
			preview.PastEnd.Leave();
			return;
		}
		var overlay = this._fullScreenPagedEndOverlay ?? this.PagedEndView;
		overlay.Show(
			Path.GetFileName(viewModel.GetNextPagedFile()?.FilePath),
			canClose: this.IsClosable,
			canExitFullScreen: !this.IsClosable && this.IsFullScreen);
		// 詳細ペインなどに入力している途中でホイールを回したときは、入力を続けられるようにする
		if (!KeyboardInputHelper.IsTextInput(FocusManager.GetFocusedElement(this.XamlRoot))) {
			overlay.FocusFirstChoice();
		}
	}

	/// <summary>
	/// 最後のページで次の操作を選ぶ表示を消します。その中にフォーカスがあれば、先にビューアへ戻します。
	/// </summary>
	private void HidePagedEndOverlay() {
		var overlay = this._fullScreenPagedEndOverlay ?? this.PagedEndView;
		if (overlay.ContainsFocus) {
			if (this._fullScreenRoot is { } root) {
				root.Focus(FocusState.Programmatic);
			} else {
				this.FocusReturnRequested?.Invoke(this, EventArgs.Empty);
			}
		}
		overlay.Hide();
	}

	/// <summary>
	/// 最後のページで次の操作を選ぶ表示を出していれば、消して最後のページに戻ります。
	/// </summary>
	/// <returns>表示を消した場合は <c>true</c>。</returns>
	public bool TryLeavePastEnd() {
		if (this.ActivePagedPreview is not { PastEnd: { IsPastEnd: true } pastEnd }) {
			return false;
		}
		pastEnd.Leave();
		return true;
	}

	/// <summary>
	/// 最後のページで次のファイルを開くことを選んだら、一覧の並びで次の PDF・アーカイブへ移ります。
	/// </summary>
	private void PagedEndView_NextRequested(object? sender, EventArgs e) {
		// 移った先は待たずに本プレビューを表示する。移らなかったときは、次の選択に持ち越さない
		this._promoteNextSelectionImmediately = true;
		var moved = this.ViewModel?.MoveToNextPagedFile() == true;
		this._promoteNextSelectionImmediately = false;
		if (!moved) {
			this.TryLeavePastEnd();
		}
	}

	/// <summary>
	/// 最後のページで閉じることを選んだら、全画面表示と、閉じられるビューアを閉じます。
	/// </summary>
	private void PagedEndView_CloseRequested(object? sender, EventArgs e) {
		this.RequestClose();
	}

	/// <summary>
	/// 最後のページに戻ることを選んだら、表示を消します。
	/// </summary>
	private void PagedEndView_BackRequested(object? sender, EventArgs e) {
		this.TryLeavePastEnd();
	}

	/// <summary>
	/// 次の操作を選ぶ表示の上でも、ホイールで前のページに戻れるようにします。
	/// </summary>
	private void PagedEndView_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		this.TurnPreviewPageByWheel(e);
	}

	/// <summary>
	/// ページをめくれるプレビュー（アーカイブ・PDF）を表示中なら、ホイールの回転をページをめくる操作として渡します。
	/// </summary>
	/// <param name="e">ホイールのイベント引数。</param>
	private void TurnPreviewPageByWheel(PointerRoutedEventArgs e) {
		if (this.ActivePagedPreview is { } paged) {
			e.Handled = true;
			paged.TurnByWheel(e.GetCurrentPoint(this).Properties.MouseWheelDelta);
		}
	}

	/// <summary>
	/// 利用者が表示中のファイルを操作している途中かどうかを判定します。メニューやダイアログを開いている間と、詳細ペインに入力している間です。
	/// この間に別のファイルへ移ると、操作や入力の続きがそのファイルに対するものになってしまいます。
	/// </summary>
	/// <returns>操作している途中の場合は <c>true</c>。</returns>
	private bool IsOperatingOnFile() {
		if (KeyboardInputHelper.HasOpenPopup(this.XamlRoot, this._fullScreenPopup)) {
			return true;
		}
		return FocusManager.GetFocusedElement(this.XamlRoot) is DependencyObject focused
			&& KeyboardInputHelper.IsTextInput(focused)
			&& focused.FindAscendant<DetailSelector>() is not null;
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
	/// プレビューのキー操作。← → で前後のファイルへ移り、PageUp / PageDown でアーカイブと PDF のページをめくり、数字キーで評価を付け、F でお気に入りを切り替えます。
	/// 最後のページで次の操作を選ぶ表示を出している間は、Esc で消します。
	/// 表示するビューアの KeyDown から呼び出します。入力欄など、キーを自分で処理する要素にフォーカスがある場合はその処理を優先します。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	public void HandleKeyDown(KeyRoutedEventArgs e) {
		if (e.Handled || KeyboardInputHelper.IsModifierKeyDown() || this.TryHandleRateKey(e) || this.TryHandleFavoriteKey(e)) {
			return;
		}
		switch (e.Key) {
			case VirtualKey.Left:
				this.ViewModel?.MoveSelection(-1);
				e.Handled = true;
				break;
			case VirtualKey.Right:
				this.ViewModel?.MoveSelection(1);
				e.Handled = true;
				break;
			case VirtualKey.PageUp or VirtualKey.PageDown:
				e.Handled = this.MovePreviewPage(e.Key == VirtualKey.PageDown ? 1 : -1, e.KeyStatus.WasKeyDown);
				break;
			case VirtualKey.Escape:
				e.Handled = this.TryLeavePastEnd();
				break;
			default:
				break;
		}
	}

	/// <summary>
	/// 押されたキーが評価を付けるキーのとき、表示中のファイルに評価を付けて結果を表示します。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	/// <returns>評価を付けた場合は <c>true</c>。</returns>
	private bool TryHandleRateKey(KeyRoutedEventArgs e) {
		if (KeyboardInputHelper.GetPressedRate(e, this.XamlRoot, this._fullScreenPopup) is not { } rate
			|| this.ViewModel?.ApplyRate(rate) is not { } feedback) {
			return false;
		}
		e.Handled = true;
		this.ActiveRateFeedbackOverlay.Show(feedback);
		return true;
	}

	/// <summary>
	/// 押されたキーがお気に入りを切り替えるキー（F）のとき、表示中のファイルのお気に入りを切り替えて結果を表示します。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	/// <returns>お気に入りを切り替えた場合は <c>true</c>。</returns>
	private bool TryHandleFavoriteKey(KeyRoutedEventArgs e) {
		if (!KeyboardInputHelper.IsFavoriteKey(e, this.XamlRoot, this._fullScreenPopup)
			|| this.ViewModel?.ToggleFavorite() is not { } feedback) {
			return false;
		}
		e.Handled = true;
		this.ActiveRateFeedbackOverlay.Show(feedback);
		return true;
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
	/// どのペインにフォーカスがあっても有効にするキーボードショートカット（F11 / F5）を今受け付けてよいかどうかを判定します。
	/// アンロード中・別のビューアを上に重ねている間・全画面表示中・表示するファイルがないとき・ダイアログやメニュー等のポップアップ表示中は対象外とします。
	/// </summary>
	/// <returns>ショートカットを受け付けてよい場合は <c>true</c>。</returns>
	private bool CanHandleGlobalViewerShortcut() {
		return this.IsLoaded
			&& this._fullScreenPopup == null
			&& this.ViewModel is { CanOperate: true }
			&& this.XamlRoot != null
			&& !KeyboardInputHelper.HasOpenPopup(this.XamlRoot);
	}

	/// <summary>
	/// Shift + ← / → で、表示中の動画の再生位置を 5 秒戻す・進めます。Space で再生と一時停止、M で音の有無を切り替え、「,」「.」で 1 コマ戻す・進めます。
	/// サムネイル列や動画プレイヤーが同じキーを使う前に受け取れるよう、表示するビューアの PreviewKeyDown から呼び出します。入力欄にフォーカスがあるときは何もしません。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	public void HandlePreviewKeyDown(KeyRoutedEventArgs e) {
		if (e.Handled || KeyboardInputHelper.IsTextInput(e.OriginalSource)) {
			return;
		}
		if (this.TrySkipPreview(e) || this.TryHandleVideoKey(e)) {
			e.Handled = true;
		}
	}

	/// <summary>
	/// 動画を表示中なら、Space で再生と一時停止、M で音の有無を切り替え、「,」「.」で 1 コマ戻す・進めます。
	/// ボタンにフォーカスがあるときの Space は、ボタンを押す操作を優先します。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	/// <returns>操作を受け付けた場合は <c>true</c>。</returns>
	private bool TryHandleVideoKey(KeyRoutedEventArgs e) {
		if (e.Key is not (VirtualKey.Space or VirtualKey.M or KeyboardInputHelper.CommaKey or KeyboardInputHelper.PeriodKey)
			|| (e.Key == VirtualKey.Space && e.OriginalSource is ButtonBase)
			|| KeyboardInputHelper.IsTextInput(e.OriginalSource)
			|| KeyboardInputHelper.IsModifierKeyDown()) {
			return false;
		}
		this.PromoteStagingVideo();
		var activeView = (this._fullScreenPreviewPool ?? this._normalPreviewPool).ActiveView;
		if (e.Key is KeyboardInputHelper.CommaKey or KeyboardInputHelper.PeriodKey) {
			return activeView is ISeekablePreview seekable && seekable.StepFrame(e.Key == KeyboardInputHelper.PeriodKey);
		}
		if (activeView is not IPlayablePreview playable) {
			return false;
		}
		// 押しっぱなしで、切り替えを繰り返さないようにする
		if (!e.KeyStatus.WasKeyDown) {
			if (e.Key == VirtualKey.Space) {
				playable.TogglePlayPause();
			} else {
				playable.ToggleMute();
			}
		}
		return true;
	}

	/// <summary>
	/// 高速送り用の仮表示の動画を、操作できるよう、すぐに本表示へ切り替えます。
	/// </summary>
	private void PromoteStagingVideo() {
		if (this._stagingCoordinator.IsStaging && this._stagingCoordinator.CurrentItem?.MediaType == MediaType.Video) {
			this.PromotePreviewImmediately();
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
			|| viewModel.Library.PendingPreviewStart.Value is not { } request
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
			viewModel.Library.PendingPreviewStart.Value = null;
			seekable.PlayFrom(time);
		} else if (request.Position.Entry is { } entry) {
			if (activePool.ActiveView is not IPagedPreview paged) {
				return;
			}
			viewModel.Library.PendingPreviewStart.Value = null;
			paged.ShowEntry(entry);
		} else if (request.Position.Page is { } page) {
			if (activePool.ActiveView is not IPagedPreview paged) {
				return;
			}
			viewModel.Library.PendingPreviewStart.Value = null;
			paged.ShowPage(page);
		} else {
			// プレビューで扱える位置がない要求は、残しておいても実行できないため取り下げる
			viewModel.Library.PendingPreviewStart.Value = null;
		}
	}

	/// <summary>
	/// 再生位置を動かせるプレビュー（動画）を表示中なら、5 秒戻す・進めます。
	/// </summary>
	/// <param name="backward">戻す場合は <c>true</c>。</param>
	/// <returns>プレビューが操作を受け付けた場合は true。</returns>
	private bool SkipPreview(bool backward) {
		this.PromoteStagingVideo();
		var activePool = this._fullScreenPreviewPool ?? this._normalPreviewPool;
		var delta = backward ? -PreviewSkipStep : PreviewSkipStep;
		return activePool.ActiveView is ISeekablePreview seekable && seekable.SkipBy(delta);
	}

	/// <summary>
	/// Shift + ← / → のアクセラレータ。フォーカスがビューアの外（サイドバーなど）にあっても動画を 5 秒戻す・進めます。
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
	/// <param name="isContinued">キーの押しっぱなしによる繰り返しかどうか。</param>
	/// <returns>ページをめくれるプレビューが操作を受け付けた場合は true。</returns>
	private bool MovePreviewPage(int delta, bool isContinued) {
		if (this._stagingCoordinator.IsStaging && this._stagingCoordinator.CurrentItem?.MediaType is MediaType.Archive or MediaType.Pdf) {
			this.PromotePreviewImmediately();
		}
		return this.ActivePagedPreview is { } paged && paged.MovePage(delta, isContinued);
	}

	/// <summary>
	/// 全画面表示中のキー操作。← → で前後のファイルへ移り、Shift + ← → で動画を 5 秒戻す・進め、PageUp / PageDown でアーカイブと PDF のページをめくり、F5 でスライドショー、数字キーで評価を付け、F でお気に入りを切り替え、F11 または Esc で全画面表示を終えます。
	/// 最後のページで次の操作を選ぶ表示を出している間の Esc は、その表示だけを消します。
	/// </summary>
	private void FullScreenRoot_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key == VirtualKey.Escape && (this.TryLeavePastEnd() || e.KeyStatus.WasKeyDown)) {
			// 表示を Esc で消したとき、押しっぱなしで続けて全画面表示まで終えないようにする
			e.Handled = true;
			return;
		}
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
		this.HandleKeyDown(e);
		if (!e.Handled && e.Key == VirtualKey.F5 && !KeyboardInputHelper.IsModifierKeyDown()) {
			this.StartSlideshow();
			e.Handled = true;
		}
	}

	/// <summary>
	/// スライドショー中の Space で、一時停止と再開を切り替えます。ほかのときは、動画を操作するキーとして扱います。
	/// 映像をクリックしたあとは動画プレイヤーが Space を再生 / 一時停止に使うため、先に受け取れるトンネルイベントで処理します。操作バーのボタンと入力欄では、それぞれの操作を優先します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">キー入力のイベント引数。</param>
	private void FullScreenRoot_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Handled) {
			return;
		}
		if (e.Key != VirtualKey.Space || this.ViewModel?.Slideshow is not { IsRunning.Value: true } slideshow) {
			e.Handled = this.TryHandleVideoKey(e);
			return;
		}
		if (e.OriginalSource is ButtonBase || KeyboardInputHelper.IsTextInput(e.OriginalSource) || KeyboardInputHelper.IsModifierKeyDown()) {
			return;
		}
		slideshow.TogglePause();
		this._slideshowBar?.Reveal();
		e.Handled = true;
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
		if (this.ViewModel is not { CanOperate: true } vm) {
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
		// 送った先は待たずに本プレビューを表示する。別のファイルに進まなかったときは、次の選択に持ち越さない
		this._promoteNextSelectionImmediately = true;
		if (this.ViewModel?.AdvanceSlideshow(Random.Shared) != true) {
			this._promoteNextSelectionImmediately = false;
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
		var pagedEndOverlay = new PagedEndOverlay();
		pagedEndOverlay.NextRequested += this.PagedEndView_NextRequested;
		pagedEndOverlay.CloseRequested += this.PagedEndView_CloseRequested;
		pagedEndOverlay.BackRequested += this.PagedEndView_BackRequested;
		pagedEndOverlay.PointerWheelChanged += this.PagedEndView_PointerWheelChanged;
		root.Children.Add(quickThumbnailBackdrop);
		root.Children.Add(fullScreenPreviewHost);
		root.Children.Add(pagedEndOverlay);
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
		this._fullScreenPagedEndOverlay = pagedEndOverlay;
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
			DetailPreviewHostHelper.ClearPreviewPool(this._fullScreenPreviewHost, this._fullScreenPreviewPool);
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
		this._fullScreenPagedEndOverlay = null;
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
			this.FocusReturnRequested?.Invoke(this, EventArgs.Empty);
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
}

/// <summary>
/// MediaPreviewView の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class MediaPreviewViewUserControl : UserControlBase<MediaPreviewViewModel>;