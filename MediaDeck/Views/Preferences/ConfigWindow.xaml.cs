using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Preferences;
using MediaDeck.ViewModels.Preferences.Config;
using MediaDeck.Views.Helpers;
using MediaDeck.Views.Preferences.Config;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Preferences;

[Inject(InjectServiceLifetime.Transient)]
public sealed partial class ConfigWindow : Window {
	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// 設定ウィンドウのViewModel
	/// </summary>
	public ConfigWindowViewModel ViewModel {
		get;
	}

	/// <summary>
	/// <see cref="ConfigWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="configWindowViewModel">設定ウィンドウのViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public ConfigWindow(ConfigWindowViewModel configWindowViewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.InitializeComponent();
		this.ViewModel = configWindowViewModel.AddTo(this._disposable);

		this.Title = stringProvider.GetString("ConfigWindow_Title");

		// テーマのバインド
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		WindowSizeHelper.SetInitialSize(this, 1000, 700);

		this.ViewModel.SelectedPageViewModel.Subscribe(vm => {
			var view = vm switch {
				ScanConfigPageViewModel => typeof(ScanConfigPage),
				ThumbnailConfigPageViewModel => typeof(ThumbnailConfigPage),
				ExecutionConfigPageViewModel => typeof(ExecutionConfigPage),
				SearchConfigPageViewModel => typeof(SearchConfigPage),
				LanguageConfigPageViewModel => typeof(LanguageConfigPage),
				EnvironmentConfigPageViewModel => typeof(EnvironmentConfigPage),
				UiConfigPageViewModel => typeof(UiConfigPage),
				_ => null
			};

			if (view != null) {
				this.ContentFrame.Navigate(view, vm);
			}
		}).AddTo(this._disposable);

		this.ViewModel.RequestClose.Subscribe(_ => {
			this.Close();
		}).AddTo(this._disposable);

		// 変更は編集した時点で反映されるため、保存ボタンは置かずにウィンドウを閉じるときに設定ファイルへ保存する
		this.Closed += (s, e) => {
			this.ViewModel.Save();
			this._disposable.Dispose();
		};
	}

	private void Window_Loaded(object sender, RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);
	}
}