using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.CustomProperties;
using MediaDeck.Views.Helpers;

namespace MediaDeck.Views.CustomProperties;

/// <summary>
/// カスタムプロパティを作り、設定を変えるためのウィンドウ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class CustomPropertyManagerWindow : Microsoft.UI.Xaml.Window {
	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// <see cref="CustomPropertyManagerWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">カスタムプロパティ管理画面の ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public CustomPropertyManagerWindow(CustomPropertyManagerViewModel viewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.ViewModel = viewModel.AddTo(this._disposable);
		this.InitializeComponent();

		this.Title = stringProvider.GetString("CustomPropertyManager_WindowTitle");

		// テーマのバインド
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		WindowSizeHelper.SetInitialSize(this, 1040, 720);
		this.ViewModel.RequestClose.Subscribe(_ => {
			this.Close();
		}).AddTo(this._disposable);

		// 変更はすぐに保存されるが、名前は入力が止まるのを待つため、待っている間に閉じられた分をここで保存する
		WindowCloseHelper.SaveAndDisposeOnClosed(this, () => this.ViewModel.CommitAsync().ReportFailure(), this._disposable);
	}

	/// <summary>
	/// カスタムプロパティ管理画面の ViewModel
	/// </summary>
	public CustomPropertyManagerViewModel ViewModel {
		get;
	}

	private void Window_Loaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);
	}
}