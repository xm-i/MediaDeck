using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Help;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Help;

/// <summary>
/// ショートカットキー一覧ウィンドウ
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class ShortcutsWindow : Window {
	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="viewModel">ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public ShortcutsWindow(ShortcutsWindowViewModel viewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.ViewModel = viewModel.AddTo(this._disposable);
		this.InitializeComponent();

		// ウィンドウタイトルのローカライズ設定
		this.Title = stringProvider.GetString("ShortcutsWindow_Title");

		// テーマのバインド
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		WindowSizeHelper.SetInitialSize(this, 720, 760);

		this.Closed += (s, e) => this._disposable.Dispose();
	}

	/// <summary>
	/// ViewModel
	/// </summary>
	public ShortcutsWindowViewModel ViewModel {
		get;
	}

	private void Window_Loaded(object sender, RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);
	}
}