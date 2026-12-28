using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Preferences.Config;
using Microsoft.Extensions.DependencyInjection;

namespace MediaDeck.ViewModels.Preferences;

/// <summary>
/// 設定ウィンドウの ViewModel。各ページの ViewModel は初回表示時に遅延生成してキャッシュします。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ConfigWindowViewModel : ViewModelBase {
	/// <summary>
	/// 設定ストア
	/// </summary>
	private readonly IConfigStore _configStore;

	/// <summary>
	/// ページ ViewModel を遅延解決するためのサービスプロバイダー
	/// </summary>
	private readonly IServiceProvider _serviceProvider;

	/// <summary>
	/// 生成済みのページ ViewModel キャッシュ
	/// </summary>
	private readonly Dictionary<ConfigPageKind, IConfigPageViewModel> _pageCache = [];

	/// <summary>
	/// <see cref="ConfigWindowViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="configStore">設定ストア</param>
	/// <param name="serviceProvider">サービスプロバイダー</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public ConfigWindowViewModel(
		IConfigStore configStore,
		IServiceProvider serviceProvider,
		IStringProvider stringProvider) {
		this._configStore = configStore;
		this._serviceProvider = serviceProvider;

		this.Pages = [
			new ConfigPageDescriptor(
				ConfigPageKind.Environment,
				stringProvider.GetString("Config_Environment_Name"),
				stringProvider.GetString("Config_Environment_Description"),
				"\uE770"),
			new ConfigPageDescriptor(
				ConfigPageKind.Ui,
				stringProvider.GetString("Config_Ui_Name"),
				stringProvider.GetString("Config_Ui_Description"),
				"\uE737"),
			new ConfigPageDescriptor(
				ConfigPageKind.DisplayItems,
				stringProvider.GetString("Config_DisplayItems_Name"),
				stringProvider.GetString("Config_DisplayItems_Description"),
				"\uE8FD"),
			new ConfigPageDescriptor(
				ConfigPageKind.Language,
				stringProvider.GetString("Config_Language_Name"),
				stringProvider.GetString("Config_Language_Description"),
				"\uF2B7"),
			new ConfigPageDescriptor(
				ConfigPageKind.Scan,
				stringProvider.GetString("Config_Scan_Name"),
				stringProvider.GetString("Config_Scan_Description"),
				"\uE721",
				StartsNewGroup: true),
			new ConfigPageDescriptor(
				ConfigPageKind.Thumbnail,
				stringProvider.GetString("Config_Thumbnail_Name"),
				stringProvider.GetString("Config_Thumbnail_Description"),
				"\uEB9F"),
			new ConfigPageDescriptor(
				ConfigPageKind.Search,
				stringProvider.GetString("Config_Search_Name"),
				stringProvider.GetString("Config_Search_Description"),
				"\uE71E"),
			new ConfigPageDescriptor(
				ConfigPageKind.Execution,
				stringProvider.GetString("Config_Execution_Name"),
				stringProvider.GetString("Config_Execution_Description"),
				"\uE756"),
			new ConfigPageDescriptor(
				ConfigPageKind.Folder,
				stringProvider.GetString("Config_Folder_Name"),
				stringProvider.GetString("Config_Folder_Description"),
				"\uE8B7"),
		];

		var initialDescriptor = this.Pages[0];
		var initialPageViewModel = this.GetOrCreatePageViewModel(initialDescriptor.Kind);
		this.SelectedPage = new BindableReactiveProperty<ConfigPageDescriptor>(initialDescriptor).AddTo(this.CompositeDisposable);
		this.SelectedPageViewModel = new BindableReactiveProperty<IConfigPageViewModel>(initialPageViewModel).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 設定をファイルに保存します。
	/// </summary>
	/// <remarks>各ページの変更は編集した時点で反映されるため、ウィンドウを閉じるときに呼び出して保存する。</remarks>
	public void Save() {
		this._configStore.Save();
	}

	/// <summary>
	/// 指定した種別の設定ページを選択します。初回選択時にのみ該当ページの ViewModel を生成します。
	/// </summary>
	/// <param name="kind">選択する設定ページの種別。</param>
	public void SelectPage(ConfigPageKind kind) {
		var descriptor = this.Pages.FirstOrDefault(x => x.Kind == kind);
		if (descriptor is null) {
			return;
		}

		var pageViewModel = this.GetOrCreatePageViewModel(kind);
		if (this.SelectedPage.Value != descriptor) {
			this.SelectedPage.Value = descriptor;
		}
		if (!ReferenceEquals(this.SelectedPageViewModel.Value, pageViewModel)) {
			this.SelectedPageViewModel.Value = pageViewModel;
		}
	}

	/// <summary>
	/// 指定した種別のページ ViewModel をキャッシュから取得し、未生成であれば DI コンテナから生成します。
	/// </summary>
	/// <param name="kind">取得する設定ページの種別。</param>
	/// <returns>該当ページの ViewModel。</returns>
	private IConfigPageViewModel GetOrCreatePageViewModel(ConfigPageKind kind) {
		if (this._pageCache.TryGetValue(kind, out var cached)) {
			return cached;
		}

		IConfigPageViewModel viewModel = kind switch {
			ConfigPageKind.Environment => this._serviceProvider.GetRequiredService<EnvironmentConfigPageViewModel>(),
			ConfigPageKind.Ui => this._serviceProvider.GetRequiredService<UiConfigPageViewModel>(),
			ConfigPageKind.DisplayItems => this._serviceProvider.GetRequiredService<DisplayItemsConfigPageViewModel>(),
			ConfigPageKind.Language => this._serviceProvider.GetRequiredService<LanguageConfigPageViewModel>(),
			ConfigPageKind.Scan => this._serviceProvider.GetRequiredService<ScanConfigPageViewModel>(),
			ConfigPageKind.Thumbnail => this._serviceProvider.GetRequiredService<ThumbnailConfigPageViewModel>(),
			ConfigPageKind.Search => this._serviceProvider.GetRequiredService<SearchConfigPageViewModel>(),
			ConfigPageKind.Execution => this._serviceProvider.GetRequiredService<ExecutionConfigPageViewModel>(),
			ConfigPageKind.Folder => this._serviceProvider.GetRequiredService<FolderConfigPageViewModel>(),
			_ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported config page kind."),
		};

		if (viewModel is IDisposable disposable) {
			disposable.AddTo(this.CompositeDisposable);
		}
		this._pageCache[kind] = viewModel;
		return viewModel;
	}

	/// <summary>
	/// ナビゲーション表示用の設定ページ定義一覧
	/// </summary>
	public IReadOnlyList<ConfigPageDescriptor> Pages {
		get;
	}

	/// <summary>
	/// 選択中の設定ページ定義
	/// </summary>
	public BindableReactiveProperty<ConfigPageDescriptor> SelectedPage {
		get;
	}

	/// <summary>
	/// 選択中の設定ページ ViewModel
	/// </summary>
	public BindableReactiveProperty<IConfigPageViewModel> SelectedPageViewModel {
		get;
	}
}