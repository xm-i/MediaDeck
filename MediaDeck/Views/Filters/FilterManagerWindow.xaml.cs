using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Filters;
using MediaDeck.Views.Helpers;

namespace MediaDeck.Views.Filters;

/// <summary>
/// フィルター条件を管理するためのウィンドウ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class FilterManagerWindow : Microsoft.UI.Xaml.Window {
	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// <see cref="FilterManagerWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">フィルター管理ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public FilterManagerWindow(FilterManagerViewModel viewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.ViewModel = viewModel.AddTo(this._disposable);
		this.InitializeComponent();

		this.Title = stringProvider.GetString("FilterManager_WindowTitle");

		// テーマのバインド
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		WindowSizeHelper.SetInitialSize(this, 1040, 720);
		this.ViewModel.RequestClose.Subscribe(_ => {
			this.Close();
		}).AddTo(this._disposable);

		// 変更は編集した時点で反映されるため、保存ボタンは置かずにウィンドウを閉じるときに設定ファイルへ保存する
		this.Closed += (s, e) => {
			this.ViewModel.Save();
			this._disposable.Dispose();
		};
	}

	/// <summary>
	/// フィルター管理ViewModel
	/// </summary>
	public FilterManagerViewModel ViewModel {
		get;
	}

	private void Window_Loaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);
	}
}