using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;

using Microsoft.Extensions.DependencyInjection;

namespace MediaDeck.Core.Tests;

/// <summary>
/// テスト用の <see cref="ConfigModel"/> を生成するヘルパーです。
/// </summary>
internal static class TestConfigModelFactory {
	/// <summary>
	/// 既定値の <see cref="ConfigModel"/> を DI 経由で生成します。
	/// </summary>
	/// <returns>生成した設定モデル</returns>
	public static ConfigModel Create() {
		var services = new ServiceCollection();
		services.AddSingleton<PathConfigModel>();
		services.AddSingleton<ExecutionConfigModel>();
		services.AddTransient<ExtensionObjectModel>();
		services.AddSingleton<ScanConfigModel>();
		services.AddSingleton<ThumbnailConfigModel>();
		services.AddSingleton<SearchConfigModel>();
		services.AddSingleton<EnvironmentConfigModel>();
		services.AddSingleton<UiConfigModel>();
		services.AddSingleton<WebViewerConfigModel>();
		services.AddSingleton<DisplayItemsConfigModel>();
		services.AddSingleton<FolderManagerConfigModel>();
		services.AddSingleton<SearchDefinitionsConfigModel>();
		services.AddSingleton<LanguageConfigModel>();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		services.AddSingleton<ConfigModel>();
		services.AddTransient<SortObject>(sp => new SortObject(sp));
		services.AddTransient<SortItemObject>();
		return services.BuildServiceProvider().GetRequiredService<ConfigModel>();
	}
}