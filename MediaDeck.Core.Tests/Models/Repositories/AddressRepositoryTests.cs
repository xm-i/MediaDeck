using System.Collections.Specialized;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Maps;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Repositories;

/// <summary>
/// <see cref="AddressRepository"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class AddressRepositoryTests : IDisposable {
	private readonly List<SqliteTestDbFactory> _dbFactories = [];

	/// <inheritdoc />
	public void Dispose() {
		foreach (var factory in this._dbFactories) {
			factory.Dispose();
		}
	}

	/// <summary>
	/// 座標ごとの住所階層・ファイル件数合算・同一種別連続階層・除外種別・特殊ノード（未取得／取得不可）を検証します。
	/// </summary>
	[Fact]
	public async Task Load_BuildsHierarchyCountsDuplicateTypesAndSpecialNodes() {
		var dbFactory = this.CreateDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var tokyo = CreatePosition(35.68, 139.76, true, ("country", "日本"), ("region", "東京"), ("postcode", "100-0001"), ("country_code", "JP"), ("locality", "千代田区"));
			var ny = CreatePosition(40.75, -73.98, true, ("country", "United States"), ("locality", "Manhattan"), ("locality", "New York"));
			var unacquired = CreatePosition(34.69, 135.50, false);
			var unavailable = CreatePosition(0.0, 0.0, true);
			db.Positions.AddRange(tokyo, ny, unacquired, unavailable);
			db.MediaItems.AddRange(
				CreateMediaItem(1, 35.68, 139.76),
				CreateMediaItem(2, 35.68, 139.76),
				CreateMediaItem(3, 40.75, -73.98),
				CreateMediaItem(4, 34.69, 135.50),
				CreateMediaItem(5, 0.0, 0.0),
				CreateMediaItem(6, null, null));
			await db.SaveChangesAsync();
		}

		using var sut = CreateSut(dbFactory, out _, out _);
		await sut.Load();

		var root = sut.RootAddress.Value.ShouldNotBeNull();
		root.FileCount.ShouldBe(5);
		// 既定は北から順（NY 40.75 → 日本 35.68）、特殊ノードは末尾固定
		root.ChildAddresses.Select(x => (x.NodePath, x.DisplayName, x.FileCount)).ShouldBe([
			("country:United States", "United States", 1L),
			("country:日本", "日本", 2L),
			(AddressObject.UnacquiredNodePath, "SearchToken_Address_NotAcquired", 1L),
			(AddressObject.UnavailableNodePath, "SearchToken_Address_Unavailable", 1L),
		]);

		// postcode / country_code が除外され、東京 -> 千代田区 の 2 階層が並ぶ
		var jp = root.ChildAddresses.Single(x => x.DisplayName == "日本");
		var tokyoNode = jp.ChildAddresses.Single();
		tokyoNode.DisplayName.ShouldBe("東京");
		tokyoNode.FileCount.ShouldBe(2);
		var chiyoda = tokyoNode.ChildAddresses.Single();
		chiyoda.DisplayName.ShouldBe("千代田区");
		chiyoda.ToolTipText.ShouldBe("日本 / 東京 / 千代田区");
		chiyoda.FileCount.ShouldBe(2);

		// 同一種別 (locality -> locality) が欠落しない
		var us = root.ChildAddresses.Single(x => x.DisplayName == "United States");
		var manhattan = us.ChildAddresses.Single();
		manhattan.DisplayName.ShouldBe("Manhattan");
		var newYork = manhattan.ChildAddresses.Single();
		newYork.DisplayName.ShouldBe("New York");
		newYork.NodePath.ShouldBe("country:United States/locality:Manhattan/locality:New York");

		// 特殊ノードにもツールチップが入る
		root.ChildAddresses.Single(x => x.IsYet).ToolTipText.ShouldBe("SearchToken_Address_NotAcquired");
		root.ChildAddresses.Single(x => x.IsFailure).ToolTipText.ShouldBe("SearchToken_Address_Unavailable");
	}

	/// <summary>
	/// 再読み込み時の <see cref="AddressObject.MergeFrom"/> による展開状態維持、
	/// <see cref="TabStateModel.ExpandedAddressPaths"/> の永続化・復元、および検索条件経路の自動展開を検証します。
	/// </summary>
	[Fact]
	public async Task Load_PreservesExpansionPersistsPathsAndRestoresSearchConditionPath() {
		var dbFactory = this.CreateDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.Positions.Add(CreatePosition(35.68, 139.76, true, ("country", "日本"), ("region", "東京"), ("locality", "千代田区")));
			db.MediaItems.Add(CreateMediaItem(1, 35.68, 139.76));
			await db.SaveChangesAsync();
		}

		// 検索条件経路（日本 -> 東京 -> 千代田区）の親が自動展開される
		var tabState = CreateTabState();
		var countryAddr = new Address { Type = "country", Name = "日本" };
		var regionAddr = new Address { Parent = countryAddr, Type = "region", Name = "東京" };
		var cityAddr = new Address { Parent = regionAddr, Type = "locality", Name = "千代田区" };
		tabState.SearchState.SearchCondition.Add(new AddressSearchCondition { Address = cityAddr, IncludeSubDirectories = true });

		using var sut = CreateSut(dbFactory, out _, out _, tabState);
		await sut.Load();

		var jp = sut.RootAddress.Value.ChildAddresses.Single();
		var tokyo = jp.ChildAddresses.Single();
		var chiyoda = tokyo.ChildAddresses.Single();
		jp.IsExpanded.ShouldBeTrue();
		tokyo.IsExpanded.ShouldBeTrue();
		chiyoda.IsExpanded.ShouldBeFalse();
		tabState.ExpandedAddressPaths.ShouldBe(["country:日本", "country:日本/region:東京"]);

		// 2 回目の読み込みで件数だけが増えても、既存ノードと展開状態が維持される
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.MediaItems.Add(CreateMediaItem(2, 35.68, 139.76));
			await db.SaveChangesAsync();
		}
		await sut.Load();

		sut.RootAddress.Value.ChildAddresses.Single().ShouldBeSameAs(jp);
		jp.FileCount.ShouldBe(2);
		jp.IsExpanded.ShouldBeTrue();
		tokyo.IsExpanded.ShouldBeTrue();
		tabState.ExpandedAddressPaths.ShouldBe(["country:日本", "country:日本/region:東京"]);

		// 別インスタンスで ExpandedAddressPaths から展開状態を復元できる
		var tabState2 = CreateTabState();
		tabState2.ExpandedAddressPaths.Add("country:日本");
		using var sut2 = CreateSut(dbFactory, out _, out _, tabState2);
		await sut2.Load();
		sut2.RootAddress.Value.ChildAddresses.Single().IsExpanded.ShouldBeTrue();
		sut2.RootAddress.Value.ChildAddresses.Single().ChildAddresses.Single().IsExpanded.ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="AddressRepository.SetAddressCondition"/> が、足すときは同じ行の住所条件だけを入れ替えてフォルダ条件を残し、
	/// 追加先を指定しないときは今の条件をすべて外すことを検証します。
	/// </summary>
	[Fact]
	public async Task SetAddressCondition_SwapsAddressWhenAddingAndClearsOthersOtherwise() {
		var dbFactory = this.CreateDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.Positions.AddRange(
				CreatePosition(35.68, 139.76, true, ("country", "日本"), ("region", "東京")),
				CreatePosition(34.69, 135.50, true, ("country", "日本"), ("region", "大阪")));
			db.MediaItems.AddRange(CreateMediaItem(1, 35.68, 139.76), CreateMediaItem(2, 34.69, 135.50));
			await db.SaveChangesAsync();
		}

		using var sut = CreateSut(dbFactory, out var updateSubject, out _);
		await sut.Load();
		var jp = sut.RootAddress.Value.ChildAddresses.Single();
		var osaka = jp.ChildAddresses.Single(x => x.DisplayName == "大阪");
		var tokyo = jp.ChildAddresses.Single(x => x.DisplayName == "東京");

		var conditions = new ObservableList<ISearchCondition> {
			new FolderSearchCondition { FolderPath = "photos", IncludeSubDirectories = true },
			new AddressSearchCondition { Address = osaka.Address, IncludeSubDirectories = true },
		};
		using var sub = updateSubject.Subscribe(action => action(conditions));

		sut.SetAddressCondition(tokyo, SearchConditionRowTarget.FirstRow);

		conditions.Count.ShouldBe(2);
		conditions.OfType<FolderSearchCondition>().ShouldHaveSingleItem().FolderPath.ShouldBe("photos");
		conditions.OfType<AddressSearchCondition>().ShouldHaveSingleItem().Address.Name.ShouldBe("東京");

		// 新しい OR 行へ追加
		sut.SetAddressCondition(osaka, SearchConditionRowTarget.ForNewRow());
		SearchConditionRows.GetRowCount(conditions).ShouldBe(2);
		conditions.OfType<AddressSearchCondition>().Select(x => x.Address.Name).ShouldBe(["東京", "大阪"]);

		// 追加先を指定しないと、ほかの行も含めて外し、この場所だけにする
		sut.SetAddressCondition(osaka);
		conditions.ShouldHaveSingleItem().ShouldBeOfType<AddressSearchCondition>().Address.Name.ShouldBe("大阪");
	}

	/// <summary>
	/// <see cref="AddressRepositorySortOrder"/> の既定値（北から順）および件数順・名前順への切り替えで、
	/// 既存ノードインスタンスと展開状態が維持されること、特殊ノードが末尾に固定されることを検証します。
	/// </summary>
	[Fact]
	public async Task Load_AndSortOrderSwitch_SortsByNorthToSouthCountAndName() {
		var dbFactory = this.CreateDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			// North (38.0, 139.0): 1件 / East (35.0, 140.0): 2件 / West (35.0, 135.0): 2件 / South (33.0, 131.0): 4件
			// 子階層も北から順・件数順・名前順で並ぶことを確認する
			db.Positions.AddRange(
				CreatePosition(38.0, 139.0, true, ("country", "CountryA"), ("region", "Delta")),
				CreatePosition(35.0, 140.0, true, ("country", "CountryA"), ("region", "Alpha")),
				CreatePosition(35.0, 135.0, true, ("country", "CountryA"), ("region", "Charlie")),
				CreatePosition(33.0, 131.0, true, ("country", "CountryA"), ("region", "Bravo")),
				CreatePosition(34.0, 136.0, true, ("country", "CountryA"), ("region", "Alpha"), ("locality", "SouthWard")),
				CreatePosition(36.0, 136.0, true, ("country", "CountryA"), ("region", "Alpha"), ("locality", "NorthWard")),
				CreatePosition(10.0, 10.0, false));
			db.MediaItems.AddRange(
				CreateMediaItem(1, 38.0, 139.0),
				CreateMediaItem(2, 35.0, 140.0),
				CreateMediaItem(3, 35.0, 140.0),
				CreateMediaItem(4, 35.0, 135.0),
				CreateMediaItem(5, 35.0, 135.0),
				CreateMediaItem(6, 33.0, 131.0),
				CreateMediaItem(7, 33.0, 131.0),
				CreateMediaItem(8, 33.0, 131.0),
				CreateMediaItem(9, 33.0, 131.0),
				CreateMediaItem(10, 34.0, 136.0),
				CreateMediaItem(11, 36.0, 136.0),
				CreateMediaItem(12, 10.0, 10.0));
			await db.SaveChangesAsync();
		}

		using var sut = CreateSut(dbFactory, out _, out var tabState);
		await sut.Load();

		sut.SortOrder.Value.ShouldBe(AddressRepositorySortOrder.NorthToSouth);
		var root = sut.RootAddress.Value.ShouldNotBeNull();
		var country = root.ChildAddresses[0];
		var alpha = country.ChildAddresses.Single(x => x.DisplayName == "Alpha");
		// Alpha は (35.0*2 + 34.0 + 36.0)/4 = 35.0, 経度 (140.0*2 + 136.0 + 136.0)/4 = 138.0（East寄り）
		// Charlie は 35.0, 経度 135.0（West寄り）のため、同緯度では Alpha -> Charlie の順
		country.ChildAddresses.Select(x => x.DisplayName).ShouldBe(["Delta", "Alpha", "Charlie", "Bravo"]);
		alpha.ChildAddresses.Select(x => x.DisplayName).ShouldBe(["NorthWard", "SouthWard"]);
		root.ChildAddresses.Select(x => x.NodePath).ShouldBe(["country:CountryA", AddressObject.UnacquiredNodePath]);

		// WinUI 3 の TreeViewNode は Move 通知を無視するため、Remove / Add が使われることと、
		// Remove 中にコンテナー解放を模擬した IsExpanded = false が起きても展開状態が維持されることを検証する
		var observedActions = new List<NotifyCollectionChangedAction>();
		country.ChildAddresses.CollectionChanged += (_, e) => {
			observedActions.Add(e.Action);
			if (e.Action == NotifyCollectionChangedAction.Remove && e.OldItems?.Contains(alpha) == true) {
				alpha.IsExpanded = false;
			}
		};

		// 展開状態とノードインスタンスの維持を確認しながら件数順へ切り替え
		country.IsExpanded = true;
		alpha.IsExpanded = true;
		await SwitchSortOrderAndWaitAsync(sut, AddressRepositorySortOrder.Count);

		sut.RootAddress.Value.ChildAddresses[0].ShouldBeSameAs(country);
		country.IsExpanded.ShouldBeTrue();
		alpha.IsExpanded.ShouldBeTrue();
		tabState.ExpandedAddressPaths.ShouldContain("country:CountryA");
		tabState.ExpandedAddressPaths.ShouldContain("country:CountryA/region:Alpha");
		// 件数順: Bravo (4) = Alpha (4) -> 同数は北から順 (Alpha 35.0 > Bravo 33.0)、次に Charlie (2)、Delta (1)
		country.ChildAddresses.Select(x => x.DisplayName).ShouldBe(["Alpha", "Bravo", "Charlie", "Delta"]);
		alpha.ChildAddresses.Select(x => x.DisplayName).ShouldBe(["NorthWard", "SouthWard"]);
		root.ChildAddresses.Select(x => x.NodePath).ShouldBe(["country:CountryA", AddressObject.UnacquiredNodePath]);

		// 名前順へ切り替え
		await SwitchSortOrderAndWaitAsync(sut, AddressRepositorySortOrder.Name);

		sut.RootAddress.Value.ChildAddresses[0].ShouldBeSameAs(country);
		country.IsExpanded.ShouldBeTrue();
		alpha.IsExpanded.ShouldBeTrue();
		country.ChildAddresses.Select(x => x.DisplayName).ShouldBe(["Alpha", "Bravo", "Charlie", "Delta"]);
		alpha.ChildAddresses.Select(x => x.DisplayName).ShouldBe(["NorthWard", "SouthWard"]);
		root.ChildAddresses.Select(x => x.NodePath).ShouldBe(["country:CountryA", AddressObject.UnacquiredNodePath]);

		observedActions.ShouldNotContain(NotifyCollectionChangedAction.Move);
		observedActions.ShouldContain(NotifyCollectionChangedAction.Remove);
		observedActions.ShouldContain(NotifyCollectionChangedAction.Add);
	}

	/// <summary>
	/// 並び順を変更し、<see cref="AddressRepository.RootAddress"/> の再通知完了まで決定的に待機します。
	/// </summary>
	private static async Task SwitchSortOrderAndWaitAsync(AddressRepository sut, AddressRepositorySortOrder sortOrder) {
		var reordered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var sub = sut.RootAddress.Skip(1).Subscribe(_ => reordered.TrySetResult());
		sut.SortOrder.Value = sortOrder;
		await reordered.Task.WaitAsync(TestTimeouts.Wait);
	}

	/// <summary>
	/// <see cref="FileNotifications.PositionsUpdated"/> 発行時に自動で再読み込みされることを検証します。
	/// </summary>
	[Fact]
	public async Task PositionsUpdated_TriggersReload() {
		var dbFactory = this.CreateDbFactory();
		using var sut = CreateSut(dbFactory, out _, out _);
		await sut.Load();
		sut.RootAddress.Value.ChildAddresses.ShouldBeEmpty();

		var updated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var sub = sut.RootAddress
			.Where(root => root is { ChildAddresses.Count: 1 })
			.Subscribe(_ => updated.TrySetResult());

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			db.Positions.Add(CreatePosition(35.68, 139.76, true, ("country", "日本")));
			db.MediaItems.Add(CreateMediaItem(1, 35.68, 139.76));
			await db.SaveChangesAsync();
		}

		FileNotifications.PositionsUpdated.OnNext(Unit.Default);
		await updated.Task.WaitAsync(TestTimeouts.Wait);

		sut.RootAddress.Value.ChildAddresses.Single().DisplayName.ShouldBe("日本");
	}

	private SqliteTestDbFactory CreateDbFactory() {
		var factory = new SqliteTestDbFactory();
		this._dbFactories.Add(factory);
		return factory;
	}

	private static TabStateModel CreateTabState() {
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		return services.BuildServiceProvider().GetRequiredService<TabStateModel>();
	}

	private static AddressRepository CreateSut(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		out Subject<Action<ObservableList<ISearchCondition>>> updateSubject,
		out TabStateModel resolvedTabState,
		TabStateModel? tabState = null) {
		updateSubject = new Subject<Action<ObservableList<ISearchCondition>>>();
		var dispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(x => x.UpdateRequest).Returns(updateSubject);
		resolvedTabState = tabState ?? CreateTabState();
		return new AddressRepository(dbFactory, dispatcherMock.Object, resolvedTabState, new InlineUiDispatcher(), new StubStringProvider());
	}

	private static Position CreatePosition(double lat, double lon, bool isAcquired, params (string Type, string Name)[] addresses) {
		return new Position {
			Latitude = lat,
			Longitude = lon,
			IsAcquired = isAcquired,
			Addresses = addresses.Select((a, i) => new PositionAddress {
				Latitude = lat,
				Longitude = lon,
				SequenceNumber = i,
				Type = a.Type,
				Name = a.Name,
			}).ToList(),
		};
	}

	private static MediaItem CreateMediaItem(long id, double? lat, double? lon) {
		return TestMediaItems.Create(id, Path.Combine("photos", $"{id}.jpg"), configure: x => {
			x.DirectoryPath = "photos";
			x.Latitude = lat;
			x.Longitude = lon;
		});
	}

	private sealed class InlineUiDispatcher : IUiDispatcher {
		public bool HasThreadAccess {
			get {
				return true;
			}
		}

		public Task RunAsync(Action action) {
			action();
			return Task.CompletedTask;
		}

		public Task RunAsync(Func<Task> action) {
			return action();
		}

		public Task<T> RunAsync<T>(Func<T> func) {
			return Task.FromResult(func());
		}

		public Task<T> RunAsync<T>(Func<Task<T>> func) {
			return func();
		}
	}
}