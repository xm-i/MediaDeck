using System.ComponentModel;
using System.Runtime.CompilerServices;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Store.Config;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Stores.Config;

public sealed class ConfigStoreTests : IDisposable {
	private readonly string _tempDirectory;
	private readonly string _testConfigFilePath;

	// We create a testable wrapper to override the virtual ConfigFilePath property
	private class TestableConfigStore : ConfigStore {
		// Use a static property to bypass the "virtual member call in constructor" issue
		// so that the path is available when the base constructor calls Load().
		public static string TestPath { get; set; } = string.Empty;

		protected override string ConfigFilePath {
			get {
				return TestPath;
			}
		}

		public TestableConfigStore(IServiceProvider service, IAppPathProvider pathProvider) : base(service, pathProvider) {
		}
	}

	public ConfigStoreTests() {
		this._tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
		Directory.CreateDirectory(this._tempDirectory);
		this._testConfigFilePath = Path.Combine(this._tempDirectory, "MediaDeck.config");

		TestableConfigStore.TestPath = this._testConfigFilePath;
	}

	public void Dispose() {
		if (Directory.Exists(this._tempDirectory)) {
			TestFiles.DeleteDirectory(this._tempDirectory);
		}
	}


	[Fact]
	public void Load_ThrowsException_CreatesDefaultConfig() {
		// Arrange
		Directory.CreateDirectory(Path.GetDirectoryName(this._testConfigFilePath)!);
		// Write invalid JSON to force JsonSerializer.Deserialize to throw JsonException
		File.WriteAllText(this._testConfigFilePath, "{ invalid json }");

		var services = new ServiceCollection();
		var mockConfig = (ConfigModel)RuntimeHelpers.GetUninitializedObject(typeof(ConfigModel));
		services.AddSingleton(mockConfig);
		services.AddLogging();
		services.AddSingleton<AppNotificationDispatcher>();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		var mockPathProvider = new Mock<IAppPathProvider>();
		mockPathProvider.Setup(x => x.ConfigFilePath).Returns(() => TestableConfigStore.TestPath);
		services.AddSingleton(mockPathProvider.Object);

		var serviceProvider = services.BuildServiceProvider();

		// Act
		var store = new TestableConfigStore(serviceProvider, mockPathProvider.Object); // Load is called in constructor

		// Assert
		store.Config.ShouldNotBeNull();
		store.Config.ShouldBeSameAs(mockConfig); // Should fallback to DI
	}

	/// <summary>
	/// 設定ファイルが破損している場合、既定値で起動する前に元のファイルが退避され、内容が保たれることを検証します。
	/// </summary>
	[Fact]
	public void Load_WhenConfigIsCorrupted_BacksUpOriginalFile() {
		// Arrange
		const string corruptedJson = "{ invalid json }";
		File.WriteAllText(this._testConfigFilePath, corruptedJson);

		var services = new ServiceCollection();
		var mockConfig = (ConfigModel)RuntimeHelpers.GetUninitializedObject(typeof(ConfigModel));
		services.AddSingleton(mockConfig);
		services.AddLogging();
		services.AddSingleton<AppNotificationDispatcher>();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		var mockPathProvider = new Mock<IAppPathProvider>();
		mockPathProvider.Setup(x => x.ConfigFilePath).Returns(() => TestableConfigStore.TestPath);
		services.AddSingleton(mockPathProvider.Object);
		var serviceProvider = services.BuildServiceProvider();

		// Act
		_ = new TestableConfigStore(serviceProvider, mockPathProvider.Object);

		// Assert
		var backups = Directory.GetFiles(this._tempDirectory, "MediaDeck.config.corrupted-*");
		backups.Length.ShouldBe(1);
		File.ReadAllText(backups[0]).ShouldBe(corruptedJson);
	}

	[Fact]
	public void Load_WhenAlreadyLoaded_DoesNotReplaceConfigInstance() {
		// Arrange
		var services = new ServiceCollection();
		var mockConfig = (ConfigModel)RuntimeHelpers.GetUninitializedObject(typeof(ConfigModel));
		services.AddSingleton(mockConfig);
		services.AddLogging();
		services.AddSingleton<AppNotificationDispatcher>();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		var mockPathProvider = new Mock<IAppPathProvider>();
		mockPathProvider.Setup(x => x.ConfigFilePath).Returns(() => TestableConfigStore.TestPath);
		services.AddSingleton(mockPathProvider.Object);

		var serviceProvider = services.BuildServiceProvider();
		var store = new TestableConfigStore(serviceProvider, mockPathProvider.Object);
		var initialConfig = store.Config;

		// Act: 既に読み込まれた状態で再度 Load を呼び出す
		store.Load();

		// Assert: Config のインスタンスが差し替えられていないことを検証
		store.Config.ShouldBeSameAs(initialConfig);
	}

	[Fact]
	public void Save_ThrowsException_DoesNotCrash() {
		// Arrange
		Directory.CreateDirectory(Path.GetDirectoryName(this._testConfigFilePath)!);

		var services = new ServiceCollection();
		var mockConfig = (ConfigModel)RuntimeHelpers.GetUninitializedObject(typeof(ConfigModel));
		services.AddSingleton(mockConfig);
		services.AddLogging();
		services.AddSingleton<AppNotificationDispatcher>();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		var mockPathProvider = new Mock<IAppPathProvider>();
		mockPathProvider.Setup(x => x.ConfigFilePath).Returns(() => TestableConfigStore.TestPath);
		services.AddSingleton(mockPathProvider.Object);

		var serviceProvider = services.BuildServiceProvider();

		var store = new TestableConfigStore(serviceProvider, mockPathProvider.Object);
		// Lock the file to force an IOException when Save tries to write to it
		using var fs = TestFiles.OpenExclusive(this._testConfigFilePath, FileMode.OpenOrCreate);

		// Act & Assert
		// Should not throw
		Should.NotThrow(() => store.Save());
	}

	[Fact]
	public void Save_WithInvalidFilePath_DoesNotThrow() {
		// Arrange
		TestableConfigStore.TestPath = string.Empty;

		var services = new ServiceCollection();
		var mockConfig = (ConfigModel)RuntimeHelpers.GetUninitializedObject(typeof(ConfigModel));
		services.AddSingleton(mockConfig);
		services.AddLogging();
		services.AddSingleton<AppNotificationDispatcher>();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
		var mockPathProvider = new Mock<IAppPathProvider>();
		mockPathProvider.Setup(x => x.ConfigFilePath).Returns(() => TestableConfigStore.TestPath);
		services.AddSingleton(mockPathProvider.Object);

		var serviceProvider = services.BuildServiceProvider();

		var store = new TestableConfigStore(serviceProvider, mockPathProvider.Object);

		// Act & Assert
		// Calling Save with an empty file path will cause an exception in Path.GetDirectoryName or File.WriteAllText
		// The test ensures the exception is caught and does not crash the application
		Should.NotThrow(() => store.Save());
	}

	[Fact]
	public void Save_WithInvalidDirectoryCondition_DoesNotThrow() {
		// Arrange: Set up an invalid directory condition that works cross-platform.
		// By setting the target file path to inside a file that already exists, Directory.CreateDirectory will throw an IOException.
		var tempFile = Path.GetTempFileName();
		TestableConfigStore.TestPath = Path.Combine(tempFile, "invalid_dir", "test.config");

		try {
			var services = new ServiceCollection();
			var mockConfig = (ConfigModel)RuntimeHelpers.GetUninitializedObject(typeof(ConfigModel));
			services.AddSingleton(mockConfig);
			services.AddLogging();
			services.AddSingleton<AppNotificationDispatcher>();
			services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();
			var mockPathProvider = new Mock<IAppPathProvider>();
			mockPathProvider.Setup(x => x.ConfigFilePath).Returns(() => TestableConfigStore.TestPath);
			services.AddSingleton(mockPathProvider.Object);

			var serviceProvider = services.BuildServiceProvider();

			var store = new TestableConfigStore(serviceProvider, mockPathProvider.Object);

			// Act & Assert
			Should.NotThrow(() => store.Save());
		} finally {
			if (File.Exists(tempFile)) {
				TestFiles.Delete(tempFile);
			}
		}
	}

	/// <summary>
	/// 既存のJSON設定ファイルに新しい環境設定項目（CheckForUpdatesOnStartup）が存在しない場合でもデフォルト値 true が維持され、falseへの変更が保存・復元できることを確認します。
	/// </summary>
	[Fact]
	public void Load_WhenCheckForUpdatesOnStartupIsMissing_PreservesDefaultTrueAndPersistsFalse() {
		// Arrange: 旧バージョンの設定JSON（CheckForUpdatesOnStartup を含まない）
		var legacyJson = """
			{
			  "Version": 1,
			  "EnvironmentConfig": {
			    "Theme": 0,
			    "SystemBackdrop": 1
			  }
			}
			""";
		File.WriteAllText(this._testConfigFilePath, legacyJson);

		var services = CreateConfigStoreTestServices();
		using var serviceProvider = services.BuildServiceProvider();
		var pathProvider = serviceProvider.GetRequiredService<IAppPathProvider>();

		// Act: 読み込み
		using var store = new TestableConfigStore(serviceProvider, pathProvider);

		// Assert: デフォルト値 true が保たれる
		store.Config.EnvironmentConfig.CheckForUpdatesOnStartup.Value.ShouldBeTrue();

		// Act: false に変更して保存し、別ストアで再読み込み
		store.Config.EnvironmentConfig.CheckForUpdatesOnStartup.Value = false;
		store.Save();

		using var reloadedStore = new TestableConfigStore(serviceProvider, pathProvider);

		// Assert: false が永続化されている
		reloadedStore.Config.EnvironmentConfig.CheckForUpdatesOnStartup.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 旧設定JSON（GroupKeyOrder なし）の読み込み時に既定順が復元され、変更した表示順が保存・再読み込みで永続化されることを確認します。
	/// </summary>
	[Fact]
	public void LoadAndSave_GroupKeyOrder_PreservesDefaultAndPersistsCustomOrder() {
		var legacyJson = """
			{
			  "Version": 1,
			  "SearchDefinitions": {}
			}
			""";
		File.WriteAllText(this._testConfigFilePath, legacyJson);

		var services = CreateConfigStoreTestServices();
		using var serviceProvider = services.BuildServiceProvider();
		var pathProvider = serviceProvider.GetRequiredService<IAppPathProvider>();

		using var store = new TestableConfigStore(serviceProvider, pathProvider);
		store.Config.SearchDefinitions.GroupKeyOrder.ShouldBe(SearchDefinitionsConfigModel.DefaultGroupKeyOrder);

		// カスタム順へ変更して保存
		var folderIndex = store.Config.SearchDefinitions.GroupKeyOrder.IndexOf(GroupKey.Folder);
		store.Config.SearchDefinitions.MoveGroupKey(folderIndex, 0);
		var expectedOrder = store.Config.SearchDefinitions.GroupKeyOrder.ToArray();
		store.Save();

		using var reloadedStore = new TestableConfigStore(serviceProvider, pathProvider);
		reloadedStore.Config.SearchDefinitions.GroupKeyOrder.ShouldBe(expectedOrder);
	}

	/// <summary>
	/// 重複・未定義値・欠損キーを含む GroupKeyOrder を読み込んだ際に、既存順序を保ちつつ正規化されることを確認します。
	/// </summary>
	[Fact]
	public void Load_WhenGroupKeyOrderHasDuplicatesUnknownsAndMissingKeys_NormalizesOrder() {
		var partialJson = """
			{
			  "Version": 1,
			  "SearchDefinitions": {
			    "GroupKeyOrder": [ 9, 4, 9, 999, 6 ]
			  }
			}
			""";
		File.WriteAllText(this._testConfigFilePath, partialJson);

		var services = CreateConfigStoreTestServices();
		using var serviceProvider = services.BuildServiceProvider();
		var pathProvider = serviceProvider.GetRequiredService<IAppPathProvider>();

		using var store = new TestableConfigStore(serviceProvider, pathProvider);
		var order = store.Config.SearchDefinitions.GroupKeyOrder;

		order.Count.ShouldBe(SearchDefinitionsConfigModel.DefaultGroupKeyOrder.Count);
		order[0].ShouldBe(GroupKey.Extension);
		order[1].ShouldBe(GroupKey.Folder);
		order[2].ShouldBe(GroupKey.Rate);
		order.Distinct().Count().ShouldBe(SearchDefinitionsConfigModel.DefaultGroupKeyOrder.Count);
		foreach (var key in SearchDefinitionsConfigModel.DefaultGroupKeyOrder) {
			order.ShouldContain(key);
		}
	}

	/// <summary>
	/// 旧設定JSON（CreateLargeThumbnail / LargeThumbnailSize なし）を読み込んだ際にデフォルト値（true / 1920）が維持され、変更が永続化されることを確認します。
	/// </summary>
	[Fact]
	public void Load_WhenLargeThumbnailConfigIsMissing_PreservesDefaultsAndPersistsChanges() {
		var legacyJson = """
			{
			  "Version": 1,
			  "ThumbnailConfig": {
			    "ThumbnailSize": 300
			  }
			}
			""";
		File.WriteAllText(this._testConfigFilePath, legacyJson);

		var services = CreateConfigStoreTestServices();
		using var serviceProvider = services.BuildServiceProvider();
		var pathProvider = serviceProvider.GetRequiredService<IAppPathProvider>();

		using var store = new TestableConfigStore(serviceProvider, pathProvider);
		store.Config.ThumbnailConfig.ThumbnailSize.Value.ShouldBe(300);
		store.Config.ThumbnailConfig.CreateLargeThumbnail.Value.ShouldBeTrue();
		store.Config.ThumbnailConfig.LargeThumbnailSize.Value.ShouldBe(1920);

		store.Config.ThumbnailConfig.CreateLargeThumbnail.Value = false;
		store.Config.ThumbnailConfig.LargeThumbnailSize.Value = 1280;
		store.Save();

		using var reloadedStore = new TestableConfigStore(serviceProvider, pathProvider);
		reloadedStore.Config.ThumbnailConfig.CreateLargeThumbnail.Value.ShouldBeFalse();
		reloadedStore.Config.ThumbnailConfig.LargeThumbnailSize.Value.ShouldBe(1280);
	}

	/// <summary>
	/// 旧設定JSON（DetailDateSearchPrecision なし）を読み込んだ際に既定値 Day が保たれ、変更が保存・再読み込みで永続化されることを確認します。
	/// </summary>
	[Fact]
	public void Load_WhenDetailDateSearchPrecisionIsMissing_PreservesDefaultDayAndPersistsChanges() {
		File.WriteAllText(this._testConfigFilePath, """
			{
			  "Version": 1,
			  "SearchConfig": {
			    "InitialLoadCount": 300
			  }
			}
			""");

		using (var provider = CreateConfigStoreTestServices().BuildServiceProvider())
		using (var store = new TestableConfigStore(provider, provider.GetRequiredService<IAppPathProvider>())) {
			store.Config.SearchConfig.InitialLoadCount.Value.ShouldBe(300);
			store.Config.SearchConfig.DetailDateSearchPrecision.Value.ShouldBe(DetailDateSearchPrecision.Day);

			store.Config.SearchConfig.DetailDateSearchPrecision.Value = DetailDateSearchPrecision.Hour;
			store.Save().ShouldBeTrue();
		}

		using var reloadedProvider = CreateConfigStoreTestServices().BuildServiceProvider();
		using var reloadedStore = new TestableConfigStore(reloadedProvider, reloadedProvider.GetRequiredService<IAppPathProvider>());
		reloadedStore.Config.SearchConfig.DetailDateSearchPrecision.Value.ShouldBe(DetailDateSearchPrecision.Hour);
	}

	/// <summary>
	/// 日付の形式と週の始まりのない旧設定JSONでは「自動」になり、変更した値と「自動」に戻した値がどちらも保存・復元できることを検証します。
	/// </summary>
	[Fact]
	public void LoadAndSave_DateSettings_PreservesDefaultsAndPersistsChanges() {
		File.WriteAllText(this._testConfigFilePath, """
			{
			  "Version": 1,
			  "LanguageConfig": {
			    "Language": "ja-JP"
			  }
			}
			""");

		LoadThenSave(x => {
			x.Language.Value.ShouldBe("ja-JP");
			x.DateFormat.Value.ShouldBe(AppDateFormat.Default);
			x.FirstDayOfWeek.Value.ShouldBeNull();
			x.DateFormat.Value = AppDateFormat.DayMonthYearDot;
			x.FirstDayOfWeek.Value = DayOfWeek.Sunday;
		});
		LoadThenSave(x => {
			x.DateFormat.Value.ShouldBe(AppDateFormat.DayMonthYearDot);
			x.FirstDayOfWeek.Value.ShouldBe(DayOfWeek.Sunday);
			x.DateFormat.Value = AppDateFormat.Default;
			x.FirstDayOfWeek.Value = null;
		});
		LoadThenSave(x => {
			x.DateFormat.Value.ShouldBe(AppDateFormat.Default);
			x.FirstDayOfWeek.Value.ShouldBeNull();
		});

		// 設定のモデルは DI のシングルトンのため、アプリの再起動と同じく毎回プロバイダーから作り直す
		static void LoadThenSave(Action<LanguageConfigModel> action) {
			using var serviceProvider = CreateConfigStoreTestServices().BuildServiceProvider();
			using var store = new TestableConfigStore(serviceProvider, serviceProvider.GetRequiredService<IAppPathProvider>());
			action(store.Config.LanguageConfig);
			store.Save().ShouldBeTrue();
		}
	}

	/// <summary>
	/// 複数のスレッドから同時に保存しても、保存エラーにならず、読み込める設定ファイルが残ることを検証します。
	/// </summary>
	[Fact]
	public async Task Save_ConcurrentCalls_DoNotFailAndKeepValidFile() {
		var services = CreateConfigStoreTestServices();
		using var serviceProvider = services.BuildServiceProvider();
		var pathProvider = serviceProvider.GetRequiredService<IAppPathProvider>();
		var notifications = new List<MediaDeck.Composition.Objects.AppNotification>();
		using var subscription = serviceProvider.GetRequiredService<AppNotificationDispatcher>().Notify.Subscribe(notification => {
			lock (notifications) {
				notifications.Add(notification);
			}
		});
		using var store = new TestableConfigStore(serviceProvider, pathProvider);

		await Task.WhenAll(Enumerable.Range(0, 16).Select(i => Task.Run(() => {
			store.Config.EnvironmentConfig.CheckForUpdatesOnStartup.Value = i % 2 == 0;
			store.Save();
		})));

		notifications.ShouldBeEmpty();
		Directory.GetFiles(this._tempDirectory, "*.tmp").ShouldBeEmpty();
		using var reloadedStore = new TestableConfigStore(serviceProvider, pathProvider);
		reloadedStore.Config.EnvironmentConfig.CheckForUpdatesOnStartup.Value.ShouldBe(store.Config.EnvironmentConfig.CheckForUpdatesOnStartup.Value);
	}

	/// <summary>
	/// <see cref="DurationFilterItemObject"/> を含むフィルター条件が JSON へ保存・復元できることを検証します。
	/// </summary>
	[Fact]
	public void SaveAndLoad_WithDurationFilterItemObject_RoundTripsCorrectly() {
		var services = CreateConfigStoreTestServices();
		services.AddTransient<DurationFilterItemObject>();
		using var serviceProvider = services.BuildServiceProvider();
		var pathProvider = serviceProvider.GetRequiredService<IAppPathProvider>();

		using (var store = new TestableConfigStore(serviceProvider, pathProvider)) {
			var filter = store.Config.SearchDefinitions.AddFilteringCondition();
			filter.DisplayName.Value = "Short Videos";
			filter.FilterItemObjects.Add(new DurationFilterItemObject {
				MinSeconds = 60d,
				MaxSeconds = 600d
			});
			store.Save();
		}

		using var reloadedStore = new TestableConfigStore(serviceProvider, pathProvider);
		var reloadedFilter = reloadedStore.Config.SearchDefinitions.FilteringConditions.ShouldHaveSingleItem();
		reloadedFilter.DisplayName.Value.ShouldBe("Short Videos");
		var durationItem = reloadedFilter.FilterItemObjects.ShouldHaveSingleItem().ShouldBeOfType<DurationFilterItemObject>();
		durationItem.MinSeconds.ShouldBe(60d);
		durationItem.MaxSeconds.ShouldBe(600d);
	}

	/// <summary>
	/// カスタムプロパティを使うソート条件と表示する項目が JSON へ保存・復元でき、使っていない条件の ID は空のままになることを検証します。
	/// </summary>
	[Fact]
	public void SaveAndLoad_WithCustomProperty_RoundTripsCorrectly() {
		using var serviceProvider = CreateConfigStoreTestServices().BuildServiceProvider();
		var pathProvider = serviceProvider.GetRequiredService<IAppPathProvider>();
		Guid conditionId;

		using (var store = new TestableConfigStore(serviceProvider, pathProvider)) {
			var sort = store.Config.SearchDefinitions.AddSortCondition();
			sort.AddSortItemObject(SortItemKey.CustomProperty, ListSortDirection.Descending, 12);
			sort.AddSortItemObject(SortItemKey.Rate, ListSortDirection.Ascending);
			conditionId = sort.Id;
			store.Config.DisplayItemsConfig.ToolTipItems.Value = [new(DisplayItemIds.CreateCustomPropertyItemId(12))];
			store.Save();
		}

		using var reloadedStore = new TestableConfigStore(serviceProvider, pathProvider);
		reloadedStore.Config.SearchDefinitions.SortConditions.Single(x => x.Id == conditionId).SortItemObjects
			.Select(x => (x.SortItemKey, x.Direction, x.CustomPropertyId))
			.ShouldBe([(SortItemKey.CustomProperty, ListSortDirection.Descending, 12), (SortItemKey.Rate, ListSortDirection.Ascending, null)]);
		reloadedStore.Config.DisplayItemsConfig.ToolTipItems.Value.ShouldNotBeNull().ShouldHaveSingleItem().Item.ShouldBe("CustomProperty:12");
	}

	/// <summary>
	/// <see cref="ConfigStore"/> のシリアライズ/デシリアライズテスト用に最小構成のDIコンテナを構築します。
	/// </summary>
	/// <returns>構成済みの <see cref="ServiceCollection"/></returns>
	private static ServiceCollection CreateConfigStoreTestServices() {
		var services = new ServiceCollection();
		services.AddLogging();
		services.AddSingleton<AppNotificationDispatcher>();
		services.AddSingleton<MediaDeck.Composition.Interfaces.IStringProvider, StubStringProvider>();

		var mockPathProvider = new Mock<IAppPathProvider>();
		mockPathProvider.Setup(x => x.ConfigFilePath).Returns(() => TestableConfigStore.TestPath);
		services.AddSingleton(mockPathProvider.Object);

		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);

		return services;
	}

	/// <summary>
	/// サブフォルダーの設定がない以前の設定ファイルでは「含める・除外なし」になり、変更した設定は保存・再読み込みで保たれることを確認します。
	/// </summary>
	[Fact]
	public void Load_WhenSubfolderSettingsAreMissing_IncludesSubfoldersAndPersistsChanges() {
		var legacyJson = """
			{
			  "Version": 1,
			  "FolderManagerConfig": {
			    "Folders": [
			      { "FolderPath": "/photos", "IsGroupingRoot": false, "ScanOnStartup": true }
			    ]
			  }
			}
			""";
		File.WriteAllText(this._testConfigFilePath, legacyJson);
		var services = CreateConfigStoreTestServices();
		using var serviceProvider = services.BuildServiceProvider();
		var pathProvider = serviceProvider.GetRequiredService<IAppPathProvider>();

		using var store = new TestableConfigStore(serviceProvider, pathProvider);
		var folder = store.Config.FolderManagerConfig.Folders.ShouldHaveSingleItem();
		folder.FolderPath.ShouldBe("/photos");
		folder.IncludeSubfolders.ShouldBeTrue();
		folder.ExcludedFolders.ShouldBeEmpty();

		folder.IncludeSubfolders = false;
		folder.ExcludedFolders.Add("/photos/skip");
		store.Save();

		using var reloadedStore = new TestableConfigStore(serviceProvider, pathProvider);
		var reloaded = reloadedStore.Config.FolderManagerConfig.Folders.ShouldHaveSingleItem();
		reloaded.IncludeSubfolders.ShouldBeFalse();
		reloaded.ExcludedFolders.ShouldBe(["/photos/skip"]);
	}

	/// <summary>
	/// 表示する項目の設定がない以前の設定ファイルでは初期状態になり、変更した設定は保存・再読み込みで保たれ、
	/// すべて外した状態と初期状態に戻した状態も区別して保存されることを検証します。
	/// </summary>
	[Fact]
	public void Load_WhenDisplayItemsAreMissing_UsesDefaultsAndPersistsChanges() {
		File.WriteAllText(this._testConfigFilePath, """{ "Version": 1 }""");
		var services = CreateConfigStoreTestServices();
		using var serviceProvider = services.BuildServiceProvider();
		var pathProvider = serviceProvider.GetRequiredService<IAppPathProvider>();

		using (var store = new TestableConfigStore(serviceProvider, pathProvider)) {
			var config = store.Config.DisplayItemsConfig;
			config.DetailPaneItems.Value.ShouldBeNull();
			config.OverlayItems.Value.ShouldBeNull();
			config.InfoRows.Value.ShouldBeNull();
			config.ToolTipItems.Value.ShouldBeNull();
			config.StatusBarItems.Value.ShouldBeNull();

			config.DetailPaneItems.Value = [new(DisplayItemIds.FileSize), new(DisplayItemIds.FileName)];
			config.OverlayItems.Value = [new(DisplayItemIds.Rate, OverlayCorner.BottomLeft)];
			config.InfoRows.Value = [[new(DisplayItemIds.FileName), new(DisplayItemIds.FileSize)], [new(DisplayItemIds.Tags)]];
			config.ToolTipItems.Value = [new(DisplayItemIds.FilePath), new(DisplayItemIds.Rate)];
			config.StatusBarItems.Value = [new(DisplayItemIds.FileName), new(DisplayItemIds.CreateCustomPropertyItemId(3))];
			store.Save();
		}

		using (var store = new TestableConfigStore(serviceProvider, pathProvider)) {
			var config = store.Config.DisplayItemsConfig;
			config.DetailPaneItems.Value.ShouldBe([new(DisplayItemIds.FileSize), new(DisplayItemIds.FileName)]);
			config.OverlayItems.Value.ShouldBe([new(DisplayItemIds.Rate, OverlayCorner.BottomLeft)]);
			var rows = config.InfoRows.Value.ShouldNotBeNull();
			rows.Length.ShouldBe(2);
			rows[0].ShouldBe([new(DisplayItemIds.FileName), new(DisplayItemIds.FileSize)]);
			rows[1].ShouldBe([new(DisplayItemIds.Tags)]);
			config.ToolTipItems.Value.ShouldBe([new(DisplayItemIds.FilePath), new(DisplayItemIds.Rate)]);
			config.StatusBarItems.Value.ShouldBe([new(DisplayItemIds.FileName), new(DisplayItemIds.CreateCustomPropertyItemId(3))]);

			config.DetailPaneItems.Value = null;
			config.OverlayItems.Value = [];
			config.ToolTipItems.Value = [];
			config.StatusBarItems.Value = [];
			store.Save();
		}

		using var reloadedStore = new TestableConfigStore(serviceProvider, pathProvider);
		reloadedStore.Config.DisplayItemsConfig.DetailPaneItems.Value.ShouldBeNull();
		reloadedStore.Config.DisplayItemsConfig.OverlayItems.Value.ShouldNotBeNull().ShouldBeEmpty();
		reloadedStore.Config.DisplayItemsConfig.InfoRows.Value.ShouldNotBeNull().Length.ShouldBe(2);
		reloadedStore.Config.DisplayItemsConfig.ToolTipItems.Value.ShouldNotBeNull().ShouldBeEmpty();
		reloadedStore.Config.DisplayItemsConfig.StatusBarItems.Value.ShouldNotBeNull().ShouldBeEmpty();
	}

	/// <summary>
	/// 別のバージョンが保存した知らない項目や、null の要素が入っていても、読み込めることを検証します。
	/// </summary>
	[Fact]
	public void Load_WhenDisplayItemsContainUnknownValues_DoesNotFail() {
		File.WriteAllText(
			this._testConfigFilePath,
			"""
			{
			  "Version": 1,
			  "DisplayItemsConfig": {
			    "DetailPaneItems": [{ "Item": "FileName" }, { "Item": "FutureItem", "Size": 1 }, null, {}],
			    "OverlayItems": [{ "Item": "FutureItem", "Corner": 9 }, null, { "Item": "Rate", "Corner": 2 }],
			    "InfoRows": [null, [{ "Item": "FutureItem" }], [{ "Item": "Rate" }, null]],
			    "ToolTipItems": [null, { "Item": "FutureItem" }, { "Item": "Tags" }],
			    "StatusBarItems": [{ "Item": "FutureItem" }, null, { "Item": "FileSize" }, { "Item": "FileSize" }]
			  }
			}
			""");
		var services = CreateConfigStoreTestServices();
		using var serviceProvider = services.BuildServiceProvider();

		using var store = new TestableConfigStore(serviceProvider, serviceProvider.GetRequiredService<IAppPathProvider>());

		var config = store.Config.DisplayItemsConfig;
		DisplayItemCatalog.ResolveDetailPaneItems(config.DetailPaneItems.Value).ShouldBe([DisplayItemIds.FileName]);
		DisplayItemCatalog.ResolveOverlayItems(config.OverlayItems.Value).ShouldBe([new(DisplayItemIds.Rate, OverlayCorner.BottomLeft)]);
		DisplayItemCatalog.ResolveInfoRows(config.InfoRows.Value).ShouldHaveSingleItem().ShouldBe([DisplayItemIds.Rate]);
		DisplayItemCatalog.ResolveToolTipItems(config.ToolTipItems.Value).ShouldBe([DisplayItemIds.Tags]);
		DisplayItemCatalog.ResolveStatusBarItems(config.StatusBarItems.Value).ShouldBe([DisplayItemIds.FileSize]);
	}

	/// <summary>
	/// 設定ファイルが存在しない場合に既定値としてダークテーマが適用され、保存・再読み込みおよびライトテーマ・システム追従への変更が永続化されることを確認します。
	/// </summary>
	[Fact]
	public void Load_WhenConfigFileDoesNotExist_UsesDarkThemeDefaultAndPersistsChange() {
		var services = CreateConfigStoreTestServices();
		using var serviceProvider = services.BuildServiceProvider();
		var pathProvider = serviceProvider.GetRequiredService<IAppPathProvider>();

		using (var store = new TestableConfigStore(serviceProvider, pathProvider)) {
			store.Config.EnvironmentConfig.Theme.Value.ShouldBe(AppTheme.Dark);
			store.Save();
		}

		using (var reloadedStore = new TestableConfigStore(serviceProvider, pathProvider)) {
			reloadedStore.Config.EnvironmentConfig.Theme.Value.ShouldBe(AppTheme.Dark);
			reloadedStore.Config.EnvironmentConfig.Theme.Value = AppTheme.Light;
			reloadedStore.Save();
		}

		using (var lightStore = new TestableConfigStore(serviceProvider, pathProvider)) {
			lightStore.Config.EnvironmentConfig.Theme.Value.ShouldBe(AppTheme.Light);
			lightStore.Config.EnvironmentConfig.Theme.Value = AppTheme.Default;
			lightStore.Save();
		}

		using var defaultStore = new TestableConfigStore(serviceProvider, pathProvider);
		defaultStore.Config.EnvironmentConfig.Theme.Value.ShouldBe(AppTheme.Default);
	}

	/// <summary>
	/// 既存のJSON設定ファイルで Theme が欠落している場合はダークテーマが適用され、Theme が明記されている場合は既存値が上書きされずに維持されることを確認します。
	/// </summary>
	[Fact]
	public void Load_WhenThemeIsMissingOrPresentInJson_UsesDarkDefaultOrPreservesValue() {
		var services = CreateConfigStoreTestServices();
		using var serviceProvider = services.BuildServiceProvider();
		var pathProvider = serviceProvider.GetRequiredService<IAppPathProvider>();

		File.WriteAllText(
			this._testConfigFilePath,
			"""
			{
			  "Version": 1,
			  "EnvironmentConfig": {
			    "SystemBackdrop": 1
			  }
			}
			""");
		using (var missingThemeStore = new TestableConfigStore(serviceProvider, pathProvider)) {
			missingThemeStore.Config.EnvironmentConfig.Theme.Value.ShouldBe(AppTheme.Dark);
		}

		File.WriteAllText(
			this._testConfigFilePath,
			"""
			{
			  "Version": 1,
			  "EnvironmentConfig": {
			    "Theme": 0,
			    "SystemBackdrop": 1
			  }
			}
			""");
		using var preservedThemeStore = new TestableConfigStore(serviceProvider, pathProvider);
		preservedThemeStore.Config.EnvironmentConfig.Theme.Value.ShouldBe(AppTheme.Default);
	}
}