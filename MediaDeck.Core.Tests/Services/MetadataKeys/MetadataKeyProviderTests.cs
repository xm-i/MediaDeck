using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.MetadataKeys;
using Microsoft.EntityFrameworkCore;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.MetadataKeys;

/// <summary>
/// <see cref="MetadataKeyProvider"/> の集計・除外・キャッシュ無効化のテストクラスです。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public class MetadataKeyProviderTests {
	/// <summary>
	/// キーが件数の降順（同数ならキー昇順）で返り、空白キーや <c>Unknown tag (0x...)</c> が除外されることを確認します。
	/// </summary>
	[Fact]
	public async Task GetKeysAsync_ReturnsCountsOrderedAndFiltersUnknownTags() {
		using var dbFactory = new SqliteTestDbFactory();
		await SeedAsync(dbFactory, [
			CreateMediaItem("1.jpg", [
				("Exif IFD0/Make", "Canon"),
				("Exif IFD0/Model", "EOS R5"),
				("Unknown tag (0x1234)", "123"),
				("   ", "blank"),
			]),
			CreateMediaItem("2.jpg", [
				("Exif IFD0/Make", "Canon"),
				("Exif SubIFD/ISO Speed Ratings", "400"),
			]),
			CreateMediaItem("3.jpg", null),
		]);

		using var provider = new MetadataKeyProvider(dbFactory);
		var keys = await provider.GetKeysAsync();

		keys.Select(x => (x.Key, x.Count)).ToArray().ShouldBe([
			("Exif IFD0/Make", 2L),
			("Exif IFD0/Model", 1L),
			("Exif SubIFD/ISO Speed Ratings", 1L),
		]);
	}

	/// <summary>
	/// 結果がキャッシュされ、<see cref="MetadataKeyProvider.Invalidate"/> または通知ストリームによって無効化されることを確認します。
	/// </summary>
	[Fact]
	public async Task GetKeysAsync_CachesUntilInvalidatedOrFileNotification() {
		using var dbFactory = new SqliteTestDbFactory();
		var initialItem = CreateMediaItem("1.jpg", [("Exif IFD0/Make", "Canon")]);
		await SeedAsync(dbFactory, [initialItem]);

		using var fileRegistered = new Subject<MediaItem>();
		using var filesChanged = new Subject<Unit>();
		using var provider = new MetadataKeyProvider(dbFactory, fileRegistered, filesChanged);
		var first = await provider.GetKeysAsync();
		first.Select(x => x.Key).ShouldBe(["Exif IFD0/Make"]);

		// DB に別キーを追加してもキャッシュ中は変わらない
		await SeedAsync(dbFactory, [CreateMediaItem("2.jpg", [("Exif IFD0/Software", "GIMP")])]);
		var cached = await provider.GetKeysAsync();
		cached.Select(x => x.Key).ShouldBe(["Exif IFD0/Make"]);

		// Invalidate 後は再取得される
		provider.Invalidate();
		var refreshed = await provider.GetKeysAsync();
		refreshed.Select(x => x.Key).ShouldBe(["Exif IFD0/Make", "Exif IFD0/Software"]);

		// FileRegistered 通知でもキャッシュが無効化される
		await SeedAsync(dbFactory, [CreateMediaItem("3.jpg", [("Exif SubIFD/F-Number", "2.8")])]);
		fileRegistered.OnNext(initialItem);
		var afterRegistered = await provider.GetKeysAsync();
		afterRegistered.Select(x => x.Key).ShouldBe(["Exif IFD0/Make", "Exif IFD0/Software", "Exif SubIFD/F-Number"]);

		// FilesChanged 通知でもキャッシュが無効化される
		await SeedAsync(dbFactory, [CreateMediaItem("4.jpg", [("Format", "mp4")])]);
		filesChanged.OnNext(Unit.Default);
		var afterChanged = await provider.GetKeysAsync();
		afterChanged.Select(x => x.Key).ShouldBe(["Exif IFD0/Make", "Exif IFD0/Software", "Exif SubIFD/F-Number", "Format"]);
	}

	/// <summary>
	/// 公開コンストラクタで生成した場合、グローバルな <see cref="FileNotifications"/> 通知でキャッシュが無効化されることを確認します。
	/// </summary>
	[Fact]
	public async Task PublicConstructor_InvalidatesOnGlobalFileNotifications() {
		using var dbFactory = new SqliteTestDbFactory();
		var initialItem = CreateMediaItem("1.jpg", [("Exif IFD0/Make", "Canon")]);
		await SeedAsync(dbFactory, [initialItem]);

		using var provider = new MetadataKeyProvider(dbFactory);
		(await provider.GetKeysAsync()).Select(x => x.Key).ShouldBe(["Exif IFD0/Make"]);

		await SeedAsync(dbFactory, [CreateMediaItem("2.jpg", [("Exif IFD0/Software", "GIMP")])]);
		FileNotifications.FileRegistered.OnNext(initialItem);
		(await provider.GetKeysAsync()).Select(x => x.Key).ShouldBe(["Exif IFD0/Make", "Exif IFD0/Software"]);

		await SeedAsync(dbFactory, [CreateMediaItem("3.jpg", [("Format", "mp4")])]);
		FileNotifications.FilesChanged.OnNext(Unit.Default);
		(await provider.GetKeysAsync()).Select(x => x.Key).ShouldBe(["Exif IFD0/Make", "Exif IFD0/Software", "Format"]);
	}

	/// <summary>
	/// キャッシュ未作成時に <see cref="MetadataKeyProvider.GetKeysAsync"/> が呼び出し元スレッドを同期ブロックせずバックグラウンドで実行することを確認します。
	/// </summary>
	[Fact]
	public async Task GetKeysAsync_DoesNotBlockCallerThreadSynchronouslyOnCacheMiss() {
		using var dbFactory = new SqliteTestDbFactory();
		await SeedAsync(dbFactory, [CreateMediaItem("1.jpg", [("Exif IFD0/Make", "Canon")])]);

		var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var blockingFactory = new BlockingDbContextFactory(dbFactory, entered, release);

		using var fileRegistered = new Subject<MediaItem>();
		using var filesChanged = new Subject<Unit>();
		using var provider = new MetadataKeyProvider(blockingFactory, fileRegistered, filesChanged);

		try {
			var loadTask = provider.GetKeysAsync();
			await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
			loadTask.IsCompleted.ShouldBeFalse();

			release.TrySetResult();
			var keys = await loadTask.WaitAsync(TimeSpan.FromSeconds(5));
			keys.Select(x => x.Key).ShouldBe(["Exif IFD0/Make"]);
		} finally {
			release.TrySetResult();
		}
	}

	/// <summary>
	/// <see cref="MetadataKeyProvider.GetValuesAsync"/> が指定キーの値を件数降順・大文字小文字無視で取得し、空白値を除外してキャッシュすることを確認します。
	/// </summary>
	[Fact]
	public async Task GetValuesAsync_ReturnsOrderedValuesAndCachesUntilInvalidated() {
		using var dbFactory = new SqliteTestDbFactory();
		await SeedAsync(dbFactory, [
			CreateMediaItem("1.jpg", [("Exif IFD0/Make", "Canon")]),
			CreateMediaItem("2.jpg", [("Exif IFD0/Make", "Canon")]),
			CreateMediaItem("3.jpg", [("Exif IFD0/Make", "Nikon"), ("Exif IFD0/Software", "GIMP")]),
			CreateMediaItem("4.jpg", [("Exif IFD0/Make", "   ")]),
		]);

		using var fileRegistered = new Subject<MediaItem>();
		using var filesChanged = new Subject<Unit>();
		using var provider = new MetadataKeyProvider(dbFactory, fileRegistered, filesChanged);

		var values = await provider.GetValuesAsync("  exif ifd0/make  ");
		values.Select(x => (x.Value, x.Count)).ToArray().ShouldBe([
			("Canon", 2L),
			("Nikon", 1L),
		]);

		// キャッシュ中は DB 追加しても変わらない
		await SeedAsync(dbFactory, [CreateMediaItem("5.jpg", [("Exif IFD0/Make", "Sony")])]);
		(await provider.GetValuesAsync("Exif IFD0/Make")).Select(x => x.Value).ShouldBe(["Canon", "Nikon"]);

		// Invalidate 後は再取得される
		provider.Invalidate();
		(await provider.GetValuesAsync("Exif IFD0/Make")).Select(x => x.Value).ShouldBe(["Canon", "Nikon", "Sony"]);

		// 空白キーは空を返す
		(await provider.GetValuesAsync("   ")).ShouldBeEmpty();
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

	private static async Task SeedAsync(SqliteTestDbFactory dbFactory, MediaItem[] items) {
		await using var db = await dbFactory.CreateDbContextAsync();
		db.MediaItems.AddRange(items);
		await db.SaveChangesAsync();
	}

	private static MediaItem CreateMediaItem(string filePath, (string Key, string Value)[]? entries) {
		return new MediaItem {
			FilePath = filePath,
			MediaType = MediaType.Image,
			DirectoryPath = "dir",
			Description = string.Empty,
			IsUnderFolderGroup = false,
			Metadata = entries is null
				? null
				: new MediaMetadata {
					Entries = entries.Select(x => new MediaMetadataEntry { Key = x.Key, Value = x.Value }).ToList(),
				},
		};
	}
}