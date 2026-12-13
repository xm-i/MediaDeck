using MediaDeck.Common.Base;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Preferences.Config;

namespace MediaDeck.ViewModels.Preferences;

[Inject(InjectServiceLifetime.Transient)]
public class ConfigWindowViewModel : ViewModelBase {
	/// <summary>
	/// 設定ストア
	/// </summary>
	private readonly IConfigStore _configStore;

	/// <summary>
	/// <see cref="ConfigWindowViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="configStore">設定ストア</param>
	/// <param name="scanConfigPageViewModel">スキャン設定ページのViewModel</param>
	/// <param name="thumbnailConfigPageViewModel">サムネイル設定ページのViewModel</param>
	/// <param name="executionConfigPageViewModel">実行プログラム設定ページのViewModel</param>
	/// <param name="searchConfigPageViewModel">検索設定ページのViewModel</param>
	/// <param name="languageConfigPageViewModel">言語設定ページのViewModel</param>
	/// <param name="environmentConfigPageViewModel">環境設定ページのViewModel</param>
	/// <param name="uiConfigPageViewModel">UI設定ページのViewModel</param>
	public ConfigWindowViewModel(IConfigStore configStore, ScanConfigPageViewModel scanConfigPageViewModel, ThumbnailConfigPageViewModel thumbnailConfigPageViewModel, ExecutionConfigPageViewModel executionConfigPageViewModel, SearchConfigPageViewModel searchConfigPageViewModel, LanguageConfigPageViewModel languageConfigPageViewModel, EnvironmentConfigPageViewModel environmentConfigPageViewModel, UiConfigPageViewModel uiConfigPageViewModel) {
		this.ScanConfigPageViewModel = scanConfigPageViewModel.AddTo(this.CompositeDisposable);
		this.ThumbnailConfigPageViewModel = thumbnailConfigPageViewModel.AddTo(this.CompositeDisposable);
		this.ExecutionConfigPageViewModel = executionConfigPageViewModel.AddTo(this.CompositeDisposable);
		this.SearchConfigPageViewModel = searchConfigPageViewModel.AddTo(this.CompositeDisposable);
		this.LanguageConfigPageViewModel = languageConfigPageViewModel.AddTo(this.CompositeDisposable);
		this.EnvironmentConfigPageViewModel = environmentConfigPageViewModel.AddTo(this.CompositeDisposable);
		this.UiConfigPageViewModel = uiConfigPageViewModel.AddTo(this.CompositeDisposable);
		this.ConfigPageViewModels = [
			this.ScanConfigPageViewModel,
			this.ThumbnailConfigPageViewModel,
			this.ExecutionConfigPageViewModel,
			this.SearchConfigPageViewModel,
			this.LanguageConfigPageViewModel,
			this.EnvironmentConfigPageViewModel,
			this.UiConfigPageViewModel,
		];
		this.SelectedPageViewModel = new BindableReactiveProperty<IConfigPageViewModel>(this.ScanConfigPageViewModel).AddTo(this.CompositeDisposable);
		this._configStore = configStore;
	}

	/// <summary>
	/// 設定をファイルに保存します。
	/// </summary>
	/// <remarks>各ページの変更は編集した時点で反映されるため、ウィンドウを閉じるときに呼び出して保存する。</remarks>
	public void Save() {
		this._configStore.Save();
	}

	/// <summary>
	/// 設定ページのViewModel一覧
	/// </summary>
	public IConfigPageViewModel[] ConfigPageViewModels {
		get;
	}

	/// <summary>
	/// 選択中の設定ページViewModel
	/// </summary>
	public BindableReactiveProperty<IConfigPageViewModel> SelectedPageViewModel {
		get;
	}

	/// <summary>
	/// スキャン設定ページのViewModel
	/// </summary>
	public ScanConfigPageViewModel ScanConfigPageViewModel {
		get;
	}

	/// <summary>
	/// サムネイル設定ページのViewModel
	/// </summary>
	public ThumbnailConfigPageViewModel ThumbnailConfigPageViewModel {
		get;
	}

	/// <summary>
	/// 実行プログラム設定ページのViewModel
	/// </summary>
	public ExecutionConfigPageViewModel ExecutionConfigPageViewModel {
		get;
	}

	/// <summary>
	/// 検索設定ページのViewModel
	/// </summary>
	public SearchConfigPageViewModel SearchConfigPageViewModel {
		get;
	}

	/// <summary>
	/// 言語設定ページのViewModel
	/// </summary>
	public LanguageConfigPageViewModel LanguageConfigPageViewModel {
		get;
	}

	/// <summary>
	/// 環境設定ページのViewModel
	/// </summary>
	public EnvironmentConfigPageViewModel EnvironmentConfigPageViewModel {
		get;
	}

	/// <summary>
	/// UI設定ページのViewModel
	/// </summary>
	public UiConfigPageViewModel UiConfigPageViewModel {
		get;
	}
}