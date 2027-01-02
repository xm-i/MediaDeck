using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Tools;

/// <summary>
/// ほかのソフトがファイルに書き込んだ評価とキーワードを、内容を確かめてから取り込むウィンドウ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class AnnotationImportWindow : Window {
	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// <see cref="AnnotationImportWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">取り込み画面の ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public AnnotationImportWindow(AnnotationImportViewModel viewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.ViewModel = viewModel.AddTo(this._disposable);
		this.InitializeComponent();

		this.Title = stringProvider.GetString("AnnotationImport_WindowTitle");
		ThemeHelper.BindTheme(this, configStore, this._disposable);
		WindowSizeHelper.SetInitialSize(this, 960, 800);

		WindowCloseHelper.DisposeOnClosed(this, this._disposable);
	}

	/// <summary>
	/// 取り込み画面の ViewModel
	/// </summary>
	public AnnotationImportViewModel ViewModel {
		get;
	}

	/// <summary>
	/// タイトルバーを設定します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Window_Loaded(object sender, RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);
	}
}