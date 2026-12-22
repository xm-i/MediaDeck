using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Store.Config;
using MediaDeck.Store.State;
using Microsoft.Extensions.DependencyInjection;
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
		Directory.Delete(this._tempDir, true);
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
	/// 起動時に設定ファイルが一時的に読めなかっただけのとき、そのあとの保存で元の設定が失われないことを検証します。
	/// </summary>
	[Fact(Skip = "Issue #354")]
	public void Config_WhenTemporarilyUnreadable_DoesNotLoseOriginal() {
		using (var store = this.CreateConfigStore()) {
			store.Config.SearchDefinitions.AddFilteringCondition().DisplayName.Value = "my-filter";
			store.Save();
		}

		using (var store = LoadWhileLocked(this._configPath, this.CreateConfigStore)) {
			store.Save();
		}

		this.ExistsInAnyFile("my-filter").ShouldBeTrue();
	}

	/// <summary>
	/// 起動時に状態ファイルが一時的に読めなかっただけのとき、そのあとの保存で元のタブが失われないことを検証します。
	/// </summary>
	[Fact(Skip = "Issue #354")]
	public void State_WhenTemporarilyUnreadable_DoesNotLoseOriginal() {
		using (var store = this.CreateStateStore())
		using (var scope = this._serviceProvider.CreateScope()) {
			var tab = scope.ServiceProvider.GetRequiredService<TabStateModel>();
			tab.DisplayName.Value = "my-tab";
			store.RootState.Tabs.Add(tab);
			store.Save();
		}

		using (var store = LoadWhileLocked(this._statePath, this.CreateStateStore)) {
			store.Save();
		}

		this.ExistsInAnyFile("my-tab").ShouldBeTrue();
	}

	private static T LoadWhileLocked<T>(string path, Func<T> create) {
		using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
		return create();
	}

	private bool ExistsInAnyFile(string text) {
		return Directory.GetFiles(this._tempDir).Any(x => File.ReadAllText(x).Contains(text, StringComparison.Ordinal));
	}

	private ConfigStore CreateConfigStore() {
		return new ConfigStore(this._serviceProvider, this._serviceProvider.GetRequiredService<IAppPathProvider>());
	}

	private StateStore CreateStateStore() {
		return new StateStore(this._serviceProvider, this._serviceProvider.GetRequiredService<IAppPathProvider>());
	}
}