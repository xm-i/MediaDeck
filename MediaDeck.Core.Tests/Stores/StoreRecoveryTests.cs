using System.Globalization;
using System.Runtime.ExceptionServices;
using System.Text.Json.Nodes;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.ThumbnailFolder;
using MediaDeck.Store;
using MediaDeck.Store.Config;
using MediaDeck.Store.State;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Stores;

/// <summary>
/// 設定ファイルと状態ファイルが読み書きできないときに、利用者のデータを失わないことを検証するテスト。
/// </summary>
public sealed class StoreRecoveryTests : IDisposable {
	private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "MediaDeckStoreRecoveryTests_" + Guid.NewGuid().ToString("N"));
	private readonly string _configPath;
	private readonly string _statePath;
	private readonly ServiceProvider _serviceProvider;
	private readonly List<AppNotification> _notifications = [];
	private readonly IDisposable _subscription;

	/// <summary>
	/// <see cref="StoreRecoveryTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public StoreRecoveryTests() {
		Directory.CreateDirectory(this._tempDir);
		this._configPath = Path.Combine(this._tempDir, "MediaDeck.config");
		this._statePath = Path.Combine(this._tempDir, "MediaDeck.states");
		var pathProvider = new Mock<IAppPathProvider>();
		pathProvider.SetupGet(x => x.ConfigFilePath).Returns(this._configPath);
		pathProvider.SetupGet(x => x.BaseDirectory).Returns(FilePathConstants.BaseDirectory);
		pathProvider.SetupGet(x => x.StateFilePath).Returns(this._statePath);

		var services = new ServiceCollection();
		services.AddLogging();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<AppNotificationDispatcher>();
		services.AddSingleton<IStringProvider, StubStringProvider>();
		services.AddSingleton(pathProvider.Object);
		services.AddTransient<WordSearchCondition>();
		services.AddTransient<OrSeparatorSearchCondition>();
		this._serviceProvider = services.BuildServiceProvider();
		this._subscription = this._serviceProvider.GetRequiredService<AppNotificationDispatcher>().Notify.Subscribe(this._notifications.Add);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._subscription.Dispose();
		this._serviceProvider.Dispose();
		TestFiles.DeleteDirectory(this._tempDir);
	}

	/// <summary>
	/// タブの検索条件、並べ替え、グループの指定が、保存して開き直しても残ることを検証します。
	/// </summary>
	[Fact]
	public void State_SaveAndLoad_RestoresSearchOfTab() {
		var filterId = Guid.NewGuid();
		var sortId = Guid.NewGuid();
		using (var store = this.CreateStateStore())
		using (var scope = this._serviceProvider.CreateScope()) {
			var tab = scope.ServiceProvider.GetRequiredService<TabStateModel>();
			tab.SearchState.SearchCondition.Add(new WordSearchCondition { Word = "sea", IsExcluded = true });
			tab.SearchState.SearchCondition.Add(new OrSeparatorSearchCondition());
			tab.SearchState.CurrentFilteringConditions.Value = [filterId];
			tab.SearchState.CurrentSortCondition.Value = sortId;
			tab.SearchState.GroupKey.Value = GroupKey.Rate;
			tab.SearchState.ShowFolderGroupContents.Value = true;
			store.RootState.Tabs.Add(tab);
			store.Save();
		}

		using var reloaded = this.CreateStateStore();

		var state = reloaded.RootState.Tabs.ShouldHaveSingleItem().SearchState;
		state.SearchCondition.Count.ShouldBe(2);
		var word = state.SearchCondition[0].ShouldBeOfType<WordSearchCondition>();
		word.Word.ShouldBe("sea");
		word.IsExcluded.ShouldBeTrue();
		state.SearchCondition[1].ShouldBeOfType<OrSeparatorSearchCondition>();
		state.CurrentFilteringConditions.Value.ShouldBe([filterId]);
		state.CurrentSortCondition.Value.ShouldBe(sortId);
		state.GroupKey.Value.ShouldBe(GroupKey.Rate);
		state.ShowFolderGroupContents.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 状態ファイルが壊れているとき、元の内容が退避されて利用者へ通知され、次の保存で新しいファイルとして使えることを検証します。
	/// </summary>
	/// <param name="content">壊れたファイルの内容</param>
	[Theory]
	[InlineData("{ \"Tabs\": [")]
	[InlineData("{ \"Tabs\": \"文字列\" }")]
	public void State_WhenCorrupted_BacksUpOriginalAndRecovers(string content) {
		File.WriteAllText(this._statePath, content);

		using (var store = this.CreateStateStore()) {
			store.RootState.Tabs.ShouldBeEmpty();
			store.Save();
		}

		var backup = Directory.GetFiles(this._tempDir, "MediaDeck.states.corrupted-*").ShouldHaveSingleItem();
		File.ReadAllText(backup).ShouldBe(content);
		this._notifications.Count.ShouldBe(1);
		using var reloaded = this.CreateStateStore();
		this._notifications.Count.ShouldBe(1);
	}

	/// <summary>
	/// 破損したファイルを退避できなかったときは保存で上書きせず、退避できるようになってから保存することを検証します（#393）。
	/// </summary>
	[Fact]
	public void Save_WhenCorruptedFileCannotBeBackedUp_KeepsOriginalUntilBackupSucceeds() {
		const string corrupted = "{ 壊れた内容";
		File.WriteAllText(this._configPath, corrupted);
		File.WriteAllText(this._statePath, corrupted);
		// 退避先と同じ名前のフォルダを置いて、退避を失敗させる
		var now = DateTime.Now;
		var blockers = Enumerable.Range(-1, 120)
			.Select(x => string.Create(CultureInfo.InvariantCulture, $".corrupted-{now.AddSeconds(x):yyyyMMdd-HHmmss}"))
			.SelectMany(x => new[] { this._configPath + x, this._statePath + x })
			.ToArray();
		foreach (var blocker in blockers) {
			Directory.CreateDirectory(blocker);
		}
		using var config = this.CreateConfigStore();
		using var state = this.CreateStateStore();
		this._notifications.Clear();

		config.Save();
		state.Save();

		File.ReadAllText(this._configPath).ShouldBe(corrupted);
		File.ReadAllText(this._statePath).ShouldBe(corrupted);
		this._notifications.Count.ShouldBe(2);

		foreach (var blocker in blockers) {
			Directory.Delete(blocker);
		}
		config.Save();
		state.Save();

		foreach (var path in new[] { this._configPath, this._statePath }) {
			File.ReadAllText(path).ShouldNotBe(corrupted);
			File.ReadAllText(Directory.GetFiles(this._tempDir, Path.GetFileName(path) + ".corrupted-*").ShouldHaveSingleItem()).ShouldBe(corrupted);
		}
	}

	/// <summary>
	/// 保存できなかったことが利用者へ通知されることを検証します。
	/// </summary>
	[Fact]
	public void Save_WhenDestinationIsNotWritable_NotifiesForBothStores() {
		// 同じ名前のフォルダがあると、ファイルとして書き込めない
		Directory.CreateDirectory(this._configPath);
		Directory.CreateDirectory(this._statePath);
		using var config = this.CreateConfigStore();
		using var state = this.CreateStateStore();

		config.Save();
		state.Save();

		this._notifications.Count.ShouldBe(2);
	}

	/// <summary>
	/// 設定ファイルがあるのに読めないとき、既定値で始めずに例外を投げて元の設定を残し、読めるようになれば元どおり読み込めることを検証します。
	/// </summary>
	[Fact]
	public void Config_WhenUnreadable_ThrowsAndKeepsOriginal() {
		this.SaveConfigWithFilter("my-filter");
		var original = File.ReadAllText(this._configPath);

		using (TestFiles.OpenExclusive(this._configPath)) {
			Should.Throw<StoreFileUnreadableException>(this.CreateConfigStore).FilePath.ShouldBe(this._configPath);
		}

		File.ReadAllText(this._configPath).ShouldBe(original);
		using var reloaded = this.CreateConfigStore();
		reloaded.Config.SearchDefinitions.FilteringConditions.ShouldContain(x => x.DisplayName.Value == "my-filter");
	}

	/// <summary>
	/// 状態ファイルがあるのに読めないとき、既定値で始めずに例外を投げて元のタブを残し、読めるようになれば元どおり読み込めることを検証します。
	/// </summary>
	[Fact]
	public void State_WhenUnreadable_ThrowsAndKeepsOriginal() {
		this.SaveStateWithTab("my-tab");
		var original = File.ReadAllText(this._statePath);

		using (TestFiles.OpenExclusive(this._statePath)) {
			Should.Throw<StoreFileUnreadableException>(this.CreateStateStore).FilePath.ShouldBe(this._statePath);
		}

		File.ReadAllText(this._statePath).ShouldBe(original);
		using var reloaded = this.CreateStateStore();
		reloaded.RootState.Tabs.ShouldHaveSingleItem().DisplayName.Value.ShouldBe("my-tab");
	}

	/// <summary>
	/// 起動時に短い間だけ読めなかったとき、待って読み直し、保存済みの内容で始まることを検証します。
	/// </summary>
	[Fact]
	public void Load_WhenLockIsReleasedSoon_RestoresSavedContent() {
		this.SaveConfigWithFilter("my-filter");
		this.SaveStateWithTab("my-tab");

		using var config = LoadWhileLocked(this._configPath, this.CreateConfigStore);
		using var state = LoadWhileLocked(this._statePath, this.CreateStateStore);

		config.Config.SearchDefinitions.FilteringConditions.ShouldContain(x => x.DisplayName.Value == "my-filter");
		state.RootState.Tabs.ShouldHaveSingleItem().DisplayName.Value.ShouldBe("my-tab");
		this._notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// ファイルがまだないとき、既定値で始まり、保存でファイルが作られることを検証します。
	/// </summary>
	[Fact]
	public void Load_WhenFileDoesNotExist_StartsWithDefaultsAndSaveCreatesFile() {
		using var config = this.CreateConfigStore();
		using var state = this.CreateStateStore();
		state.RootState.Tabs.ShouldBeEmpty();
		File.Exists(this._configPath).ShouldBeFalse();
		File.Exists(this._statePath).ShouldBeFalse();

		config.Save();
		state.Save();

		File.Exists(this._configPath).ShouldBeTrue();
		File.Exists(this._statePath).ShouldBeTrue();
		this._notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// 自動保存した変更が、明示的に保存せずに終わっても次の起動で復元されることを検証します。
	/// </summary>
	[Fact]
	public async Task AutoSaveAsync_WhenChanged_ChangeSurvivesWithoutExplicitSave() {
		this.SaveConfigWithFilter("saved-filter");
		this.SaveStateWithTab("saved-tab");
		using var config = this.CreateConfigStore();
		using var state = this.CreateStateStore();
		config.Config.SearchDefinitions.AddFilteringCondition().DisplayName.Value = "new-filter";
		state.RootState.Tabs[0].DisplayName.Value = "new-tab";

		await config.AutoSaveAsync();
		await state.AutoSaveAsync();

		using var reloadedConfig = this.CreateConfigStore();
		using var reloadedState = this.CreateStateStore();
		reloadedConfig.Config.SearchDefinitions.FilteringConditions.ShouldContain(x => x.DisplayName.Value == "new-filter");
		reloadedState.RootState.Tabs.ShouldHaveSingleItem().DisplayName.Value.ShouldBe("new-tab");
	}

	/// <summary>
	/// 読み込んだあとや保存したあとに変更がなければ、自動保存がファイルに書き込まないことを検証します。
	/// </summary>
	[Fact]
	public async Task AutoSaveAsync_WhenNotChanged_DoesNotWrite() {
		this.SaveConfigWithFilter("my-filter");
		this.SaveStateWithTab("my-tab");
		using var config = this.CreateConfigStore();
		using var state = this.CreateStateStore();
		// 書き込まれればファイルが作り直されるため、消しておいて有無で判定する
		TestFiles.Delete(this._configPath);
		TestFiles.Delete(this._statePath);

		await config.AutoSaveAsync();
		await state.AutoSaveAsync();

		File.Exists(this._configPath).ShouldBeFalse();
		File.Exists(this._statePath).ShouldBeFalse();
	}

	/// <summary>
	/// 自動保存に失敗しても例外や通知を出さず、書き込めるようになれば次の自動保存で保存されることを検証します。
	/// </summary>
	[Fact]
	public async Task AutoSaveAsync_WhenWriteFails_IsSilentAndRetriesNextTime() {
		Directory.CreateDirectory(this._statePath);
		using var state = this.CreateStateStore();

		await state.AutoSaveAsync();
		await state.AutoSaveAsync();
		this._notifications.ShouldBeEmpty();

		Directory.Delete(this._statePath);
		await state.AutoSaveAsync();
		File.Exists(this._statePath).ShouldBeTrue();
	}

	/// <summary>
	/// 自動保存の書き込みを待っている間に明示的に保存された場合、写し取っておいた古い内容で上書きしないことを検証します。
	/// </summary>
	[Fact]
	public async Task AutoSaveAsync_WhenNewerContentIsSavedFirst_DoesNotOverwrite() {
		var path = Path.Combine(this._tempDir, "race.json");
		var isAutoSave = true;
		StoreFileWriter? writer = null;
		writer = new StoreFileWriter(() => path, () => {
			if (!isAutoSave) {
				return "newer";
			}
			// 自動保存が内容を写し取ってから書き込むまでの間に、新しい内容が保存された状態を作る
			isAutoSave = false;
			writer!.Save();
			return "older";
		}, () => { }, NullLogger.Instance);

		await writer.AutoSaveAsync();

		(await File.ReadAllTextAsync(path)).ShouldBe("newer");
	}

	private void SaveConfigWithFilter(string name) {
		using var store = this.CreateConfigStore();
		store.Config.SearchDefinitions.AddFilteringCondition().DisplayName.Value = name;
		store.Save();
	}

	private void SaveStateWithTab(string name) {
		using var store = this.CreateStateStore();
		using var scope = this._serviceProvider.CreateScope();
		var tab = scope.ServiceProvider.GetRequiredService<TabStateModel>();
		tab.DisplayName.Value = name;
		store.RootState.Tabs.Add(tab);
		store.Save();
	}

	/// <summary>
	/// 保存済みの設定に残っている同じ拡張子の重複が、読み込んだときに 1 つにまとまることを検証します（#402）。
	/// メディアタイプが違うものは、利用者が分けて設定したものとして残します。
	/// </summary>
	[Fact]
	public void Config_WithDuplicateExtensions_LoadsOnlyFirstOfEach() {
		int originalCount;
		using (var store = this.CreateConfigStore()) {
			var scan = store.Config.ScanConfig;
			originalCount = scan.TargetExtensions.Count;
			scan.AddTargetExtension(".wmv", MediaType.Video);
			scan.AddTargetExtension(".WMV", MediaType.Video);
			scan.AddTargetExtension(".ts", MediaType.Image);
			store.Save();
		}

		using var reloaded = this.CreateConfigStore();

		var extensions = reloaded.Config.ScanConfig.TargetExtensions;
		extensions.Count.ShouldBe(originalCount + 1);
		extensions.Where(x => x.Extension.Value.Equals(".wmv", StringComparison.OrdinalIgnoreCase)).ShouldHaveSingleItem().Extension.Value.ShouldBe(".wmv");
		extensions.Count(x => x.Extension.Value == ".ts").ShouldBe(2);
	}

	/// <summary>
	/// クラウドのみのファイルの扱いが、決めた番号で保存・復元されることを検証します。
	/// </summary>
	/// <param name="mode">保存する設定。</param>
	/// <param name="expectedValue">保存される番号。</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, 0)]
	[InlineData(CloudOnlyFileScanMode.Exclude, 1)]
	[InlineData(CloudOnlyFileScanMode.Download, 2)]
	public void Config_CloudOnlyFileScanMode_RoundTripsAsNumber(CloudOnlyFileScanMode mode, int expectedValue) {
		using (var store = this.CreateConfigStore()) {
			store.Config.ScanConfig.CloudOnlyFileScanMode.Value = mode;
			store.Save();
			// 設定モデルは使い回されるため、保存したファイルから読んだことが分かるように変えておく
			store.Config.ScanConfig.CloudOnlyFileScanMode.Value = (CloudOnlyFileScanMode)(-1);
		}
		var root = JsonNode.Parse(File.ReadAllText(this._configPath)).ShouldNotBeNull();
		var scan = root["ScanConfig"].ShouldNotBeNull().AsObject();
		scan["CloudOnlyFileScanMode"].ShouldNotBeNull().GetValue<int>().ShouldBe(expectedValue);

		using var reloaded = this.CreateConfigStore();

		reloaded.Config.ScanConfig.CloudOnlyFileScanMode.Value.ShouldBe(mode);
	}

	/// <summary>
	/// クラウドのみのファイルの扱いがない前の版の設定は、ほかの設定を保ったまま、ダウンロードせずに登録する設定として読み込むことを検証します。
	/// </summary>
	[Fact]
	public void Config_WithoutCloudOnlyFileScanMode_RegistersWithoutDownload() {
		this.SaveConfigWithFilter("前の版");
		var root = JsonNode.Parse(File.ReadAllText(this._configPath)).ShouldNotBeNull();
		root["ScanConfig"].ShouldNotBeNull().AsObject().Remove("CloudOnlyFileScanMode").ShouldBeTrue();
		File.WriteAllText(this._configPath, root.ToJsonString());

		using var previous = this.CreateConfigStore();

		previous.Config.ScanConfig.CloudOnlyFileScanMode.Value.ShouldBe(CloudOnlyFileScanMode.RegisterWithoutDownload);
		previous.Config.SearchDefinitions.FilteringConditions.ShouldContain(x => x.DisplayName.Value == "前の版");
	}

	/// <summary>
	/// データの保存先が変わっていても、設定の読み込みではフォルダを変えず、前の保存先のサムネイルを使い続ける選択も残ることを検証します。
	/// どちらの場所を使うかは、起動時に <see cref="ThumbnailFolderRelocationService"/> で決めます。
	/// </summary>
	[Fact]
	public void Config_WhenDataFolderIsMoved_KeepsSavedFolders() {
		var previous = Path.Combine(this._tempDir, "previous");
		using (var store = this.CreateConfigStore()) {
			store.Config.PathConfig.FollowBaseDirectory(previous);
			store.Config.PathConfig.KeepsPreviousThumbnails.Value = true;
			store.Save();
		}

		using var reloaded = this.CreateConfigStore();

		var paths = reloaded.Config.PathConfig;
		paths.ThumbnailFolderPath.Value.ShouldBe(Path.Combine(previous, "thumbs"));
		paths.TemporaryFolderPath.Value.ShouldBe(Path.Combine(previous, "temp"));
		paths.KeepsPreviousThumbnails.Value.ShouldBeTrue();
	}

	/// <summary>
	/// ファイルをほかのソフトが開いている状態で読み込みを始め、1 回目に読めなかったところで閉じます。
	/// 決めた時間のあとに別のスレッドで閉じると、CPU が忙しいときに、読み直しをあきらめるほうが先になることがあるためです。
	/// </summary>
	/// <typeparam name="T">読み込むストアの型</typeparam>
	/// <param name="path">開いておくファイルのパス</param>
	/// <param name="load">呼び出したスレッドで読み込む処理</param>
	/// <returns>読み込んだストア</returns>
	private static T LoadWhileLocked<T>(string path, Func<T> load) {
		using var fileLock = TestFiles.OpenExclusive(path);
		var threadId = Environment.CurrentManagedThreadId;
		var isReleased = false;
		void ReleaseOnFailure(object? sender, FirstChanceExceptionEventArgs e) {
			if (e.Exception is IOException && Environment.CurrentManagedThreadId == threadId) {
				isReleased = true;
				fileLock.Dispose();
			}
		}
		AppDomain.CurrentDomain.FirstChanceException += ReleaseOnFailure;
		try {
			var store = load();
			isReleased.ShouldBeTrue();
			return store;
		} finally {
			AppDomain.CurrentDomain.FirstChanceException -= ReleaseOnFailure;
		}
	}

	private ConfigStore CreateConfigStore() {
		return new ConfigStore(this._serviceProvider, this._serviceProvider.GetRequiredService<IAppPathProvider>());
	}

	private StateStore CreateStateStore() {
		return new StateStore(this._serviceProvider, this._serviceProvider.GetRequiredService<IAppPathProvider>());
	}
}