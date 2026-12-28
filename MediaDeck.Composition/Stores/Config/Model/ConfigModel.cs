using GenJsonConfig.Attributes;

namespace MediaDeck.Composition.Stores.Config.Model;

[Inject(InjectServiceLifetime.Singleton)]
[GenerateJsonConfigDto]
public class ConfigModel(PathConfigModel pathConfigModel, ScanConfigModel scanConfigModel, ThumbnailConfigModel thumbnailConfigModel, ExecutionConfigModel executionConfigModel, SearchConfigModel searchConfigModel, FolderManagerConfigModel folderManagerConfigModel, SearchDefinitionsConfigModel searchDefinitionsConfigModel, LanguageConfigModel languageConfigModel, EnvironmentConfigModel environmentConfigModel, UiConfigModel uiConfigModel, WebViewerConfigModel webViewerConfigModel, DisplayItemsConfigModel displayItemsConfigModel) {
	/// <summary>
	/// 設定バージョン
	/// </summary>
	public int Version {
		get;
		set;
	} = 1;

	/// <summary>
	/// パス設定
	/// </summary>
	public PathConfigModel PathConfig {
		get;
		set;
	} = pathConfigModel;

	/// <summary>
	/// スキャン設定
	/// </summary>
	public ScanConfigModel ScanConfig {
		get;
		set;
	} = scanConfigModel;

	/// <summary>
	/// サムネイル設定
	/// </summary>
	public ThumbnailConfigModel ThumbnailConfig {
		get;
		set;
	} = thumbnailConfigModel;

	/// <summary>
	/// 実行設定
	/// </summary>
	public ExecutionConfigModel ExecutionConfig {
		get;
		set;
	} = executionConfigModel;

	/// <summary>
	/// 検索設定
	/// </summary>
	public SearchConfigModel SearchConfig {
		get;
		set;
	} = searchConfigModel;

	/// <summary>
	/// フォルダ管理設定
	/// </summary>
	public FolderManagerConfigModel FolderManagerConfig {
		get;
		set;
	} = folderManagerConfigModel;

	/// <summary>
	/// 検索定義（フィルター・ソート）
	/// </summary>
	public SearchDefinitionsConfigModel SearchDefinitions {
		get;
		set;
	} = searchDefinitionsConfigModel;

	/// <summary>
	/// 言語設定
	/// </summary>
	public LanguageConfigModel LanguageConfig {
		get;
		set;
	} = languageConfigModel;

	/// <summary>
	/// 環境設定（テーマなど）
	/// </summary>
	public EnvironmentConfigModel EnvironmentConfig {
		get;
		set;
	} = environmentConfigModel;

	/// <summary>
	/// UI設定（タブ操作など）
	/// </summary>
	public UiConfigModel UiConfig {
		get;
		set;
	} = uiConfigModel;

	/// <summary>
	/// LAN 内 Web ビューア設定
	/// </summary>
	public WebViewerConfigModel WebViewerConfig {
		get;
		set;
	} = webViewerConfigModel;

	/// <summary>
	/// 詳細ペインとグリッドのカードに表示する項目の設定
	/// </summary>
	public DisplayItemsConfigModel DisplayItemsConfig {
		get;
		set;
	} = displayItemsConfigModel;
}