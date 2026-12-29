using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Preferences;
using MediaDeck.ViewModels.Preferences.Config;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Preferences;

/// <summary>
/// <see cref="ConfigWindowViewModel"/> の単体テスト。
/// </summary>
public sealed class ConfigWindowViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousContext;

	/// <summary>
	/// <see cref="ConfigWindowViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ConfigWindowViewModelTests() {
		this._previousContext = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new InlineSynchronizationContext());
	}

	/// <summary>
	/// 起動時に環境ページだけが遅延生成され、他ページの ViewModel は選択されるまで生成されないことを検証します。
	/// </summary>
	[Fact]
	public void Constructor_OnlyCreatesInitialEnvironmentPageViewModel() {
		var creationCounts = new Dictionary<ConfigPageKind, int>();
		using var sp = CreateServiceProvider(creationCounts);
		var configStore = new Mock<IConfigStore>();

		using var vm = new ConfigWindowViewModel(configStore.Object, sp, new StubStringProvider());

		vm.Pages.Select(x => x.Kind).ShouldBe([
			ConfigPageKind.Environment,
			ConfigPageKind.Ui,
			ConfigPageKind.DisplayItems,
			ConfigPageKind.Language,
			ConfigPageKind.Scan,
			ConfigPageKind.Thumbnail,
			ConfigPageKind.Search,
			ConfigPageKind.Execution,
			ConfigPageKind.Folder,
		]);
		vm.Pages.Where(x => x.StartsNewGroup).Select(x => x.Kind).ShouldBe([ConfigPageKind.Scan]);

		vm.SelectedPage.Value.Kind.ShouldBe(ConfigPageKind.Environment);
		vm.SelectedPageViewModel.Value.ShouldBeOfType<EnvironmentConfigPageViewModel>();
		creationCounts[ConfigPageKind.Environment].ShouldBe(1);
		creationCounts.Count.ShouldBe(1);
	}

	/// <summary>
	/// ページ切り替え時に初回のみ ViewModel が生成され、再選択時はキャッシュが再利用され、破棄時に解放されることを検証します。
	/// </summary>
	[Fact]
	public void SelectPage_LazyCreatesCachesAndDisposesPageViewModels() {
		var creationCounts = new Dictionary<ConfigPageKind, int>();
		using var sp = CreateServiceProvider(creationCounts);
		var configStore = new Mock<IConfigStore>();

		var vm = new ConfigWindowViewModel(configStore.Object, sp, new StubStringProvider());
		var envVm = vm.SelectedPageViewModel.Value;

		vm.SelectPage(ConfigPageKind.Language);
		var langVm = vm.SelectedPageViewModel.Value;
		vm.SelectedPage.Value.Kind.ShouldBe(ConfigPageKind.Language);
		langVm.ShouldBeOfType<LanguageConfigPageViewModel>();
		creationCounts[ConfigPageKind.Language].ShouldBe(1);
		creationCounts.ContainsKey(ConfigPageKind.Scan).ShouldBeFalse();

		vm.SelectPage(ConfigPageKind.Environment);
		vm.SelectedPageViewModel.Value.ShouldBeSameAs(envVm);
		creationCounts[ConfigPageKind.Environment].ShouldBe(1);

		vm.SelectPage(ConfigPageKind.Language);
		vm.SelectedPageViewModel.Value.ShouldBeSameAs(langVm);
		creationCounts[ConfigPageKind.Language].ShouldBe(1);

		vm.Dispose();
		((EnvironmentConfigPageViewModel)envVm).DisposeState.ShouldNotBe(MediaDeck.Common.Base.DisposeState.NotDisposed);
		((LanguageConfigPageViewModel)langVm).DisposeState.ShouldNotBe(MediaDeck.Common.Base.DisposeState.NotDisposed);
	}

	/// <summary>
	/// 「表示する項目」のページを直接開けることを検証します。
	/// </summary>
	[Fact]
	public void SelectPage_DisplayItems_CreatesPageViewModel() {
		using var sp = CreateServiceProvider([]);
		using var vm = new ConfigWindowViewModel(new Mock<IConfigStore>().Object, sp, new StubStringProvider());

		vm.SelectPage(ConfigPageKind.DisplayItems);

		vm.SelectedPage.Value.Kind.ShouldBe(ConfigPageKind.DisplayItems);
		vm.SelectedPageViewModel.Value.ShouldBeOfType<DisplayItemsConfigPageViewModel>();
	}

	private static ServiceProvider CreateServiceProvider(Dictionary<ConfigPageKind, int> creationCounts) {
		var services = new ServiceCollection();
		var stringProvider = new StubStringProvider();
		var appPathProvider = new Mock<IAppPathProvider>();
		appPathProvider.SetupGet(x => x.BaseDirectory).Returns(Path.GetTempPath());

		services.AddSingleton<IStringProvider>(stringProvider);
		services.AddSingleton(appPathProvider.Object);
		services.AddSingleton<EnvironmentConfigModel>();
		services.AddSingleton<UiConfigModel>();
		services.AddSingleton<DisplayItemsConfigModel>();
		services.AddSingleton<LanguageConfigModel>();
		services.AddSingleton<ScanConfigModel>();
		services.AddSingleton<ThumbnailConfigModel>();
		services.AddSingleton<SearchConfigModel>();
		services.AddSingleton<ExecutionConfigModel>();
		services.AddSingleton<PathConfigModel>();

		services.AddTransient(sp => {
			Increment(creationCounts, ConfigPageKind.Environment);
			return new EnvironmentConfigPageViewModel(
				sp.GetRequiredService<EnvironmentConfigModel>(),
				sp.GetRequiredService<IStringProvider>(),
				sp.GetRequiredService<IAppPathProvider>());
		});
		services.AddTransient(sp => {
			Increment(creationCounts, ConfigPageKind.Ui);
			return new UiConfigPageViewModel(
				sp.GetRequiredService<UiConfigModel>(),
				sp.GetRequiredService<IStringProvider>());
		});
		services.AddTransient(sp => {
			Increment(creationCounts, ConfigPageKind.DisplayItems);
			return new DisplayItemsConfigPageViewModel(
				sp.GetRequiredService<DisplayItemsConfigModel>(),
				sp.GetRequiredService<IStringProvider>(),
				TestCustomProperties.CreateManager());
		});
		services.AddTransient(sp => {
			Increment(creationCounts, ConfigPageKind.Language);
			return new LanguageConfigPageViewModel(
				sp.GetRequiredService<LanguageConfigModel>(),
				sp.GetRequiredService<IStringProvider>());
		});
		services.AddTransient(sp => {
			Increment(creationCounts, ConfigPageKind.Scan);
			return new ScanConfigPageViewModel(
				sp.GetRequiredService<ScanConfigModel>(),
				sp.GetRequiredService<IStringProvider>());
		});
		services.AddTransient(sp => {
			Increment(creationCounts, ConfigPageKind.Thumbnail);
			return new ThumbnailConfigPageViewModel(
				sp.GetRequiredService<ThumbnailConfigModel>(),
				sp.GetRequiredService<IStringProvider>());
		});
		services.AddTransient(sp => {
			Increment(creationCounts, ConfigPageKind.Search);
			return new SearchConfigPageViewModel(
				sp.GetRequiredService<SearchConfigModel>(),
				sp.GetRequiredService<IStringProvider>());
		});
		services.AddTransient(sp => {
			Increment(creationCounts, ConfigPageKind.Execution);
			return new ExecutionConfigPageViewModel(
				sp.GetRequiredService<ExecutionConfigModel>(),
				new Mock<MediaDeck.Composition.Interfaces.MediaItemTypes.IMediaItemTypeService>().Object,
				sp.GetRequiredService<IStringProvider>());
		});
		services.AddTransient(sp => {
			Increment(creationCounts, ConfigPageKind.Folder);
			return new FolderConfigPageViewModel(
				sp.GetRequiredService<PathConfigModel>(),
				new Mock<IFilePickerService>().Object,
				sp.GetRequiredService<IStringProvider>(),
				NullLogger<FolderConfigPageViewModel>.Instance);
		});

		return services.BuildServiceProvider();
	}

	private static void Increment(Dictionary<ConfigPageKind, int> counts, ConfigPageKind kind) {
		counts[kind] = counts.TryGetValue(kind, out var value) ? value + 1 : 1;
	}

	/// <inheritdoc />
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousContext);
	}

	private sealed class InlineSynchronizationContext : SynchronizationContext {
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}