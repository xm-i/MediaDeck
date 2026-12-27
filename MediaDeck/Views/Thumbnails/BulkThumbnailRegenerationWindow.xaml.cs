using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Thumbnails;
using MediaDeck.Views.Helpers;

namespace MediaDeck.Views.Thumbnails;

[Inject(InjectServiceLifetime.Transient)]
public sealed partial class BulkThumbnailRegenerationWindow : Microsoft.UI.Xaml.Window {
	private readonly CompositeDisposable _disposable = new();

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

		var scrollSubscription = this.ViewModel.CurrentProcessingItem
			.Where(item => item is not null)
			.Subscribe(item => {
				if (item is not null && this.TargetItemsListView.IsLoaded) {
					this.TargetItemsListView.ScrollIntoView(item);
				}
			})
			.AddTo(this._disposable);

		// 破棄は入力の確定を待つため、閉じたあとの一覧をスクロールしないよう、こちらは先に止める
		this.Closed += (_, _) => scrollSubscription.Dispose();
		WindowCloseHelper.DisposeOnClosed(this, this._disposable);
	}

	/// <summary>
	/// 一括サムネイル再生成ViewModel
	/// </summary>
	public BulkThumbnailRegenerationViewModel ViewModel {
		get;
	}

	private void Window_Loaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);
	}
}