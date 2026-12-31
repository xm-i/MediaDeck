using System.Runtime.CompilerServices;
using System.Text.Json.Serialization.Metadata;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Stores.State;
using MediaDeck.Store.State;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Stores.State;

public sealed class StateStoreTests : IDisposable {
	private readonly Mock<IServiceProvider> _serviceProviderMock;
	private readonly Mock<IServiceScopeFactory> _serviceScopeFactoryMock;
	private readonly Mock<IServiceScope> _serviceScopeMock;

	private readonly string _tempDirectory;
	private readonly string _testStateFilePath;

	// We create a testable wrapper to override the virtual StateFilePath property
	private class TestableStateStore : StateStore {
		// Use a static property to bypass the "virtual member call in constructor" issue
		// so that the path is available when the base constructor calls Load().
		public static string TestPath { get; set; } = string.Empty;

		protected override string StateFilePath {
			get {
				return TestPath;
			}
		}

		public TestableStateStore(IServiceProvider service, IAppPathProvider pathProvider) : base(service, pathProvider) {
		}
	}

	public StateStoreTests() {
		this._serviceProviderMock = new Mock<IServiceProvider>();
		this._serviceScopeFactoryMock = new Mock<IServiceScopeFactory>();
		this._serviceScopeMock = new Mock<IServiceScope>();

		this._serviceProviderMock.Setup(x => x.GetService(typeof(IServiceScopeFactory)))
			.Returns(this._serviceScopeFactoryMock.Object);

		this._serviceScopeFactoryMock.Setup(x => x.CreateScope())
			.Returns(this._serviceScopeMock.Object);

		this._serviceScopeMock.Setup(x => x.ServiceProvider)
			.Returns(this._serviceProviderMock.Object);

		this._serviceProviderMock.Setup(x => x.GetService(typeof(AppStateModel)))
			.Returns((AppStateModel)RuntimeHelpers.GetUninitializedObject(typeof(AppStateModel)));

		this._serviceProviderMock.Setup(x => x.GetService(typeof(ILogger<StateStore>)))
			.Returns(NullLogger<StateStore>.Instance);

		this._serviceProviderMock.Setup(x => x.GetService(typeof(AppNotificationDispatcher)))
			.Returns(new AppNotificationDispatcher());

		this._tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
		Directory.CreateDirectory(this._tempDirectory);
		this._testStateFilePath = Path.Combine(this._tempDirectory, "MediaDeck.states");

		var mockPathProvider = new Mock<IAppPathProvider>();
		mockPathProvider.Setup(x => x.StateFilePath).Returns(() => TestableStateStore.TestPath);

		this._serviceProviderMock.Setup(x => x.GetService(typeof(IAppPathProvider))).Returns(mockPathProvider.Object);

		TestableStateStore.TestPath = this._testStateFilePath;
	}

	public void Dispose() {
		if (Directory.Exists(this._tempDirectory)) {
			TestFiles.DeleteDirectory(this._tempDirectory);
		}
	}

	[Fact]
	public void Load_WhenExceptionOccurs_UsesFallbackAppStateModel() {
		File.WriteAllText(this._testStateFilePath, "{ invalid json }");

		// The constructor invokes Load automatically
		var store = new TestableStateStore(this._serviceProviderMock.Object, this._serviceProviderMock.Object.GetRequiredService<IAppPathProvider>());

		store.RootState.AppState.ShouldNotBeNull();
		this._serviceProviderMock.Verify(x => x.GetService(typeof(AppStateModel)), Times.Once);
	}

	[Fact]
	public void Save_WhenExceptionOccurs_DoesNotThrow() {
		var store = new TestableStateStore(this._serviceProviderMock.Object, this._serviceProviderMock.Object.GetRequiredService<IAppPathProvider>());

		// To cause an exception, we will lock the file exclusively
		using var stream = TestFiles.OpenExclusive(this._testStateFilePath, FileMode.OpenOrCreate);

		// Save tries to write, hitting the lock
		var act = () => store.Save();
		Should.NotThrow(act);
	}

	[Fact]
	public void Load_WhenFileNotExists_UsesFallbackAppStateModel() {
		if (File.Exists(this._testStateFilePath)) {
			TestFiles.Delete(this._testStateFilePath);
		}

		var store = new TestableStateStore(this._serviceProviderMock.Object, this._serviceProviderMock.Object.GetRequiredService<IAppPathProvider>());

		store.RootState.AppState.ShouldNotBeNull();
		this._serviceProviderMock.Verify(x => x.GetService(typeof(AppStateModel)), Times.Once);
	}

	[Fact]
	public void Save_WithInvalidFilePath_DoesNotThrow() {
		TestableStateStore.TestPath = string.Empty;

		var store = new TestableStateStore(this._serviceProviderMock.Object, this._serviceProviderMock.Object.GetRequiredService<IAppPathProvider>());

		var act = () => store.Save();
		Should.NotThrow(act);
	}

	/// <summary>
	/// 複数タブを含む <see cref="RootStateModel"/> のシリアライズ・デシリアライズで各タブの <see cref="TabStateModel"/> が上書きされず個別に復元され、かつ各タブスコープ内では同一インスタンスとして解決されることを確認します。
	/// </summary>
	[Fact]
	public void RootState_SerializeAndDeserialize_RestoresMultipleTabStates() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		using var sp = services.BuildServiceProvider();

		var root = sp.GetRequiredService<RootStateModel>();

		using var scope1 = sp.CreateScope();
		var tabState1 = scope1.ServiceProvider.GetRequiredService<TabStateModel>();
		scope1.ServiceProvider.GetRequiredService<TabStateModel>().ShouldBeSameAs(tabState1);
		tabState1.DisplayName.Value = "Test Tab 1";
		tabState1.LeftPaneWidth.Value = 320;
		root.Tabs.Add(tabState1);

		using var scope2 = sp.CreateScope();
		var tabState2 = scope2.ServiceProvider.GetRequiredService<TabStateModel>();
		tabState2.DisplayName.Value = "Test Tab 2";
		tabState2.LeftPaneWidth.Value = 400;
		root.Tabs.Add(tabState2);

		tabState1.ShouldNotBeSameAs(tabState2);
		tabState1.TabId.ShouldNotBe(tabState2.TabId);

		var jsonDto = RootStateModelForJson.CreateJson(root);
		var options = new System.Text.Json.JsonSerializerOptions {
			TypeInfoResolver = MediaDeck.Store.SerializerContext.StateJsonSerializerContext.Default
				.WithAddedModifier(global::GenJsonConfig.ForJsonConverterRegistry.ApplyPolymorphism)
		};
		var json = System.Text.Json.JsonSerializer.Serialize(jsonDto, options);

		using var loadScope = sp.CreateScope();
		var loadedDto = System.Text.Json.JsonSerializer.Deserialize<RootStateModelForJson>(json, options);
		var restored = RootStateModelForJson.CreateModel(loadedDto!, loadScope.ServiceProvider);

		restored.Tabs.Count.ShouldBe(2);
		restored.Tabs[0].ShouldNotBeSameAs(restored.Tabs[1]);
		restored.Tabs[0].TabId.ShouldBe(tabState1.TabId);
		restored.Tabs[0].DisplayName.Value.ShouldBe("Test Tab 1");
		restored.Tabs[0].LeftPaneWidth.Value.ShouldBe(320);
		restored.Tabs[1].TabId.ShouldBe(tabState2.TabId);
		restored.Tabs[1].DisplayName.Value.ShouldBe("Test Tab 2");
		restored.Tabs[1].LeftPaneWidth.Value.ShouldBe(400);

		// デシリアライズ時に生成された各タブ固有スコープ内で同一の TabStateModel インスタンスが解決されることを確認
		restored.Tabs[0].ServiceProvider.ShouldNotBeSameAs(restored.Tabs[1].ServiceProvider);
		restored.Tabs[0].ServiceProvider.GetRequiredService<TabStateModel>().ShouldBeSameAs(restored.Tabs[0]);
		restored.Tabs[1].ServiceProvider.GetRequiredService<TabStateModel>().ShouldBeSameAs(restored.Tabs[1]);

		foreach (var tab in restored.Tabs) {
			(tab.ServiceProvider as IDisposable)?.Dispose();
		}
	}

	/// <summary>
	/// <see cref="AppStateModel"/> の初期状態で DetailViewer と ThumbnailPicker の音量制御状態が既定値（音量 100・ミュート解除）で存在することを確認します。
	/// </summary>
	[Fact]
	public void AppStateModel_Initialization_HasDefaultVideoPlayerAudioStates() {
		var appState = new AppStateModel(new DefaultTabStateModel(new SearchStateModel(), new ViewerStateModel()));

		appState.VideoPlayerAudioStates.Count.ShouldBe(2);

		var detailState = appState.GetOrCreateVideoPlayerAudioState(VideoPlayerContextIds.DetailViewer);
		detailState.ContextId.ShouldBe(VideoPlayerContextIds.DetailViewer);
		detailState.Volume.Value.ShouldBe(100);
		detailState.IsMuted.Value.ShouldBeFalse();

		var pickerState = appState.GetOrCreateVideoPlayerAudioState(VideoPlayerContextIds.ThumbnailPicker);
		pickerState.ContextId.ShouldBe(VideoPlayerContextIds.ThumbnailPicker);
		pickerState.Volume.Value.ShouldBe(100);
		pickerState.IsMuted.Value.ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="AppStateModel.GetOrCreateVideoPlayerAudioState"/> が既存コンテキストの同一インスタンス返却、未知コンテキストの新規追加、
	/// 空白 ID の例外送出、および範囲外音量の 0〜100 正規化を行うことを確認します。
	/// </summary>
	[Fact]
	public void AppStateModel_GetOrCreateVideoPlayerAudioState_ValidatesNormalizesAndCaches() {
		var appState = new AppStateModel(new DefaultTabStateModel(new SearchStateModel(), new ViewerStateModel()));

		var detailFirst = appState.GetOrCreateVideoPlayerAudioState(VideoPlayerContextIds.DetailViewer);
		detailFirst.Volume.Value = 250;
		var detailSecond = appState.GetOrCreateVideoPlayerAudioState(VideoPlayerContextIds.DetailViewer);
		detailSecond.ShouldBeSameAs(detailFirst);
		detailSecond.Volume.Value.ShouldBe(100);

		detailFirst.Volume.Value = -10;
		appState.GetOrCreateVideoPlayerAudioState(VideoPlayerContextIds.DetailViewer).Volume.Value.ShouldBe(0);

		var custom = appState.GetOrCreateVideoPlayerAudioState("CustomPlayer", defaultVolume: 42, defaultMuted: true);
		custom.ContextId.ShouldBe("CustomPlayer");
		custom.Volume.Value.ShouldBe(42);
		custom.IsMuted.Value.ShouldBeTrue();
		appState.VideoPlayerAudioStates.Count.ShouldBe(3);

		Should.Throw<ArgumentException>(() => appState.GetOrCreateVideoPlayerAudioState(string.Empty));
		Should.Throw<ArgumentException>(() => appState.GetOrCreateVideoPlayerAudioState("   "));
	}

	/// <summary>
	/// <see cref="StateStore"/> の保存および別コンテナでの再読み込みにより、DetailViewer と ThumbnailPicker の音量・ミュート状態が
	/// 独立して復元され、かつ DI の Singleton <see cref="AppStateModel"/> と同一インスタンスであることを確認します。
	/// </summary>
	[Fact]
	public void StateStore_SaveAndLoad_RestoresVideoPlayerAudioStatesIndependentlyAndSharesSingletonAppState() {
		var pathProvider = new StubAppPathProvider();
		try {
			var saveServices = CreateStateStoreServiceCollection(pathProvider);
			using (var saveSp = saveServices.BuildServiceProvider()) {
				var stateStore = saveSp.GetRequiredService<IStateStore>();
				var singletonAppState = saveSp.GetRequiredService<AppStateModel>();
				stateStore.RootState.AppState.ShouldBeSameAs(singletonAppState);

				var detail = singletonAppState.GetOrCreateVideoPlayerAudioState(VideoPlayerContextIds.DetailViewer);
				detail.Volume.Value = 35;
				detail.IsMuted.Value = false;

				var picker = singletonAppState.GetOrCreateVideoPlayerAudioState(VideoPlayerContextIds.ThumbnailPicker);
				picker.Volume.Value = 85;
				picker.IsMuted.Value = true;

				stateStore.Save();
			}

			var loadServices = CreateStateStoreServiceCollection(pathProvider);
			using var loadSp = loadServices.BuildServiceProvider();
			var loadedStore = loadSp.GetRequiredService<IStateStore>();
			var loadedSingletonAppState = loadSp.GetRequiredService<AppStateModel>();

			loadedStore.RootState.AppState.ShouldBeSameAs(loadedSingletonAppState);

			var restoredDetail = loadedSingletonAppState.GetOrCreateVideoPlayerAudioState(VideoPlayerContextIds.DetailViewer);
			restoredDetail.Volume.Value.ShouldBe(35);
			restoredDetail.IsMuted.Value.ShouldBeFalse();

			var restoredPicker = loadedSingletonAppState.GetOrCreateVideoPlayerAudioState(VideoPlayerContextIds.ThumbnailPicker);
			restoredPicker.Volume.Value.ShouldBe(85);
			restoredPicker.IsMuted.Value.ShouldBeTrue();
		} finally {
			pathProvider.Cleanup();
		}
	}

	/// <summary>
	/// <c>VideoPlayerAudioStates</c> キーが存在しない旧形式の状態ファイル JSON を読み込んだ場合でも、
	/// エラーにならず既定値の音量制御状態で復元されることを確認します。
	/// </summary>
	[Fact]
	public void StateStore_LoadLegacyJsonWithoutVideoPlayerAudioStates_UsesDefaultValues() {
		var pathProvider = new StubAppPathProvider();
		try {
			Directory.CreateDirectory(Path.GetDirectoryName(pathProvider.StateFilePath)!);
			File.WriteAllText(pathProvider.StateFilePath, """
			{
			  "Version": 1,
			  "AppState": {
			    "DefaultTabState": {
			      "LeftPaneWidth": 300
			    }
			  },
			  "Tabs": [],
			  "Windows": []
			}
			""");

			var services = CreateStateStoreServiceCollection(pathProvider);
			using var sp = services.BuildServiceProvider();
			var stateStore = sp.GetRequiredService<IStateStore>();
			var appState = stateStore.RootState.AppState;

			appState.DefaultTabState.LeftPaneWidth.Value.ShouldBe(300);
			appState.DefaultTabState.AddressRepositorySortOrder.Value.ShouldBe(AddressRepositorySortOrder.NorthToSouth);
			appState.DefaultTabState.TagRepositorySortOrder.Value.ShouldBe(TagRepositorySortOrder.Count);
			appState.DefaultTabState.IsTagRepositoryGrouped.Value.ShouldBeTrue();
			var detail = appState.GetOrCreateVideoPlayerAudioState(VideoPlayerContextIds.DetailViewer);
			detail.Volume.Value.ShouldBe(100);
			detail.IsMuted.Value.ShouldBeFalse();

			var picker = appState.GetOrCreateVideoPlayerAudioState(VideoPlayerContextIds.ThumbnailPicker);
			picker.Volume.Value.ShouldBe(100);
			picker.IsMuted.Value.ShouldBeFalse();
		} finally {
			pathProvider.Cleanup();
		}
	}

	/// <summary>
	/// <see cref="AppStateModel.GetOrCreateSubWindowPlacement"/> が同じキーでは同じインスタンスを返し、未知のキーでは未保存の状態を追加し、
	/// 空白のキーでは例外を送出することを確認します。
	/// </summary>
	[Fact]
	public void AppStateModel_GetOrCreateSubWindowPlacement_CachesByKey() {
		var appState = new AppStateModel(new DefaultTabStateModel(new SearchStateModel(), new ViewerStateModel()));
		appState.SubWindowPlacements.Count.ShouldBe(0);

		var first = appState.GetOrCreateSubWindowPlacement("ConfigWindow");
		first.Key.ShouldBe("ConfigWindow");
		first.HasSize.ShouldBeFalse();
		first.Width = 1200;
		first.Height = 800;
		first.HasSize.ShouldBeTrue();

		appState.GetOrCreateSubWindowPlacement("ConfigWindow").ShouldBeSameAs(first);
		appState.GetOrCreateSubWindowPlacement("TagManagerWindow").ShouldNotBeSameAs(first);
		appState.SubWindowPlacements.Count.ShouldBe(2);

		Should.Throw<ArgumentException>(() => appState.GetOrCreateSubWindowPlacement(string.Empty));
		Should.Throw<ArgumentException>(() => appState.GetOrCreateSubWindowPlacement("   "));
	}

	/// <summary>
	/// <see cref="StateStore"/> の保存および別コンテナでの再読み込みにより、メインウィンドウとサブウィンドウの位置・大きさ・最大化状態が復元されることを確認します。
	/// </summary>
	[Fact]
	public void StateStore_SaveAndLoad_RestoresWindowPlacements() {
		var pathProvider = new StubAppPathProvider();
		try {
			Guid windowId;
			var saveServices = CreateStateStoreServiceCollection(pathProvider);
			using (var saveSp = saveServices.BuildServiceProvider()) {
				var stateStore = saveSp.GetRequiredService<IStateStore>();
				var windowState = saveSp.GetRequiredService<WindowStateModel>();
				windowId = windowState.WindowId;
				windowState.Placement.X = -1500;
				windowState.Placement.Y = 40;
				windowState.Placement.Width = 1400;
				windowState.Placement.Height = 900;
				windowState.Placement.Scale = 1.5;
				windowState.Placement.IsMaximized = true;
				stateStore.RootState.Windows.Add(windowState);

				var sub = stateStore.RootState.AppState.GetOrCreateSubWindowPlacement("ConfigWindow");
				sub.Width = 1300;
				sub.Height = 850;

				stateStore.Save();
			}

			var loadServices = CreateStateStoreServiceCollection(pathProvider);
			using var loadSp = loadServices.BuildServiceProvider();
			var loadedStore = loadSp.GetRequiredService<IStateStore>();

			var restoredWindow = loadedStore.RootState.Windows.ShouldHaveSingleItem();
			restoredWindow.WindowId.ShouldBe(windowId);
			restoredWindow.Placement.X.ShouldBe(-1500);
			restoredWindow.Placement.Y.ShouldBe(40);
			restoredWindow.Placement.Width.ShouldBe(1400);
			restoredWindow.Placement.Height.ShouldBe(900);
			restoredWindow.Placement.Scale.ShouldBe(1.5);
			restoredWindow.Placement.HasScale.ShouldBeTrue();
			restoredWindow.Placement.IsMaximized.ShouldBeTrue();

			var restoredSub = loadedStore.RootState.AppState.GetOrCreateSubWindowPlacement("ConfigWindow");
			restoredSub.Width.ShouldBe(1300);
			restoredSub.Height.ShouldBe(850);
			loadedStore.RootState.AppState.SubWindowPlacements.Count.ShouldBe(1);
		} finally {
			pathProvider.Cleanup();
		}
	}

	/// <summary>
	/// ウィンドウの位置・大きさを持たない旧形式の状態ファイルを読み込んだ場合、未保存の状態（復元しない）になることを確認します。
	/// </summary>
	[Fact]
	public void StateStore_LoadLegacyJsonWithoutWindowPlacement_HasNoSize() {
		var pathProvider = new StubAppPathProvider();
		try {
			Directory.CreateDirectory(Path.GetDirectoryName(pathProvider.StateFilePath)!);
			File.WriteAllText(pathProvider.StateFilePath, """
			{
			  "Version": 1,
			  "AppState": {},
			  "Tabs": [],
			  "Windows": [
			    { "WindowId": "6f1f7a2e-4f43-4a0a-9a51-3a1b5d1c2e11", "TabIds": [] }
			  ]
			}
			""");

			var services = CreateStateStoreServiceCollection(pathProvider);
			using var sp = services.BuildServiceProvider();
			var stateStore = sp.GetRequiredService<IStateStore>();

			var window = stateStore.RootState.Windows.ShouldHaveSingleItem();
			window.Placement.HasSize.ShouldBeFalse();
			window.Placement.IsMaximized.ShouldBeFalse();
			stateStore.RootState.AppState.SubWindowPlacements.Count.ShouldBe(0);
		} finally {
			pathProvider.Cleanup();
		}
	}

	/// <summary>
	/// 拡大率を保存していなかったころの状態ファイルを読み込んだ場合、大きさは読み込まれ、拡大率は未保存として扱われることを確認します。
	/// </summary>
	[Fact]
	public void StateStore_LoadPlacementWithoutScale_HasSizeButNoScale() {
		var pathProvider = new StubAppPathProvider();
		try {
			Directory.CreateDirectory(Path.GetDirectoryName(pathProvider.StateFilePath)!);
			File.WriteAllText(pathProvider.StateFilePath, """
			{
			  "Version": 1,
			  "AppState": {
			    "SubWindowPlacements": [
			      { "Key": "ConfigWindow", "X": 10, "Y": 20, "Width": 1120, "Height": 760, "IsMaximized": false }
			    ]
			  },
			  "Tabs": [],
			  "Windows": []
			}
			""");

			var services = CreateStateStoreServiceCollection(pathProvider);
			using var sp = services.BuildServiceProvider();
			var placement = sp.GetRequiredService<IStateStore>().RootState.AppState.SubWindowPlacements.ShouldHaveSingleItem();

			placement.HasSize.ShouldBeTrue();
			placement.Width.ShouldBe(1120);
			placement.HasScale.ShouldBeFalse();
		} finally {
			pathProvider.Cleanup();
		}
	}

	/// <summary>
	/// 最近使った検索条件が、保存して読み込み直しても種類と順番を保つことと、その項目がない以前の状態ファイルでは空になることを確認します。
	/// </summary>
	[Fact]
	public void StateStore_SaveAndLoad_RestoresRecentSearchConditions() {
		var pathProvider = new StubAppPathProvider();
		ServiceProvider BuildProvider() {
			var services = CreateStateStoreServiceCollection(pathProvider);
			services.AddTransient<WordSearchCondition>();
			services.AddTransient<AlbumSearchCondition>();
			return services.BuildServiceProvider();
		}
		try {
			using (var saveSp = BuildProvider()) {
				var stateStore = saveSp.GetRequiredService<IStateStore>();
				var recent = saveSp.GetRequiredService<AppStateModel>().RecentSearchConditions;
				recent.ShouldBeEmpty();
				recent.Add(new WordSearchCondition { Word = "cat", IsExcluded = true });
				recent.Add(new AlbumSearchCondition { AlbumPath = "Travel/2026", IncludeSubAlbums = true });
				stateStore.Save();
			}

			using var loadSp = BuildProvider();
			loadSp.GetRequiredService<IStateStore>().RootState.AppState.RecentSearchConditions
				.Select(x => x.DisplayText).ShouldBe(["NOT Word=cat", "Album=Travel/2026&IncludeSubAlbums"]);

			File.WriteAllText(pathProvider.StateFilePath, """{ "Version": 1, "AppState": {}, "Tabs": [], "Windows": [] }""");
			using var legacySp = BuildProvider();
			legacySp.GetRequiredService<IStateStore>().RootState.AppState.RecentSearchConditions.ShouldBeEmpty();
		} finally {
			pathProvider.Cleanup();
		}
	}

	private static ServiceCollection CreateStateStoreServiceCollection(IAppPathProvider pathProvider) {
		var services = new ServiceCollection();
		services.AddLogging();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Store.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton(pathProvider);
		services.AddSingleton<AppNotificationDispatcher>();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		return services;
	}
}