using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.PropertyValues;
using Microsoft.EntityFrameworkCore;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.PropertyValues;

/// <summary>
/// <see cref="PropertyValueSuggestionProvider"/> の集計・絞り込み・キャッシュ無効化の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class PropertyValueSuggestionProviderTests {
	/// <summary>
	/// 組み込み 6 プロパティすべてで実データから候補を取得でき、件数降順・同数昇順（<see cref="MediaItem.FilePath"/> はパス昇順）で
	/// 空白値除外・大文字小文字統合が行われることを検証します。
	/// </summary>
	[Fact]
	public async Task GetMediaItemPropertyValuesAsync_ReturnsOrderedValuesForAllSixProperties() {
		using var dbFactory = new SqliteTestDbFactory();
		var dirA = Path.Combine("photos", "a");
		var dirB = Path.Combine("photos", "b");
		var dirC = Path.Combine("photos", "c");
		var path1 = Path.Combine(dirA, "01.jpg");
		var path2 = Path.Combine(dirA, "02.jpg");
		var path3 = Path.Combine(dirB, "03.jpg");
		var path4 = Path.Combine(dirC, "04.jpg");

		await SeedAsync(dbFactory, [
			CreateMediaItem(path1, dirA, "Alpha", "Canon", "EOS R5", "RF 24-70mm"),
			CreateMediaItem(path2, dirA, "alpha", "canon", "EOS R6", "RF 50mm"),
			CreateMediaItem(path3, dirB, "Beta", "Nikon", "Z 8", "RF 24-70mm"),
			CreateMediaItem(path4, dirC, "   ", "   ", null, string.Empty),
		]);

		using var provider = CreateIsolatedProvider(dbFactory);

		var filePaths = await provider.GetMediaItemPropertyValuesAsync("FilePath");
		filePaths.IsComplete.ShouldBeTrue();
		filePaths.Values.ShouldBe([path1, path2, path3, path4]);

		var dirs = await provider.GetMediaItemPropertyValuesAsync("DirectoryPath");
		dirs.IsComplete.ShouldBeTrue();
		dirs.Values.ShouldBe([dirA, dirB, dirC]);

		var descriptions = await provider.GetMediaItemPropertyValuesAsync("Description");
		descriptions.IsComplete.ShouldBeTrue();
		descriptions.Values.Count.ShouldBe(2);
		descriptions.Values[0].ShouldBe("Alpha", StringCompareShould.IgnoreCase);
		descriptions.Values[1].ShouldBe("Beta");

		var makes = await provider.GetMediaItemPropertyValuesAsync("CameraMake");
		makes.IsComplete.ShouldBeTrue();
		makes.Values.Count.ShouldBe(2);
		makes.Values[0].ShouldBe("Canon", StringCompareShould.IgnoreCase);
		makes.Values[1].ShouldBe("Nikon");

		var models = await provider.GetMediaItemPropertyValuesAsync("CameraModel");
		models.IsComplete.ShouldBeTrue();
		models.Values.ShouldBe(["EOS R5", "EOS R6", "Z 8"]);

		var lenses = await provider.GetMediaItemPropertyValuesAsync("LensModel");
		lenses.IsComplete.ShouldBeTrue();
		lenses.Values.ShouldBe(["RF 24-70mm", "RF 50mm"]);
	}

	/// <summary>
	/// 旧 DB（列に <c>COLLATE NOCASE</c> がない状態）でも <see cref="MediaItem.CameraMake"/> 等の
	/// 大文字・小文字の違いが同一グループにまとまることを検証します。
	/// </summary>
	[Fact]
	public async Task GetMediaItemPropertyValuesAsync_GroupsCaseInsensitivelyOnBinaryColumns() {
		using var dbFactory = new SqliteTestDbFactory();
		await RebuildMediaItemsWithoutNoCaseAsync(dbFactory);

		await SeedAsync(dbFactory, [
			CreateMediaItem(Path.Combine("dir", "1.jpg"), "dir", "Trip", "Canon", "EOS R5", "RF 50mm"),
			CreateMediaItem(Path.Combine("dir", "2.jpg"), "dir", "trip", "canon", "eos r5", "rf 50mm"),
			CreateMediaItem(Path.Combine("dir", "3.jpg"), "dir", "Sunset", "Nikon", "Z 8", "Z 50mm"),
		]);

		using var provider = CreateIsolatedProvider(dbFactory);

		var makes = await provider.GetMediaItemPropertyValuesAsync("CameraMake");
		makes.IsComplete.ShouldBeTrue();
		makes.Values.Count.ShouldBe(2);
		makes.Values[0].ShouldBe("Canon", StringCompareShould.IgnoreCase);
		makes.Values[1].ShouldBe("Nikon");

		var models = await provider.GetMediaItemPropertyValuesAsync("CameraModel");
		models.Values.Count.ShouldBe(2);
		models.Values[0].ShouldBe("EOS R5", StringCompareShould.IgnoreCase);

		var lenses = await provider.GetMediaItemPropertyValuesAsync("LensModel");
		lenses.Values.Count.ShouldBe(2);
		lenses.Values[0].ShouldBe("RF 50mm", StringCompareShould.IgnoreCase);

		var descriptions = await provider.GetMediaItemPropertyValuesAsync("Description");
		descriptions.Values.Count.ShouldBe(2);
		descriptions.Values[0].ShouldBe("Trip", StringCompareShould.IgnoreCase);
	}

	/// <summary>
	/// 未対応プロパティや 0 以下の <c>maxCount</c> が空結果・<c>IsComplete = true</c> を返すことを検証します。
	/// </summary>
	[Theory]
	[InlineData("Width", 50)]
	[InlineData("UnknownProperty", 50)]
	[InlineData("", 50)]
	[InlineData("CameraMake", 0)]
	[InlineData("CameraMake", -1)]
	public async Task GetMediaItemPropertyValuesAsync_UnsupportedOrZeroMax_ReturnsEmptyComplete(string propertyName, int maxCount) {
		using var dbFactory = new SqliteTestDbFactory();
		using var provider = CreateIsolatedProvider(dbFactory);

		var result = await provider.GetMediaItemPropertyValuesAsync(propertyName, maxCount: maxCount);
		result.Values.ShouldBeEmpty();
		result.IsComplete.ShouldBeTrue();
	}

	/// <summary>
	/// 文字型カスタムプロパティの値が対象プロパティ ID のみで件数降順・同数昇順・空白除外・大文字小文字無視で取得できることを検証します。
	/// </summary>
	[Fact]
	public async Task GetCustomPropertyValuesAsync_ReturnsOrderedValuesScopedToPropertyId() {
		using var dbFactory = new SqliteTestDbFactory();
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var p1 = new CustomProperty { PropertyName = "作者", ValueType = CustomPropertyValueType.Text, SortOrder = 0 };
			var p2 = new CustomProperty { PropertyName = "シリーズ", ValueType = CustomPropertyValueType.Text, SortOrder = 1 };
			db.CustomProperties.AddRange(p1, p2);
			var items = new[] {
				CreateMediaItem(Path.Combine("dir", "1.jpg"), "dir", string.Empty, null, null, null),
				CreateMediaItem(Path.Combine("dir", "2.jpg"), "dir", string.Empty, null, null, null),
				CreateMediaItem(Path.Combine("dir", "3.jpg"), "dir", string.Empty, null, null, null),
				CreateMediaItem(Path.Combine("dir", "4.jpg"), "dir", string.Empty, null, null, null),
			};
			db.MediaItems.AddRange(items);
			await db.SaveChangesAsync();

			db.MediaItemCustomProperties.AddRange(
				new MediaItemCustomProperty { MediaItemId = items[0].MediaItemId, CustomPropertyId = p1.CustomPropertyId, Seq = 0, Value = "Alice" },
				new MediaItemCustomProperty { MediaItemId = items[1].MediaItemId, CustomPropertyId = p1.CustomPropertyId, Seq = 0, Value = "alice" },
				new MediaItemCustomProperty { MediaItemId = items[2].MediaItemId, CustomPropertyId = p1.CustomPropertyId, Seq = 0, Value = "Bob" },
				new MediaItemCustomProperty { MediaItemId = items[3].MediaItemId, CustomPropertyId = p1.CustomPropertyId, Seq = 0, Value = "   " },
				new MediaItemCustomProperty { MediaItemId = items[0].MediaItemId, CustomPropertyId = p2.CustomPropertyId, Seq = 0, Value = "OtherSeries" });
			await db.SaveChangesAsync();

			using var provider = CreateIsolatedProvider(dbFactory);
			var result = await provider.GetCustomPropertyValuesAsync(p1.CustomPropertyId);
			result.IsComplete.ShouldBeTrue();
			result.Values.Count.ShouldBe(2);
			result.Values[0].ShouldBe("Alice", StringCompareShould.IgnoreCase);
			result.Values[1].ShouldBe("Bob");

			var zeroResult = await provider.GetCustomPropertyValuesAsync(p1.CustomPropertyId, maxCount: 0);
			zeroResult.Values.ShouldBeEmpty();
			zeroResult.IsComplete.ShouldBeTrue();
		}
	}

	/// <summary>
	/// 200 件以下のキャッシュヒット時に DB へ再アクセスせず、<see cref="SearchTextNormalizer"/> による
	/// 全角・半角・大文字・小文字を吸収した絞り込みが行われることを検証します。
	/// </summary>
	[Fact]
	public async Task CachedCompleteResult_FiltersInMemoryWithNormalization() {
		using var dbFactory = new SqliteTestDbFactory();
		await SeedAsync(dbFactory, [
			CreateMediaItem(Path.Combine("dir", "1.jpg"), "dir", string.Empty, "Canon", null, null),
			CreateMediaItem(Path.Combine("dir", "2.jpg"), "dir", string.Empty, "Sony Alpha", null, null),
			CreateMediaItem(Path.Combine("dir", "3.jpg"), "dir", string.Empty, "Nikon", null, null),
		]);

		using var provider = CreateIsolatedProvider(dbFactory);
		var initial = await provider.GetMediaItemPropertyValuesAsync("CameraMake");
		initial.IsComplete.ShouldBeTrue();
		initial.Values.Count.ShouldBe(3);

		// DB へ追加してもキャッシュ中は変化しない
		await SeedAsync(dbFactory, [
			CreateMediaItem(Path.Combine("dir", "4.jpg"), "dir", string.Empty, "Fujifilm", null, null),
		]);
		var cached = await provider.GetMediaItemPropertyValuesAsync("CameraMake");
		cached.Values.Count.ShouldBe(3);

		// 全角・小文字で絞り込み可能（DB 側の LIKE ではなくメモリ内の SearchTextNormalizer）
		var normalized = await provider.GetMediaItemPropertyValuesAsync("CameraMake", filter: "ｃａｎｏｎ");
		normalized.IsComplete.ShouldBeTrue();
		normalized.Values.ShouldBe(["Canon"]);
	}

	/// <summary>
	/// 200 件超（<c>IsComplete = false</c>）の場合に 201 件目以降も <c>filter</c> 指定で DB 検索でき、
	/// LIKE ワイルドカード（<c>%</c> / <c>_</c>）がエスケープされることを検証します。
	/// </summary>
	[Fact]
	public async Task MoreThan200Values_QueriesDatabaseWithEscapedLikeFilter() {
		using var dbFactory = new SqliteTestDbFactory();
		var dir = Path.Combine("photos", "bulk");
		var items = new List<MediaItem>();
		for (var i = 1; i <= 205; i++) {
			var suffix = i == 205 ? "tail_100%_item" : $"item-{i:D3}";
			items.Add(CreateMediaItem(
				Path.Combine(dir, $"{suffix}.jpg"),
				dir,
				$"desc-{i:D3}",
				$"make-{i:D3}",
				null,
				null));
		}
		// エスケープ確認用の紛らわしい項目（_ と % を文字リテラルとして区別できること）
		items.Add(CreateMediaItem(Path.Combine(dir, "tailX100ZZZitem.jpg"), dir, "desc_100%_hit", "make_100%_hit", null, null));
		items.Add(CreateMediaItem(Path.Combine(dir, "tailX100Yitem.jpg"), dir, "descX100ZZZhit", "makeX100ZZZhit", null, null));

		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var customProp = new CustomProperty { PropertyName = "メモ", ValueType = CustomPropertyValueType.Text, SortOrder = 0 };
			db.CustomProperties.Add(customProp);
			db.MediaItems.AddRange(items);
			await db.SaveChangesAsync();

			for (var i = 0; i < items.Count; i++) {
				var value = i == 204 ? "custom_100%_target" : i == 205 ? "customX100ZZZtarget" : $"val-{i:D3}";
				db.MediaItemCustomProperties.Add(new MediaItemCustomProperty {
					MediaItemId = items[i].MediaItemId,
					CustomPropertyId = customProp.CustomPropertyId,
					Seq = 0,
					Value = value,
				});
			}
			await db.SaveChangesAsync();

			using var provider = CreateIsolatedProvider(dbFactory);

			// FilePath
			var initialPaths = await provider.GetMediaItemPropertyValuesAsync("FilePath");
			initialPaths.IsComplete.ShouldBeFalse();
			initialPaths.Values.Count.ShouldBe(50);

			var filteredPaths = await provider.GetMediaItemPropertyValuesAsync("FilePath", filter: "tail_100%_item");
			filteredPaths.IsComplete.ShouldBeTrue();
			filteredPaths.Values.ShouldBe([Path.Combine(dir, "tail_100%_item.jpg")]);

			// グループ化列 (CameraMake)
			var initialMakes = await provider.GetMediaItemPropertyValuesAsync("CameraMake");
			initialMakes.IsComplete.ShouldBeFalse();

			var filteredMakes = await provider.GetMediaItemPropertyValuesAsync("CameraMake", filter: "_100%_");
			filteredMakes.IsComplete.ShouldBeTrue();
			filteredMakes.Values.ShouldBe(["make_100%_hit"]);

			// カスタムプロパティ
			var initialCustom = await provider.GetCustomPropertyValuesAsync(customProp.CustomPropertyId);
			initialCustom.IsComplete.ShouldBeFalse();

			var filteredCustom = await provider.GetCustomPropertyValuesAsync(customProp.CustomPropertyId, filter: "_100%_");
			filteredCustom.IsComplete.ShouldBeTrue();
			filteredCustom.Values.ShouldBe(["custom_100%_target"]);
		}
	}

	/// <summary>
	/// 各種通知および <see cref="PropertyValueSuggestionProvider.Invalidate"/> によって
	/// 対応するキャッシュだけが適切に無効化されることを検証します。
	/// </summary>
	[Fact]
	public async Task Notifications_InvalidateExpectedCaches() {
		using var dbFactory = new SqliteTestDbFactory();
		var initialItem = CreateMediaItem(Path.Combine("dir", "1.jpg"), "dir", "D1", "Canon", null, null);
		int propId;
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var prop = new CustomProperty { PropertyName = "作者", ValueType = CustomPropertyValueType.Text, SortOrder = 0 };
			db.CustomProperties.Add(prop);
			db.MediaItems.Add(initialItem);
			await db.SaveChangesAsync();
			propId = prop.CustomPropertyId;
			db.MediaItemCustomProperties.Add(new MediaItemCustomProperty {
				MediaItemId = initialItem.MediaItemId,
				CustomPropertyId = propId,
				Seq = 0,
				Value = "Alice",
			});
			await db.SaveChangesAsync();
		}

		using var fileRegistered = new Subject<MediaItem>();
		using var filesChanged = new Subject<Unit>();
		using var fileReanalyzed = new Subject<MediaItem>();
		using var reanalysisBatchCompleted = new Subject<Unit>();
		using var descriptionUpdated = new Subject<Unit>();
		using var customPropertiesUpdated = new Subject<IReadOnlyDictionary<long, CustomPropertyValueSet>>();
		using var provider = new PropertyValueSuggestionProvider(
			dbFactory,
			fileRegistered,
			filesChanged,
			fileReanalyzed,
			reanalysisBatchCompleted,
			descriptionUpdated,
			customPropertiesUpdated);

		(await provider.GetMediaItemPropertyValuesAsync("CameraMake")).Values.ShouldBe(["Canon"]);
		(await provider.GetCustomPropertyValuesAsync(propId)).Values.ShouldBe(["Alice"]);

		// FileRegistered は組み込みのみ無効化
		await AddMediaItemAndCustomValueAsync(dbFactory, "2.jpg", "Sony", propId, "Bob");
		fileRegistered.OnNext(initialItem);
		(await provider.GetMediaItemPropertyValuesAsync("CameraMake")).Values.ShouldContain("Sony");
		(await provider.GetCustomPropertyValuesAsync(propId)).Values.ShouldBe(["Alice"]);

		// CustomPropertiesUpdated はカスタムのみ無効化
		customPropertiesUpdated.OnNext(new Dictionary<long, CustomPropertyValueSet>());
		(await provider.GetCustomPropertyValuesAsync(propId)).Values.ShouldContain("Bob");

		// FileReanalyzed
		await SeedAsync(dbFactory, [CreateMediaItem(Path.Combine("dir", "3.jpg"), "dir", "D3", "Nikon", null, null)]);
		fileReanalyzed.OnNext(initialItem);
		(await provider.GetMediaItemPropertyValuesAsync("CameraMake")).Values.ShouldContain("Nikon");

		// ReanalysisBatchCompleted
		await SeedAsync(dbFactory, [CreateMediaItem(Path.Combine("dir", "4.jpg"), "dir", "D4", "Panasonic", null, null)]);
		reanalysisBatchCompleted.OnNext(Unit.Default);
		(await provider.GetMediaItemPropertyValuesAsync("CameraMake")).Values.ShouldContain("Panasonic");

		// DescriptionUpdated
		await SeedAsync(dbFactory, [CreateMediaItem(Path.Combine("dir", "5.jpg"), "dir", "D5", "Olympus", null, null)]);
		descriptionUpdated.OnNext(Unit.Default);
		(await provider.GetMediaItemPropertyValuesAsync("CameraMake")).Values.ShouldContain("Olympus");

		// FilesChanged は両方無効化
		await AddMediaItemAndCustomValueAsync(dbFactory, "6.jpg", "Leica", propId, "Charlie");
		filesChanged.OnNext(Unit.Default);
		(await provider.GetMediaItemPropertyValuesAsync("CameraMake")).Values.ShouldContain("Leica");
		(await provider.GetCustomPropertyValuesAsync(propId)).Values.ShouldContain("Charlie");

		// Invalidate は両方無効化
		await AddMediaItemAndCustomValueAsync(dbFactory, "7.jpg", "Pentax", propId, "Dave");
		provider.Invalidate();
		(await provider.GetMediaItemPropertyValuesAsync("CameraMake")).Values.ShouldContain("Pentax");
		(await provider.GetCustomPropertyValuesAsync(propId)).Values.ShouldContain("Dave");
	}

	/// <summary>
	/// 公開コンストラクタで生成した場合にグローバルな <see cref="FileNotifications"/> 通知でキャッシュが無効化されることを検証します。
	/// </summary>
	[Fact]
	public async Task PublicConstructor_InvalidatesOnGlobalFileNotifications() {
		using var dbFactory = new SqliteTestDbFactory();
		var item1 = CreateMediaItem(Path.Combine("dir", "1.jpg"), "dir", "D1", "Canon", null, null);
		int propId;
		await using (var db = await dbFactory.CreateDbContextAsync()) {
			var prop = new CustomProperty { PropertyName = "タグ補助", ValueType = CustomPropertyValueType.Text, SortOrder = 0 };
			db.CustomProperties.Add(prop);
			db.MediaItems.Add(item1);
			await db.SaveChangesAsync();
			propId = prop.CustomPropertyId;
			db.MediaItemCustomProperties.Add(new MediaItemCustomProperty {
				MediaItemId = item1.MediaItemId,
				CustomPropertyId = propId,
				Seq = 0,
				Value = "V1",
			});
			await db.SaveChangesAsync();
		}

		using var provider = new PropertyValueSuggestionProvider(dbFactory);
		(await provider.GetMediaItemPropertyValuesAsync("Description")).Values.ShouldBe(["D1"]);
		(await provider.GetCustomPropertyValuesAsync(propId)).Values.ShouldBe(["V1"]);

		await SeedAsync(dbFactory, [CreateMediaItem(Path.Combine("dir", "2.jpg"), "dir", "D2", "Canon", null, null)]);
		FileNotifications.DescriptionUpdated.OnNext(Unit.Default);
		(await provider.GetMediaItemPropertyValuesAsync("Description")).Values.ShouldContain("D2");

		await AddMediaItemAndCustomValueAsync(dbFactory, "3.jpg", "Sony", propId, "V2");
		FileNotifications.CustomPropertiesUpdated.OnNext(new Dictionary<long, CustomPropertyValueSet>());
		(await provider.GetCustomPropertyValuesAsync(propId)).Values.ShouldContain("V2");

		await SeedAsync(dbFactory, [CreateMediaItem(Path.Combine("dir", "4.jpg"), "dir", "D4", "Nikon", null, null)]);
		FileNotifications.FilesChanged.OnNext(Unit.Default);
		(await provider.GetMediaItemPropertyValuesAsync("CameraMake")).Values.ShouldContain("Nikon");
	}

	/// <summary>
	/// キャッシュ未作成時に呼び出し元スレッドを同期ブロックせずバックグラウンドで DB クエリを実行することを検証します。
	/// </summary>
	[Fact]
	public async Task GetMediaItemPropertyValuesAsync_DoesNotBlockCallerThreadSynchronouslyOnCacheMiss() {
		using var dbFactory = new SqliteTestDbFactory();
		await SeedAsync(dbFactory, [CreateMediaItem(Path.Combine("dir", "1.jpg"), "dir", string.Empty, "Canon", null, null)]);

		var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var blockingFactory = new BlockingDbContextFactory(dbFactory, entered, release);

		using var provider = CreateIsolatedProvider(blockingFactory);

		try {
			var loadTask = provider.GetMediaItemPropertyValuesAsync("CameraMake");
			await entered.Task.WaitAsync(TestTimeouts.Wait);
			loadTask.IsCompleted.ShouldBeFalse();

			release.TrySetResult();
			var result = await loadTask.WaitAsync(TestTimeouts.Wait);
			result.Values.ShouldBe(["Canon"]);
		} finally {
			release.TrySetResult();
		}
	}

	private static PropertyValueSuggestionProvider CreateIsolatedProvider(IDbContextFactory<MediaDeckDbContext> dbFactory) {
		return new PropertyValueSuggestionProvider(
			dbFactory,
			Observable.Empty<MediaItem>(),
			Observable.Empty<Unit>(),
			Observable.Empty<MediaItem>(),
			Observable.Empty<Unit>(),
			Observable.Empty<Unit>(),
			Observable.Empty<IReadOnlyDictionary<long, CustomPropertyValueSet>>());
	}

	private static async Task RebuildMediaItemsWithoutNoCaseAsync(SqliteTestDbFactory dbFactory) {
		await using var db = await dbFactory.CreateDbContextAsync();
		var connection = db.Database.GetDbConnection();
		await connection.OpenAsync();
		string? createSql;
		await using (var cmd = connection.CreateCommand()) {
			cmd.CommandText = """SELECT sql FROM sqlite_master WHERE type = 'table' AND name = 'MediaItems';""";
			createSql = (string?)await cmd.ExecuteScalarAsync();
		}
		createSql.ShouldNotBeNull();
		var binarySql = createSql
			.Replace("COLLATE \"NOCASE\"", string.Empty, StringComparison.OrdinalIgnoreCase)
			.Replace("COLLATE NOCASE", string.Empty, StringComparison.OrdinalIgnoreCase)
			.Replace("CREATE TABLE \"MediaItems\"", "CREATE TABLE \"MediaItems_binary\"", StringComparison.Ordinal);

		await db.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = OFF;");
		try {
			await db.Database.ExecuteSqlRawAsync(binarySql);
			await db.Database.ExecuteSqlRawAsync("""DROP TABLE "MediaItems";""");
			await db.Database.ExecuteSqlRawAsync("""ALTER TABLE "MediaItems_binary" RENAME TO "MediaItems";""");
		} finally {
			await db.Database.ExecuteSqlRawAsync("PRAGMA foreign_keys = ON;");
		}
	}

	private static async Task SeedAsync(SqliteTestDbFactory dbFactory, MediaItem[] items) {
		await using var db = await dbFactory.CreateDbContextAsync();
		db.MediaItems.AddRange(items);
		await db.SaveChangesAsync();
	}

	private static async Task AddMediaItemAndCustomValueAsync(
		SqliteTestDbFactory dbFactory,
		string fileName,
		string cameraMake,
		int customPropertyId,
		string customValue) {
		await using var db = await dbFactory.CreateDbContextAsync();
		var item = CreateMediaItem(Path.Combine("dir", fileName), "dir", string.Empty, cameraMake, null, null);
		db.MediaItems.Add(item);
		await db.SaveChangesAsync();
		db.MediaItemCustomProperties.Add(new MediaItemCustomProperty {
			MediaItemId = item.MediaItemId,
			CustomPropertyId = customPropertyId,
			Seq = 0,
			Value = customValue,
		});
		await db.SaveChangesAsync();
	}

	private static MediaItem CreateMediaItem(
		string filePath,
		string directoryPath,
		string description,
		string? cameraMake,
		string? cameraModel,
		string? lensModel) {
		return new MediaItem {
			FilePath = filePath,
			MediaType = MediaType.Image,
			DirectoryPath = directoryPath,
			Description = description,
			CameraMake = cameraMake,
			CameraModel = cameraModel,
			LensModel = lensModel,
			IsUnderFolderGroup = false,
		};
	}

	private sealed class BlockingDbContextFactory(
		IDbContextFactory<MediaDeckDbContext> inner,
		TaskCompletionSource entered,
		TaskCompletionSource release) : IDbContextFactory<MediaDeckDbContext> {
		public MediaDeckDbContext CreateDbContext() {
			return inner.CreateDbContext();
		}

		public Task<MediaDeckDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) {
			entered.TrySetResult();
			release.Task.Wait(cancellationToken);
			return inner.CreateDbContextAsync(cancellationToken);
		}
	}
}