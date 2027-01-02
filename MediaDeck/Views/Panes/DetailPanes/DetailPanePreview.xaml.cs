using System.Globalization;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using MediaDeck.MediaItemTypes.UI.Video.Views;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

using MediaItemUserControlBase = MediaDeck.MediaItemTypes.UI.Base.Views.UserControlBase<MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels.IMediaItemViewModel>;

namespace MediaDeck.Views.Panes.DetailPanes;

/// <summary>
/// 右ペインの詳細ペイン内に表示するプレビューコントロール。
/// 単一選択時は詳細ビューアと同じ操作できるプレビューを表示し、複数選択時は先頭最大 3 件のサムネイルを重ねて表示します。
/// </summary>
public sealed partial class DetailPanePreview {
	private static readonly TimeSpan PreviewSkipStep = TimeSpan.FromSeconds(5);
	private const double HeightChangeTolerance = 1.0;

	private readonly SerialDisposable _viewModelDisposable = new();
	private readonly SerialDisposable _singleFileChangedDisposable = new();
	private readonly SerialDisposable _multiFilesChangedDisposable = new();
	private readonly DetailPreviewStagingCoordinator _stagingCoordinator = new();
	private readonly DetailPreviewViewPool<MediaType, FrameworkElement> _previewPool = new();
	private Microsoft.UI.Dispatching.DispatcherQueueTimer? _previewPromotionTimer;
	private long _promotionRenderVersion;
	private IMediaItemViewModel? _currentSingleItem;
	private IMediaItemViewModel[] _lastMultiItems = [];
	private int _multiCardCount;
	private double _appliedFrameHeight;

	/// <summary>
	/// <see cref="DetailPanePreview"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DetailPanePreview() {
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// 表示されたときに ViewModel の購読を始め、幅に合わせた高さを反映します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this.UpdateFrameHeight(this.PreviewFrame.ActualWidth);
		this.SubscribeViewModel(this.ViewModel);
	}

	/// <summary>
	/// 表示されなくなったときに購読を解除し、再生・読み込みを停止してキャッシュ済みプレビューを解放します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
		this._viewModelDisposable.Disposable = null;
		this.DeactivateAll();
		DetailPreviewHostHelper.ClearPreviewPool(this.PreviewHost, this._previewPool);
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(PropertiesDetailViewModel? oldViewModel, PropertiesDetailViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (this.IsLoaded) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	/// <summary>
	/// プレビューの有効状態と対象ファイルを購読し、表示を切り替えます。
	/// </summary>
	/// <param name="viewModel">購読対象の ViewModel。</param>
	private void SubscribeViewModel(PropertiesDetailViewModel? viewModel) {
		if (viewModel is null) {
			this._viewModelDisposable.Disposable = null;
			this.DeactivateAll();
			return;
		}

		this._viewModelDisposable.Disposable = viewModel.IsPreviewActive
			.CombineLatest(viewModel.PreviewItems, (isActive, items) => (IsActive: isActive, Items: items))
			.Subscribe(state => this.UpdatePreviewState(state.IsActive, state.Items));
	}

	/// <summary>
	/// 有効状態と選択件数に応じて、単一プレビュー・複数選択の重ね表示・非アクティブ状態を切り替えます。
	/// </summary>
	/// <param name="isActive">プレビューを動かしてよいかどうか。</param>
	/// <param name="items">選択中のファイル。</param>
	private void UpdatePreviewState(bool isActive, IMediaItemViewModel[] items) {
		if (!isActive || items.Length == 0) {
			this.DeactivateAll();
			return;
		}

		if (items.Length == 1) {
			var item = items[0];
			if (DetailPreviewHostHelper.IsMediaItemDisposed(item)) {
				this.DeactivateAll();
				return;
			}
			this.ClearMultiPreview();
			this.SinglePreviewArea.Visibility = Visibility.Visible;
			this.ShowSingleItem(item);
			return;
		}

		this.ResetSinglePreview();
		this.ShowMultiItems(items);
	}

	/// <summary>
	/// 単一プレビューと複数選択の重ね表示をすべて停止・消去します。
	/// </summary>
	private void DeactivateAll() {
		this.ResetSinglePreview();
		this.ClearMultiPreview();
	}

	/// <summary>
	/// 単一選択のファイルを表示します。評価・タグ・説明文などプレビューと無関係な変更では再読み込みしません。
	/// </summary>
	/// <param name="item">表示対象のファイル。</param>
	private void ShowSingleItem(IMediaItemViewModel item) {
		if (ReferenceEquals(this._currentSingleItem, item)) {
			return;
		}

		this._currentSingleItem = item;
		this.SubscribeSingleItemChanges(item);
		this.SelectSingleItem(item, forceImmediate: false);
	}

	/// <summary>
	/// 単一選択のファイルを選び、プレビューを始めます。
	/// クラウドのみのファイルは、選ぶだけでダウンロードが始まらないように、作成済みのサムネイルだけを表示します。
	/// </summary>
	/// <param name="item">表示対象のファイル。</param>
	/// <param name="forceImmediate">待たずに本プレビューを表示するかどうか。</param>
	private void SelectSingleItem(IMediaItemViewModel item, bool forceImmediate) {
		if (!item.IsCloudOnlyMarkVisible.Value || item.ShowReadErrorOverlay) {
			this.CloudOnlyPreviewOverlay.Visibility = Visibility.Collapsed;
			this.ApplyStagingAction(this._stagingCoordinator.Select(item, forceImmediate));
			return;
		}

		this.ApplyStagingAction(this._stagingCoordinator.Reset());
		// 直前のファイルの本プレビューが残っていると、遅れて届く処理でサムネイルが消えるため、世代を進める
		this._promotionRenderVersion++;
		DetailPreviewHostHelper.SetQuickThumbnail(this.QuickThumbnailImage, item);
		this.CloudOnlyPreviewOverlay.Visibility = item.IsCloudOnlyPlaceholderVisible.Value ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 単一選択中のファイルの変更を購読し、プレビューに影響する変化があったときだけ再描画します。
	/// </summary>
	/// <param name="item">購読対象のファイル。</param>
	private void SubscribeSingleItemChanges(IMediaItemViewModel item) {
		var model = item.FileModel;
		if (model.Changed is null && model.ThumbnailChanged is null) {
			this._singleFileChangedDisposable.Disposable = null;
			return;
		}

		var lastSnapshot = DetailPreviewHostHelper.CreateSnapshot(model);
		var cd = new CompositeDisposable();
		void OnChanged(Unit _) {
			if (!ReferenceEquals(this._currentSingleItem, item) || DetailPreviewHostHelper.IsMediaItemDisposed(item)) {
				return;
			}
			var nextSnapshot = DetailPreviewHostHelper.CreateSnapshot(model);
			if (nextSnapshot == lastSnapshot) {
				return;
			}
			lastSnapshot = nextSnapshot;
			this.ApplyStagingAction(this._stagingCoordinator.Reset());
			this.SelectSingleItem(item, forceImmediate: true);
		}

		model.Changed?.Subscribe(OnChanged).AddTo(cd);
		model.ThumbnailChanged?.Subscribe(OnChanged).AddTo(cd);
		this._singleFileChangedDisposable.Disposable = cd;
	}

	/// <summary>
	/// 単一プレビューを停止・リセットします（キャッシュ済みコントロール自体はアンロード時まで保持します）。
	/// </summary>
	private void ResetSinglePreview() {
		this._singleFileChangedDisposable.Disposable = null;
		this._currentSingleItem = null;
		this.StopPreviewPromotionTimer();
		this._promotionRenderVersion++;
		this.ApplyStagingAction(this._stagingCoordinator.Reset());
		this.SinglePreviewArea.Visibility = Visibility.Collapsed;
	}

	/// <summary>
	/// ステージング状態遷移のアクションを単一プレビュー UI へ適用します。
	/// </summary>
	/// <param name="action">適用するアクション。</param>
	private void ApplyStagingAction(DetailPreviewAction action) {
		if (action.CancelTimer) {
			this.StopPreviewPromotionTimer();
		}

		if (action.StartTimer
			&& action.ThumbnailItem is { } stagedItem
			&& DetailPreviewHostHelper.SupportsDeferredPreview(stagedItem.MediaType)) {
			this._promotionRenderVersion++;
			DetailPreviewHostHelper.ClearQuickThumbnail(this.QuickThumbnailImage);
			this.ShowStagedPreview(stagedItem);
			this.StartPreviewPromotionTimer();
			return;
		}

		if (action.ClearPromotedPreview) {
			this._promotionRenderVersion++;
			this.ShowPreview(null);
		}

		if (action.UpdateThumbnail) {
			if (action.ThumbnailItem is { } thumbItem && DetailPreviewHostHelper.SupportsDeferredPreview(thumbItem.MediaType)) {
				DetailPreviewHostHelper.ClearQuickThumbnail(this.QuickThumbnailImage);
			} else {
				DetailPreviewHostHelper.SetQuickThumbnail(this.QuickThumbnailImage, action.ThumbnailItem);
			}
		}

		if (action.PromoteItem is { } promotedItem) {
			if (this._previewPool.ActiveView is IDeferredDetailPreview deferred
				&& this._previewPool.ActiveView is MediaItemUserControlBase activeControl
				&& ReferenceEquals(activeControl.ViewModel, promotedItem)) {
				deferred.PromotePreview();
			} else {
				this.ShowPreview(promotedItem);
				var version = ++this._promotionRenderVersion;
				this.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => {
					if (this._promotionRenderVersion == version && !this._stagingCoordinator.IsStaging) {
						DetailPreviewHostHelper.ClearQuickThumbnail(this.QuickThumbnailImage);
					}
				});
			}
		}

		if (action.StartTimer) {
			this.StartPreviewPromotionTimer();
		}
	}

	/// <summary>
	/// ファイル種別に応じた本プレビューを表示します。
	/// </summary>
	/// <param name="file">表示対象のファイル。null の場合は非アクティブ化します。</param>
	private void ShowPreview(IMediaItemViewModel? file) {
		if (file is null || DetailPreviewHostHelper.IsMediaItemDisposed(file)) {
			this.HideReadErrorPreviewOverlay();
			this._previewPool.DeactivateCurrent(DetailPreviewHostHelper.DeactivatePreviewElement);
			return;
		}
		if (file.ShowReadErrorOverlay) {
			this._previewPool.DeactivateCurrent(DetailPreviewHostHelper.DeactivatePreviewElement);
			this.ReadErrorPreviewOverlay.Visibility = Visibility.Visible;
			return;
		}
		this.HideReadErrorPreviewOverlay();

		this._previewPool.Activate(
			file.MediaType,
			factory: () => this.CreatePreviewElement(file),
			onAdded: element => {
				element.Visibility = Visibility.Collapsed;
				this.PreviewHost.Children.Add(element);
			},
			onDeactivate: DetailPreviewHostHelper.DeactivatePreviewElement,
			onActivate: element => DetailPreviewHostHelper.ActivatePreviewElement(element, file));
	}

	/// <summary>
	/// 軽量プレビュー（Stage 1）のみを即表示し、高解像度読み込みは保留します。
	/// </summary>
	/// <param name="file">表示対象のファイル。</param>
	private void ShowStagedPreview(IMediaItemViewModel file) {
		if (DetailPreviewHostHelper.IsMediaItemDisposed(file)) {
			this.HideReadErrorPreviewOverlay();
			this._previewPool.DeactivateCurrent(DetailPreviewHostHelper.DeactivatePreviewElement);
			return;
		}
		if (file.ShowReadErrorOverlay) {
			this._previewPool.DeactivateCurrent(DetailPreviewHostHelper.DeactivatePreviewElement);
			this.ReadErrorPreviewOverlay.Visibility = Visibility.Visible;
			return;
		}
		this.HideReadErrorPreviewOverlay();

		this._previewPool.Activate(
			file.MediaType,
			factory: () => this.CreatePreviewElement(file),
			onAdded: element => {
				element.Visibility = Visibility.Collapsed;
				this.PreviewHost.Children.Add(element);
			},
			onDeactivate: DetailPreviewHostHelper.DeactivatePreviewElement,
			onActivate: element => DetailPreviewHostHelper.ActivateStagedPreviewElement(element, file));
	}

	/// <summary>
	/// 詳細ペイン用のプレビュー要素を生成します。動画は操作ボタンを出さず、シークバーだけを表示します。
	/// </summary>
	/// <param name="file">対象のファイル。</param>
	/// <returns>生成されたプレビュー要素。</returns>
	private FrameworkElement CreatePreviewElement(IMediaItemViewModel file) {
		var element = DetailPreviewHostHelper.CreatePreviewElement(file, this.PreviewHost, this.Resources);
		if (element is VideoDetailViewerPreviewControlView videoPreview) {
			videoPreview.IsSeekBarOnly = true;
		}
		return element;
	}

	/// <summary>
	/// 読み込みエラー表示オーバーレイを非表示にします。
	/// </summary>
	private void HideReadErrorPreviewOverlay() {
		this.ReadErrorPreviewOverlay.Visibility = Visibility.Collapsed;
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
	/// 複数選択時に、先頭最大 3 件のサムネイルを重ねたカード表示と件数バッジを更新します。
	/// </summary>
	/// <param name="items">選択中のファイル。</param>
	private void ShowMultiItems(IMediaItemViewModel[] items) {
		var previewItems = items.Take(3).ToArray();
		this.MultiCountBadgeText.Text = items.Length.ToString("N0", CultureInfo.CurrentCulture);
		this._multiCardCount = previewItems.Length;
		this.MultiPreviewArea.Visibility = Visibility.Visible;

		var isSameCards = this._lastMultiItems.Length == previewItems.Length
			&& this._lastMultiItems.Zip(previewItems).All(pair => ReferenceEquals(pair.First, pair.Second));
		if (!isSameCards) {
			this._lastMultiItems = previewItems;
			this.ApplyMultiCardThumbnails(previewItems);
			this.SubscribeMultiItemChanges(previewItems);
		}
		this.UpdateStackCardLayout();
	}

	/// <summary>
	/// 重ね表示カードの画像（最大 3 枚）を設定します。
	/// </summary>
	/// <param name="previewItems">先頭から最大 3 件のファイル。</param>
	private void ApplyMultiCardThumbnails(IMediaItemViewModel[] previewItems) {
		this.StackCardBack.Visibility = previewItems.Length >= 3 ? Visibility.Visible : Visibility.Collapsed;
		this.StackCardMiddle.Visibility = previewItems.Length >= 2 ? Visibility.Visible : Visibility.Collapsed;
		this.StackCardFront.Visibility = previewItems.Length >= 1 ? Visibility.Visible : Visibility.Collapsed;

		DetailPreviewHostHelper.SetThumbnail(this.StackImageFront, this.StackBackdropFront, previewItems.ElementAtOrDefault(0));
		DetailPreviewHostHelper.SetThumbnail(this.StackImageMiddle, this.StackBackdropMiddle, previewItems.ElementAtOrDefault(1));
		DetailPreviewHostHelper.SetThumbnail(this.StackImageBack, this.StackBackdropBack, previewItems.ElementAtOrDefault(2));
	}

	/// <summary>
	/// 重ね表示カードの対象ファイルのサムネイル変更を購読し、再生成時にカード画像を更新します。
	/// </summary>
	/// <param name="previewItems">先頭から最大 3 件のファイル。</param>
	private void SubscribeMultiItemChanges(IMediaItemViewModel[] previewItems) {
		var cd = new CompositeDisposable();
		foreach (var item in previewItems) {
			if (DetailPreviewHostHelper.IsMediaItemDisposed(item)) {
				continue;
			}
			try {
				item.ThumbnailFilePath
					.Skip(1)
					.Subscribe(_ => {
						if (this.IsLoaded && this._lastMultiItems.Length > 0) {
							this.ApplyMultiCardThumbnails(this._lastMultiItems);
						}
					})
					.AddTo(cd);
			} catch (ObjectDisposedException) {
				// 破棄済みのアイテムは購読しない
			}
		}
		this._multiFilesChangedDisposable.Disposable = cd;
	}

	/// <summary>
	/// 複数選択の重ね表示をクリアして非表示にします。
	/// </summary>
	private void ClearMultiPreview() {
		this._multiFilesChangedDisposable.Disposable = null;
		this._lastMultiItems = [];
		this._multiCardCount = 0;
		this.StackImageBack.Source = null;
		this.StackImageMiddle.Source = null;
		this.StackImageFront.Source = null;
		this.StackCardBack.Visibility = Visibility.Collapsed;
		this.StackCardMiddle.Visibility = Visibility.Collapsed;
		this.StackCardFront.Visibility = Visibility.Collapsed;
		this.MultiPreviewArea.Visibility = Visibility.Collapsed;
	}

	/// <summary>
	/// 複数選択領域の大きさに応じて、重ね表示カードのサイズと傾きを更新します。
	/// </summary>
	private void UpdateStackCardLayout() {
		var width = this.MultiPreviewArea.ActualWidth;
		var height = this.MultiPreviewArea.ActualHeight;
		if (width <= 0 || height <= 0 || this._multiCardCount < 2) {
			return;
		}

		var cardSize = Math.Clamp(Math.Min(width, height) * 0.68, 64, 240);
		this.StackCardBack.Width = cardSize;
		this.StackCardBack.Height = cardSize;
		this.StackCardMiddle.Width = cardSize;
		this.StackCardMiddle.Height = cardSize;
		this.StackCardFront.Width = cardSize;
		this.StackCardFront.Height = cardSize;

		if (this._multiCardCount >= 3) {
			this.StackCardBackTransform.Rotation = 8;
			this.StackCardBackTransform.TranslateX = cardSize * 0.14;
			this.StackCardBackTransform.TranslateY = -cardSize * 0.04;
			this.StackCardBackTransform.ScaleX = 0.94;
			this.StackCardBackTransform.ScaleY = 0.94;

			this.StackCardMiddleTransform.Rotation = -7;
			this.StackCardMiddleTransform.TranslateX = -cardSize * 0.12;
			this.StackCardMiddleTransform.TranslateY = cardSize * 0.02;
			this.StackCardMiddleTransform.ScaleX = 0.97;
			this.StackCardMiddleTransform.ScaleY = 0.97;

			this.StackCardFrontTransform.Rotation = 0;
			this.StackCardFrontTransform.TranslateX = 0;
			this.StackCardFrontTransform.TranslateY = 0;
			this.StackCardFrontTransform.ScaleX = 1;
			this.StackCardFrontTransform.ScaleY = 1;
		} else {
			this.StackCardMiddleTransform.Rotation = -7;
			this.StackCardMiddleTransform.TranslateX = -cardSize * 0.08;
			this.StackCardMiddleTransform.TranslateY = -cardSize * 0.03;
			this.StackCardMiddleTransform.ScaleX = 0.95;
			this.StackCardMiddleTransform.ScaleY = 0.95;

			this.StackCardFrontTransform.Rotation = 0;
			this.StackCardFrontTransform.TranslateX = cardSize * 0.04;
			this.StackCardFrontTransform.TranslateY = cardSize * 0.02;
			this.StackCardFrontTransform.ScaleX = 1;
			this.StackCardFrontTransform.ScaleY = 1;
		}
	}

	/// <summary>
	/// プレビュー枠の幅が変わったときに、枠の高さを更新します。
	/// </summary>
	private void PreviewFrame_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.UpdateFrameHeight(e.NewSize.Width);
	}

	/// <summary>
	/// 幅から枠の高さを計算して反映します。ファイル切り替えで下のプロパティ欄が動かないよう、幅だけで高さを決めます。
	/// </summary>
	/// <param name="width">枠の幅。</param>
	private void UpdateFrameHeight(double width) {
		if (!double.IsFinite(width) || width <= 0) {
			return;
		}
		var targetHeight = DetailSelectorViewModel.CalculatePreviewHeight(width);
		if (Math.Abs(this._appliedFrameHeight - targetHeight) < HeightChangeTolerance) {
			return;
		}
		this._appliedFrameHeight = targetHeight;
		this.PreviewFrame.Height = targetHeight;
	}

	/// <summary>
	/// 内側のプレビュー領域のクリップ範囲をサイズに合わせます。
	/// </summary>
	private void PreviewClipHost_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.PreviewClipHost.Clip = new RectangleGeometry {
			Rect = new Rect(0, 0, e.NewSize.Width, e.NewSize.Height),
		};
	}

	/// <summary>
	/// 複数選択領域のサイズが変わったときに、カードの大きさと配置を更新します。
	/// </summary>
	private void MultiPreviewArea_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.UpdateStackCardLayout();
	}

	/// <summary>
	/// 単一プレビュー内の操作ボタン以外がクリックされたときにフォーカスを受け取り、キーボード操作を使えるようにします。
	/// </summary>
	private void SinglePreviewArea_PointerPressed(object sender, PointerRoutedEventArgs e) {
		if (!IsInsideInteractiveControl(e.OriginalSource as DependencyObject, this.SinglePreviewArea)) {
			this.SinglePreviewArea.Focus(FocusState.Pointer);
		}
	}

	/// <summary>
	/// 操作対象がボタン・スライダー・入力欄の内部かどうかを判定します。
	/// </summary>
	/// <param name="source">操作された要素。</param>
	/// <param name="boundary">探索を止める親要素。</param>
	/// <returns>操作コントロールの内部にある場合は <c>true</c>。</returns>
	private static bool IsInsideInteractiveControl(DependencyObject? source, DependencyObject boundary) {
		for (var current = source; current is not null && !ReferenceEquals(current, boundary); current = VisualTreeHelper.GetParent(current)) {
			if (current is ButtonBase or RangeBase or TextBox) {
				return true;
			}
		}
		return false;
	}

	/// <summary>
	/// 昇格待機中の画像に対するホイール操作では、即座に本プレビューへ昇格させます。
	/// </summary>
	private void SinglePreviewArea_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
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
	/// 昇格待機中の画像に対するダブルタップでは、即座に本プレビューへ昇格させます。
	/// </summary>
	private void SinglePreviewArea_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		if (this._stagingCoordinator.IsStaging && this._stagingCoordinator.CurrentItem?.MediaType == MediaType.Image) {
			this.PromotePreviewImmediately();
		}
	}

	/// <summary>
	/// Shift + ← / → で表示中の動画を 5 秒戻す・進めます。
	/// </summary>
	private void SinglePreviewArea_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Handled || e.OriginalSource is TextBox) {
			return;
		}
		if (e.Key is VirtualKey.Left or VirtualKey.Right
			&& IsKeyDown(VirtualKey.Shift)
			&& !IsKeyDown(VirtualKey.Control)
			&& !IsKeyDown(VirtualKey.Menu)
			&& this.SkipPreview(e.Key == VirtualKey.Left)) {
			e.Handled = true;
		}
	}

	/// <summary>
	/// PageUp / PageDown でアーカイブ・PDF のページをめくり、Space で動画の再生・一時停止を切り替えます。
	/// </summary>
	private void SinglePreviewArea_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Handled
			|| IsKeyDown(VirtualKey.Control)
			|| IsKeyDown(VirtualKey.Shift)
			|| IsKeyDown(VirtualKey.Menu)) {
			return;
		}
		if (e.Key is VirtualKey.PageUp or VirtualKey.PageDown) {
			e.Handled = this.MovePreviewPage(e.Key == VirtualKey.PageDown ? 1 : -1);
		} else if (e.Key == VirtualKey.Space
			&& e.OriginalSource is not ButtonBase
			&& !KeyboardInputHelper.IsTextInput(e.OriginalSource)) {
			if (this._stagingCoordinator.IsStaging && this._stagingCoordinator.CurrentItem?.MediaType == MediaType.Video) {
				this.PromotePreviewImmediately();
			}
			if (this._previewPool.ActiveView is VideoDetailViewerPreviewControlView videoPreview) {
				videoPreview.TogglePlayPause();
				e.Handled = true;
			}
		}
	}

	/// <summary>
	/// 表示中の動画を 5 秒戻す・進めます。
	/// </summary>
	/// <param name="backward">戻す場合は <c>true</c>。</param>
	/// <returns>操作を受け付けた場合は <c>true</c>。</returns>
	private bool SkipPreview(bool backward) {
		if (this._stagingCoordinator.IsStaging && this._stagingCoordinator.CurrentItem?.MediaType == MediaType.Video) {
			this.PromotePreviewImmediately();
		}
		var delta = backward ? -PreviewSkipStep : PreviewSkipStep;
		return this._previewPool.ActiveView is ISeekablePreview seekable && seekable.SkipBy(delta);
	}

	/// <summary>
	/// 表示中のアーカイブ・PDF のページをめくります。
	/// </summary>
	/// <param name="delta">進めるページ数（負なら戻す）。</param>
	/// <returns>操作を受け付けた場合は <c>true</c>。</returns>
	private bool MovePreviewPage(int delta) {
		if (this._stagingCoordinator.IsStaging && this._stagingCoordinator.CurrentItem?.MediaType is MediaType.Archive or MediaType.Pdf) {
			this.PromotePreviewImmediately();
		}
		return this._previewPool.ActiveView is IPagedPreview paged && paged.MovePage(delta);
	}

	/// <summary>
	/// 指定したキーが押されているかどうかを判定します。
	/// </summary>
	/// <param name="key">判定するキー。</param>
	/// <returns>押されている場合は <c>true</c>。</returns>
	private static bool IsKeyDown(VirtualKey key) {
		return InputKeyboardSource.GetKeyStateForCurrentThread(key).HasFlag(CoreVirtualKeyStates.Down);
	}
}

/// <summary>
/// <see cref="DetailPanePreview"/> の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class DetailPanePreviewUserControl : UserControlBase<PropertiesDetailViewModel>;