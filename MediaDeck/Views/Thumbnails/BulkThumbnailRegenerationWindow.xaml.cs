using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Thumbnails;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Dispatching;

namespace MediaDeck.Views.Thumbnails;

[Inject(InjectServiceLifetime.Transient)]
public sealed partial class BulkThumbnailRegenerationWindow : Microsoft.UI.Xaml.Window {
	private static readonly TimeSpan ScrollThrottleInterval = TimeSpan.FromMilliseconds(200);

	private readonly CompositeDisposable _disposable = new();
	private readonly DispatcherQueueTimer _scrollThrottleTimer;
	private BulkThumbnailItemViewModel? _pendingScrollItem;
	private bool _isScrollCooldown;

	/// <summary>
	/// <see cref="BulkThumbnailRegenerationWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">一括サムネイル再生成ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public BulkThumbnailRegenerationWindow(BulkThumbnailRegenerationViewModel viewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.ViewModel = viewModel.AddTo(this._disposable);
		this.InitializeComponent();

		this.Title = stringProvider.GetString("BulkThumbnailRegeneration_WindowTitle");

		// テーマのバインド
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		WindowSizeHelper.SetInitialSize(this, 1120, 720);

		this._scrollThrottleTimer = this.DispatcherQueue.CreateTimer();
		this._scrollThrottleTimer.Interval = ScrollThrottleInterval;
		this._scrollThrottleTimer.IsRepeating = false;
		this._scrollThrottleTimer.Tick += this.ScrollThrottleTimer_Tick;

		var scrollSubscription = this.ViewModel.CurrentProcessingItem
			.Where(item => item is not null)
			.Subscribe(item => {
				if (item is not null && this.TargetItemsListView.IsLoaded) {
					this.RequestScrollIntoView(item);
				}
			})
			.AddTo(this._disposable);

		// 破棄は入力の確定を待つため、閉じたあとの一覧をスクロールしないよう、こちらは先に止める
		this.Closed += (_, _) => {
			scrollSubscription.Dispose();
			this._scrollThrottleTimer.Stop();
			this._scrollThrottleTimer.Tick -= this.ScrollThrottleTimer_Tick;
			this._pendingScrollItem = null;
			this._isScrollCooldown = false;
		};
		WindowCloseHelper.DisposeOnClosed(this, this._disposable);
	}

	/// <summary>
	/// 一括サムネイル再生成ViewModel
	/// </summary>
	public BulkThumbnailRegenerationViewModel ViewModel {
		get;
	}

	/// <summary>
	/// 処理中アイテムへのスクロールを要求します。連続して届く場合は一定間隔でまとめて追従します。
	/// </summary>
	/// <param name="item">スクロール先のアイテム。</param>
	private void RequestScrollIntoView(BulkThumbnailItemViewModel item) {
		if (!this._isScrollCooldown) {
			this.TargetItemsListView.ScrollIntoView(item);
			this._isScrollCooldown = true;
			this._scrollThrottleTimer.Start();
			return;
		}
		this._pendingScrollItem = item;
	}

	/// <summary>
	/// スクロールの待機間隔が過ぎた際に、保留されていた最新アイテムへ追従します。
	/// </summary>
	/// <param name="sender">タイマー。</param>
	/// <param name="args">イベント引数。</param>
	private void ScrollThrottleTimer_Tick(DispatcherQueueTimer sender, object args) {
		if (this._pendingScrollItem is { } pending && this.TargetItemsListView.IsLoaded) {
			this._pendingScrollItem = null;
			this.TargetItemsListView.ScrollIntoView(pending);
			this._scrollThrottleTimer.Start();
			return;
		}
		this._pendingScrollItem = null;
		this._isScrollCooldown = false;
	}

	private void Window_Loaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);
	}
}