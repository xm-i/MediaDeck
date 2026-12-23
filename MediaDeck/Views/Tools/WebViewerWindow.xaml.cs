using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Tools;

/// <summary>
/// LAN 内 Web ビューアのサーバーを操作するウィンドウ。閉じてもサーバーは停止しません。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class WebViewerWindow : Window {
	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// <see cref="WebViewerWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">Web ビューアウィンドウの ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public WebViewerWindow(WebViewerWindowViewModel viewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.ViewModel = viewModel.AddTo(this._disposable);
		this.InitializeComponent();

		// ウィンドウタイトルのローカライズ設定 (Windowクラスはx:UidによるTitle設定をサポートしていないため)
		this.Title = stringProvider.GetString("WebViewerWindow_Title");
		ThemeHelper.BindTheme(this, configStore, this._disposable);
		WindowSizeHelper.SetInitialSize(this, 1120, 760);

		WindowCloseHelper.RunOnClosed(this, this._disposable.Dispose);
	}

	/// <summary>
	/// Web ビューアウィンドウの ViewModel
	/// </summary>
	public WebViewerWindowViewModel ViewModel {
		get;
	}

	private void Window_Loaded(object sender, RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);
	}
}