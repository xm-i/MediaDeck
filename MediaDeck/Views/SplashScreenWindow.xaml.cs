using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views;

/// <summary>
/// アプリケーション起動時に表示されるスプラッシュ画面。
/// </summary>
public sealed partial class SplashScreenWindow : Window {
	/// <summary>
	/// スプラッシュ画面のViewModel。
	/// </summary>
	public SplashScreenViewModel ViewModel {
		get;
	}

	private readonly CompositeDisposable _disposable = new();

	public SplashScreenWindow(IConfigStore configStore, IStringProvider? stringProvider = null) {
		this.ViewModel = new SplashScreenViewModel(stringProvider).AddTo(this._disposable);
		this.InitializeComponent();

		// テーマを適用
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		// ウィンドウタイトルを設定
		this.Title = "MediaDeck";

		// タイトルバーを非表示にし、コンテンツを拡張する
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(null);

		var appWindow = this.AppWindow;

		// ウィンドウのスタイル設定
		if (appWindow.Presenter is OverlappedPresenter presenter) {
			presenter.IsResizable = false;
			presenter.IsMaximizable = false;
			presenter.IsMinimizable = false;
		}

		// ロゴ画像（幅 420）と余白が収まる大きさにし、拡大率に合わせて画面の中央に配置する
		var displayArea = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Primary);
		DisplayScaleHelper.PlaceAtCenter(appWindow, DisplayScaleHelper.ToPhysicalSize(640, 480, displayArea), displayArea.WorkArea, displayArea);

		// 起動処理の途中で利用者が閉じると初期化が失敗するため、Alt+F4 などでは閉じない（コードからの Close では発生しない）
		appWindow.Closing += static (_, args) => args.Cancel = true;

		this.Closed += (s, e) => this._disposable.Dispose();
	}
}