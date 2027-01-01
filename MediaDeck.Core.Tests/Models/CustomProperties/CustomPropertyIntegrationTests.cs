using System.ComponentModel;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Files.Sort;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.MediaItemTypes.Pdf.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.CustomProperties;

/// <summary>
/// カスタムプロパティの設定と値が、検索・並べ替え・一覧に反映されることを、アプリと同じ登録内容の DI コンテナで検証するテスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class CustomPropertyIntegrationTests : IAsyncLifetime {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly StubAppPathProvider _pathProvider = new();
	private readonly ServiceProvider _provider;
	private readonly IServiceScope _scope;
	private readonly CustomPropertiesManager _manager;
	private readonly CustomPropertyValueEditor _editor;
	private readonly ISearchConditionNotificationDispatcher _dispatcher;
	private CustomPropertyDefinition _price = null!;
	private CustomPropertyDefinition _purpose = null!;

	/// <summary>
	/// アプリと同じ登録内容で、UI に依存するサービスだけを差し替えた DI コンテナを構築します。
	/// </summary>
	public CustomPropertyIntegrationTests() {
		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(x => {
			x();
			return Task.CompletedTask;
		});
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Func<Task>>())).Returns<Func<Task>>(x => x());
		var services = new ServiceCollection();
		services.AddLogging();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		MediaDeck.MediaItemTypes.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Core.DIRegistration.AddGeneratedServices(services);
		MediaDeck.Store.DIRegistration.AddGeneratedServices(services);
		services.AddSingleton<IDbContextFactory<MediaDeckDbContext>>(this._dbFactory);
		services.AddSingleton<IStringProvider, StubStringProvider>();
		services.AddSingleton<IAppPathProvider>(this._pathProvider);
		services.AddSingleton(uiDispatcher.Object);
		services.AddSingleton(Mock.Of<ILocationFactory>());
		services.AddSingleton(Mock.Of<IPdfDocumentOperator>());
		this._provider = services.BuildServiceProvider();
		this._scope = this._provider.CreateScope();
		this._manager = this._provider.GetRequiredService<CustomPropertiesManager>();
		this._editor = this._provider.GetRequiredService<CustomPropertyValueEditor>();
		this._dispatcher = this.Get<ISearchConditionNotificationDispatcher>();
	}

	/// <summary>
	/// ファイル 3 件と、2 件に価格、1 件に用途が入った状態にします。
	/// </summary>
	public async Task InitializeAsync() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2), TestMediaItems.Create(3));
		this._price = await TestCustomProperties.AddPropertyAsync(this._manager, "価格", CustomPropertyValueType.Number);
		this._purpose = await TestCustomProperties.AddPropertyAsync(this._manager, "用途", CustomPropertyValueType.Choice, false, "壁紙", "印刷");
		await this._editor.SetAsync([1], this._price.Id, CustomPropertyValue.FromNumber(100));
		await this._editor.SetAsync([3], this._price.Id, CustomPropertyValue.FromNumber(20));
		await this._editor.SetAsync([2], this._purpose.Id, CustomPropertyValue.FromChoice(this._purpose.Choices[0].Id));
		this.Get<FolderRepository>().RootFolder.Value = new FolderObject(null, string.Empty, []);
		this.Get<AlbumRepository>().RootAlbum.Value = new AlbumObject(null, string.Empty, []);
	}

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public async Task DisposeAsync() {
		this._scope.Dispose();
		await this._provider.DisposeAsync();
		this._dbFactory.Dispose();
		this._pathProvider.Cleanup();
	}

	/// <summary>
	/// 検索の候補に、設定したカスタムプロパティが作り付けのプロパティより前に出て、名前の変更と削除に追従することを検証します。
	/// </summary>
	[Fact]
	public async Task Suggestions_FollowDefinitions() {
		var conditions = this.Get<SearchConditionManager>();
		this.SuggestedPropertyIds(conditions, "価格").ShouldBe([this._price.Id]);
		this.SuggestedPropertyIds(conditions, "prop.用").ShouldBe([this._purpose.Id]);
		this.SuggestedPropertyIds(conditions, "存在しない").ShouldBeEmpty();

		await this._manager.RenameAsync(this._price.Id, "rating price");
		this.SuggestedPropertyIds(conditions, "価格").ShouldBeEmpty();
		var suggestions = conditions.GetSuggestions("rat", new StubStringProvider());
		suggestions.Select(x => x.Condition).OfType<CustomPropertySearchCondition>().ShouldHaveSingleItem().CustomPropertyId.ShouldBe(this._price.Id);

		await this._manager.DeleteAsync(this._price.Id);
		this.SuggestedPropertyIds(conditions, "rat").ShouldBeEmpty();
	}

	/// <summary>
	/// プロパティや選択肢を削除すると、それを使っている条件を、検索欄・最近使った条件・戻る操作の履歴から取り除くことを検証します。
	/// </summary>
	[Fact]
	public async Task DeletedDefinition_IsRemovedFromSearch() {
		var conditions = this.Get<SearchConditionManager>();
		var recent = this.Get<RecentSearchConditionHistory>();
		var history = this.Get<SearchNavigationHistory>();
		var price = this.Condition(this._price, CustomPropertySearchOperator.GreaterThan, CustomPropertyValue.FromNumber(50));
		var purpose = this.Condition(this._purpose, CustomPropertySearchOperator.Equal, CustomPropertyValue.FromChoice(this._purpose.Choices[0].Id));
		var word = new WordSearchCondition { Word = "a" };
		foreach (var condition in new ISearchCondition[] { price, purpose, word }) {
			this._dispatcher.AddRequest.OnNext(condition);
			recent.Add(condition);
		}
		conditions.SearchConditions.Count.ShouldBe(3);

		await this._manager.DeleteChoiceAsync(this._purpose.Choices[0].Id);
		conditions.SearchConditions.ShouldBe([price, word]);
		await this._manager.DeleteAsync(this._price.Id);

		conditions.SearchConditions.ShouldBe([word]);
		recent.Entries.ShouldHaveSingleItem().ShouldBeOfType<WordSearchCondition>();
		while (history.CanGoBack.CurrentValue) {
			history.GoBack();
			conditions.SearchConditions.OfType<CustomPropertySearchCondition>().ShouldBeEmpty();
		}
	}

	/// <summary>
	/// 検索と並べ替えが、カスタムプロパティの値で行われ、削除したプロパティの並べ替えは飛ばすことを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAndSort_UseCustomPropertyValues() {
		var library = this.Get<MediaContentLibrary>();
		var sort = this._provider.GetRequiredService<SearchDefinitionsConfigModel>().AddSortCondition();
		sort.AddSortItemObject(SortItemKey.CustomProperty, ListSortDirection.Ascending, this._price.Id);
		this.Get<TabStateModel>().SearchState.CurrentSortCondition.Value = sort.Id;
		var selector = this.Get<SortSelector>();
		selector.CurrentSortCondition.Value.ShouldBe(sort);

		this._dispatcher.AddRequest.OnNext(this.Condition(this._price, CustomPropertySearchOperator.HasValue, null));
		await WaitUntilAsync(() => LoadedIds(library).SequenceEqual([3, 1]));

		await this._manager.DeleteAsync(this._price.Id);
		sort.SortItemObjects.ShouldBeEmpty();
		await WaitUntilAsync(() => LoadedIds(library).SequenceEqual([1, 2, 3]));
	}

	/// <summary>
	/// 値はカード・ツールチップ・ステータスバーに出す設定のときだけ読み、出す設定に変えたときと値を変えたときは、読み込み済みのファイルに反映することを検証します。
	/// </summary>
	/// <param name="usesStatusBar">ステータスバーに出す場合は <c>true</c>、ツールチップに出す場合は <c>false</c></param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task LoadedFiles_HaveValuesOnlyWhenShown(bool usesStatusBar) {
		var config = this._provider.GetRequiredService<DisplayItemsConfigModel>();
		var library = this.Get<MediaContentLibrary>();
		this._dispatcher.ReloadRequested.OnNext(Unit.Default);
		await WaitUntilAsync(() => LoadedIds(library).Length == 3 && !library.IsSearching.Value);
		library.Files.ShouldAllBe(x => x.CustomPropertyValues == null);

		(usesStatusBar ? config.StatusBarItems : config.ToolTipItems).Value = [new(DisplayItemIds.CreateCustomPropertyItemId(this._price.Id))];
		await WaitUntilAsync(() => library.Files.All(x => x.CustomPropertyValues != null));
		this.PriceOf(library, 1).ShouldBe(100);
		this.PriceOf(library, 2).ShouldBeNull();

		await this._editor.SetAsync([2], this._price.Id, CustomPropertyValue.FromNumber(55));
		await WaitUntilAsync(() => this.PriceOf(library, 2) == 55);

		// 出す設定のまま検索し直すと、一覧と一緒に読み込む
		var previous = library.Files[0];
		this._dispatcher.ReloadRequested.OnNext(Unit.Default);
		await WaitUntilAsync(() => LoadedIds(library).Length == 3 && !library.IsSearching.Value && !library.Files.Contains(previous));
		this.PriceOf(library, 3).ShouldBe(20);
	}

	/// <summary>
	/// 条件が成り立つまで待ちます。
	/// </summary>
	/// <param name="condition">条件</param>
	private static async Task WaitUntilAsync(Func<bool> condition) {
		var deadline = DateTime.UtcNow + TestTimeouts.Wait;
		while (!condition()) {
			(DateTime.UtcNow < deadline).ShouldBeTrue("時間内に条件が成り立ちませんでした。");
			await Task.Delay(5);
		}
	}

	/// <summary>
	/// 一覧に読み込んだファイルの ID を、並び順に取得します。
	/// </summary>
	/// <param name="library">一覧</param>
	/// <returns>ファイルの ID</returns>
	private static long[] LoadedIds(MediaContentLibrary library) {
		return [.. library.Files.Select(x => x.Id)];
	}

	/// <summary>
	/// 読み込み済みのファイルが持つ価格を取得します。
	/// </summary>
	/// <param name="library">一覧</param>
	/// <param name="mediaItemId">ファイルの ID</param>
	/// <returns>価格。値がない場合は <see langword="null"/></returns>
	private double? PriceOf(MediaContentLibrary library, long mediaItemId) {
		return library.Files.First(x => x.Id == mediaItemId).CustomPropertyValues?.Get(this._price.Id).FirstOrDefault()?.Number;
	}

	/// <summary>
	/// 検索語の候補に出たカスタムプロパティの ID を取得します。
	/// </summary>
	/// <param name="conditions">検索条件の管理クラス</param>
	/// <param name="word">検索語</param>
	/// <returns>カスタムプロパティの ID</returns>
	private int[] SuggestedPropertyIds(SearchConditionManager conditions, string word) {
		return [.. conditions.GetSuggestions(word, new StubStringProvider()).Select(x => x.Condition).OfType<CustomPropertySearchCondition>().Select(x => x.CustomPropertyId)];
	}

	/// <summary>
	/// 比較方法と値を決めた条件を作ります。
	/// </summary>
	/// <param name="definition">カスタムプロパティ</param>
	/// <param name="searchOperator">比較方法</param>
	/// <param name="value">比べる値（いらない比較方法の場合は <see langword="null"/>）</param>
	/// <returns>条件</returns>
	private CustomPropertySearchCondition Condition(CustomPropertyDefinition definition, CustomPropertySearchOperator searchOperator, CustomPropertyValue? value) {
		return new CustomPropertySearchCondition(this._manager) { CustomPropertyId = definition.Id }
			.Configure(searchOperator, value is null ? string.Empty : CustomPropertySearch.Serialize(value));
	}

	/// <summary>
	/// タブごとのサービスを取得します。
	/// </summary>
	/// <typeparam name="T">サービスの型</typeparam>
	/// <returns>サービス</returns>
	private T Get<T>() where T : notnull {
		return this._scope.ServiceProvider.GetRequiredService<T>();
	}
}