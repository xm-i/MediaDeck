using System.ComponentModel;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Group;
using MediaDeck.Core.Models.Files.Sort;
using Microsoft.EntityFrameworkCore;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Sort;

/// <summary>
/// 並び替えとグループ順を実際の SQLite に対して実行し、並び順を検証するテスト。
/// </summary>
public sealed class SortQueryTests : IDisposable {
	private static readonly DateTime ReferenceDate = new(2026, 12, 16);

	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <inheritdoc />
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 値の大小で並ぶすべてのキー
	/// </summary>
	public static TheoryData<SortItemKey> SortKeys {
		get {
			// カスタムプロパティは、どのプロパティで並べるかも指定するため、CustomPropertySortTests で確かめる。
			// お気に入りは値が 2 つしかないため、Favorite_Descending_PutsFavoritesFirst で確かめる
			return [.. Enum.GetValues<SortItemKey>().Where(x => x is not (SortItemKey.Random or SortItemKey.CustomProperty or SortItemKey.Favorite))];
		}
	}

	/// <summary>
	/// グループ分けに使えるすべてのキー
	/// </summary>
	public static TheoryData<GroupKey> GroupKeys {
		get {
			return [.. Enum.GetValues<GroupKey>().Where(x => x != GroupKey.None)];
		}
	}

	/// <summary>
	/// すべての並び替えキーが対応する項目の値で並べ、全体の逆順の指定でちょうど逆になることを検証します。
	/// </summary>
	[Theory]
	[MemberData(nameof(SortKeys))]
	public async Task EachKey_OrdersByItsOwnColumn(SortItemKey key) {
		// 対象の項目だけが 2 → 3 → 1 の順に大きくなり、他の項目はすべて同じ値になるデータを使う
		await TestMediaItems.SeedAsync(this._dbFactory, CreateFor(key, 1, 3), CreateFor(key, 2, 1), CreateFor(key, 3, 2));

		(await this.SortAsync(false, Sort(key))).ShouldBe([2, 3, 1]);
		(await this.SortAsync(true, Sort(key))).ShouldBe([1, 3, 2]);
		(await this.SortAsync(false, Sort(key, ListSortDirection.Descending))).ShouldBe([1, 3, 2]);
	}

	/// <summary>
	/// 第 1 キーが同じ値のときに第 2 キーで並び、全体の逆順では各キーの向きがそれぞれ反転することを検証します。
	/// </summary>
	[Fact]
	public async Task MultipleKeys_ApplySecondaryKeyWithIndividualDirection() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			Create(1, rate: 3, size: 100),
			Create(2, rate: 5, size: 100),
			Create(3, rate: 5, size: 200),
			Create(4, rate: 3, size: 200));
		SortItemObject[] sorts = [Sort(SortItemKey.Rate, ListSortDirection.Descending), Sort(SortItemKey.FileSize)];

		(await this.SortAsync(false, sorts)).ShouldBe([2, 3, 1, 4]);
		(await this.SortAsync(true, sorts)).ShouldBe([4, 1, 3, 2]);

		static MediaItem Create(long id, int rate, long size) {
			return TestMediaItems.Create(id, configure: x => (x.Rate, x.FileSize) = (rate, size));
		}
	}

	/// <summary>
	/// 値がないことのあるキーで、値のないファイルが昇順でも降順でも、全体を逆順にしても最後になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(SortItemKey.TakenTime)]
	[InlineData(SortItemKey.LastViewedTime)]
	[InlineData(SortItemKey.Duration)]
	[InlineData(SortItemKey.Location)]
	[InlineData(SortItemKey.Extension)]
	public async Task NullableKey_PutsMissingValuesLast(SortItemKey key) {
		await TestMediaItems.SeedAsync(this._dbFactory, CreateFor(key, 1, 2), TestMediaItems.Create(2, "/media.dir/none"), CreateFor(key, 3, 1));

		(await this.SortAsync(false, Sort(key))).ShouldBe([3, 1, 2]);
		(await this.SortAsync(true, Sort(key))).ShouldBe([1, 3, 2]);
		(await this.SortAsync(false, Sort(key, ListSortDirection.Descending))).ShouldBe([1, 3, 2]);
		// 2 番目以降のキーにしても変わらない
		(await this.SortAsync(false, Sort(SortItemKey.Rate), Sort(key))).ShouldBe([3, 1, 2]);
		(await this.SortAsync(true, Sort(SortItemKey.Rate), Sort(key))).ShouldBe([1, 3, 2]);
	}

	/// <summary>
	/// 長さを読み取れなかった動画も、動画でないファイルと同じく最後に並ぶことを検証します。
	/// </summary>
	[Fact]
	public async Task Duration_PutsVideoWithoutDurationLast() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, mediaType: MediaType.Video, configure: x => x.VideoFile = new VideoFile { Duration = null }),
			TestMediaItems.Create(2, mediaType: MediaType.Video, configure: x => x.VideoFile = new VideoFile { Duration = 10 }));

		(await this.SortAsync(false, Sort(SortItemKey.Duration))).ShouldBe([2, 1]);
		(await this.SortAsync(true, Sort(SortItemKey.Duration))).ShouldBe([2, 1]);
	}

	/// <summary>
	/// 降順にするとお気に入りが先にまとまり、その中を次のキーで並べられることを検証します。
	/// </summary>
	[Fact]
	public async Task Favorite_Descending_PutsFavoritesFirst() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			Create(1, false, 5),
			Create(2, true, 3),
			Create(3, true, 4));

		(await this.SortAsync(false, Sort(SortItemKey.Favorite, ListSortDirection.Descending), Sort(SortItemKey.Rate, ListSortDirection.Descending))).ShouldBe([3, 2, 1]);
		(await this.SortAsync(false, Sort(SortItemKey.Favorite), Sort(SortItemKey.Rate))).ShouldBe([1, 2, 3]);

		static MediaItem Create(long id, bool isFavorite, int rate) {
			return TestMediaItems.Create(id, configure: x => (x.IsFavorite, x.Rate) = (isFavorite, rate));
		}
	}

	/// <summary>
	/// ファイル名では、ドライブの直下も含めてフォルダを無視し、英字の大文字と小文字を区別せずに並べることを検証します。
	/// </summary>
	[Fact]
	public async Task FileName_IgnoresFolderAndCase() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			Create(1, @"C:\a", @"C:\a\delta.jpg"),
			Create(2, @"C:\", @"C:\Charlie.jpg"),
			Create(3, @"C:\z\sub", @"C:\z\sub\Alpha.jpg"),
			Create(4, @"\\server\share", @"\\server\share\bravo.jpg"));

		(await this.SortAsync(false, Sort(SortItemKey.FileName))).ShouldBe([3, 4, 2, 1]);
		(await this.SortAsync(true, Sort(SortItemKey.FileName))).ShouldBe([1, 2, 4, 3]);

		// テストを動かす OS によらず、Windows のパスで確かめる
		static MediaItem Create(long id, string directoryPath, string filePath) {
			return TestMediaItems.Create(id, filePath, configure: x => x.DirectoryPath = directoryPath);
		}
	}

	/// <summary>
	/// 拡張子では、英字の大文字と小文字を区別せず、名前にドットのあるフォルダグループも拡張子なしとして最後に並べることを検証します。
	/// </summary>
	[Fact]
	public async Task Extension_IgnoresCaseAndPutsFolderGroupLast() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, "/media/a.PNG"),
			TestMediaItems.Create(2, "/media/album.avi", MediaType.FolderGroup),
			TestMediaItems.Create(3, "/media/b.jpg"),
			TestMediaItems.Create(4, "/media/c.png"));

		(await this.SortAsync(false, Sort(SortItemKey.Extension), Sort(SortItemKey.FileName))).ShouldBe([3, 1, 4, 2]);
		(await this.SortAsync(true, Sort(SortItemKey.Extension), Sort(SortItemKey.FileName))).ShouldBe([4, 1, 3, 2]);
	}

	/// <summary>
	/// 解像度の並び替えが、面積が int の範囲を超えるファイルでも正しく並ぶことを検証します。
	/// </summary>
	[Fact]
	public async Task Resolution_DoesNotOverflow() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => (x.Width, x.Height) = (60000, 60000)),
			TestMediaItems.Create(2, configure: x => (x.Width, x.Height) = (4000, 3000)));

		(await this.SortAsync(false, Sort(SortItemKey.Resolution))).ShouldBe([2, 1]);
	}

	/// <summary>
	/// データベースでのグループの並び順が、画面側で使うグループの並び順のキーの順序と一致することを検証します。
	/// 食い違うと、同じグループの見出しが何度も現れたり、読み込みの途中で順序が入れ替わったりする。
	/// </summary>
	[Theory]
	[MemberData(nameof(GroupKeys))]
	public async Task GroupOrder_MatchesInMemorySortKey(GroupKey groupKey) {
		using var _ = new TestCultureScope("en-US");
		var items = CreateGroupBoundaryItems();
		await TestMediaItems.SeedAsync(this._dbFactory, items);
		var sortKeys = items.ToDictionary(x => x.MediaItemId, x => GroupKeyHelper.GetGroupSortKey(CreateModel(x), groupKey, ReferenceDate));

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var ascending = await GroupKeyHelper.ApplyGroupOrder(db.MediaItems, groupKey, ListSortDirection.Ascending, ReferenceDate)!
			.ThenBy(x => x.MediaItemId).Select(x => x.MediaItemId).ToArrayAsync();
		var descending = await GroupKeyHelper.ApplyGroupOrder(db.MediaItems, groupKey, ListSortDirection.Descending, ReferenceDate)!
			.ThenBy(x => x.MediaItemId).Select(x => x.MediaItemId).ToArrayAsync();

		ascending.ShouldBe(items.Select(x => x.MediaItemId).OrderBy(x => sortKeys[x]).ThenBy(x => x));
		descending.ShouldBe(items.Select(x => x.MediaItemId).OrderByDescending(x => sortKeys[x]).ThenBy(x => x));
		// 全部が同じグループになるデータでは並び順を検証できないため、データ側の前提も確かめる
		sortKeys.Values.Distinct().Count().ShouldBeGreaterThan(1);
	}

	/// <summary>
	/// 大文字と小文字が混ざったフォルダ名でも、データベースと画面側のグループの並び順が一致することを検証します。
	/// </summary>
	[Fact]
	public async Task GroupOrder_Folder_MixedCase_MatchesInMemorySortKey() {
		MediaItem[] items = [TestMediaItems.Create(1, "/apple/1.jpg"), TestMediaItems.Create(2, "/Zoo/2.jpg")];
		await TestMediaItems.SeedAsync(this._dbFactory, items);

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var actual = await GroupKeyHelper.ApplyGroupOrder(db.MediaItems, GroupKey.Folder, ListSortDirection.Ascending, ReferenceDate)!
			.Select(x => x.MediaItemId).ToArrayAsync();

		actual.ShouldBe(items.OrderBy(x => GroupKeyHelper.GetGroupSortKey(CreateModel(x), GroupKey.Folder, ReferenceDate)).Select(x => x.MediaItemId));
	}

	private async Task<long[]> SortAsync(bool reverse, params SortItemObject[] sorts) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		var query = SortItemFactory.Create(sorts[0]).ApplySort(db.MediaItems, reverse);
		foreach (var sort in sorts.Skip(1)) {
			query = SortItemFactory.Create(sort).ApplyThenBySort(query, reverse);
		}
		return await query.Select(x => x.MediaItemId).ToArrayAsync();
	}

	private static SortItemObject Sort(SortItemKey key, ListSortDirection direction = ListSortDirection.Ascending) {
		return new SortItemObject { SortItemKey = key, Direction = direction };
	}

	/// <summary>
	/// 指定したキーに対応する項目だけに値を入れたメディアを作ります。
	/// </summary>
	/// <param name="key">並び替えキー</param>
	/// <param name="id">メディアの ID</param>
	/// <param name="value">項目の大小を表す値</param>
	/// <returns>メディアのレコード</returns>
	private static MediaItem CreateFor(SortItemKey key, long id, int value) {
		var time = new DateTime(2026, 1, value);
		// パスから決まる項目では、ほかの部分が ID の順になるようにして、対象の部分だけで並ぶことを確かめる
		var idName = (char)('a' + id);
		var path = key switch {
			SortItemKey.FilePath => $"/media/{value}.jpg",
			SortItemKey.FileName => $"/media/{idName}/{value}.jpg",
			SortItemKey.Folder => $"/media/{value}/{idName}.jpg",
			SortItemKey.Extension => $"/media/{idName}.{value}",
			_ => $"/media/{idName}.jpg",
		};
		return TestMediaItems.Create(id, path, MediaType.Video, x => {
			switch (key) {
				case SortItemKey.FilePath:
				case SortItemKey.FileName:
				case SortItemKey.Folder:
				case SortItemKey.Extension:
					break;
				case SortItemKey.MediaType:
					x.MediaType = (MediaType)value;
					break;
				case SortItemKey.CreationTime:
					x.CreationTime = time;
					break;
				case SortItemKey.ModifiedTime:
					x.ModifiedTime = time;
					break;
				case SortItemKey.LastAccessTime:
					x.LastAccessTime = time;
					break;
				case SortItemKey.RegisteredTime:
					x.RegisteredTime = time;
					break;
				case SortItemKey.LastViewedTime:
					x.LastViewedTime = time;
					break;
				case SortItemKey.TakenTime:
					x.TakenTime = time;
					break;
				case SortItemKey.FileSize:
					x.FileSize = value;
					break;
				case SortItemKey.Rate:
					x.Rate = value;
					break;
				case SortItemKey.UsageCount:
					x.UsageCount = value;
					break;
				case SortItemKey.Location:
					x.Position = new Position { Latitude = value, Longitude = 0, Addresses = [], MediaItems = [] };
					break;
				case SortItemKey.Resolution:
					(x.Width, x.Height) = (10, value);
					break;
				case SortItemKey.Duration:
					x.VideoFile = new VideoFile { Duration = value };
					break;
				default:
					throw new ArgumentOutOfRangeException(nameof(key), key, "並び替えキーを追加したときは、ここにデータの作り方を追加してください。");
			}
		});
	}

	/// <summary>
	/// 各グループの境界の値を持つメディアを作ります。
	/// </summary>
	/// <returns>メディアのレコード</returns>
	private static MediaItem[] CreateGroupBoundaryItems() {
		DateTime[] times = [
			new(2026, 12, 17),
			new(2026, 12, 16, 23, 59, 59),
			new(2026, 12, 15),
			new(2026, 12, 14, 23, 59, 59),
			new(2026, 12, 12, 23, 59, 59),
			new(2026, 12, 5, 23, 59, 59),
			new(2026, 11, 1),
			new(2026, 10, 31, 23, 59, 59),
			new(2025, 12, 31),
		];
		long[] sizes = [0, 1, (1L << 20) - 1, 1L << 20, 10L << 20, 100L << 20, 1L << 30, 5L << 30, 100L << 30];
		(int Width, int Height)[] resolutions = [(0, 100), (640, 479), (640, 480), (1280, 720), (1920, 1080), (2560, 1440), (3840, 2160), (7680, 4320), (60000, 60000)];
		double?[] durations = [null, 0, 0.5, 59.9, 60, 300, 600, 1800, 36000];
		string[] paths = ["/b/1.JPG", "/a/2.jpg", "/a/sub/3.png", "/c/4.tar.gz", "/z/5", "/é/6.mp4", "/あ/7.pdf", "/a b/8.zip", "/a-b/9.Jpg"];
		var types = Enum.GetValues<MediaType>();
		return [.. Enumerable.Range(0, times.Length).Select(i => TestMediaItems.Create(i + 1, paths[i], types[i % types.Length], x => {
			x.CreationTime = times[i];
			x.ModifiedTime = times[^(i + 1)];
			x.RegisteredTime = times[i];
			x.TakenTime = i == 4 ? null : times[i];
			x.FileSize = sizes[^(i + 1)];
			(x.Width, x.Height) = resolutions[i];
			x.Rate = i % 6;
			x.VideoFile = new VideoFile { Duration = durations[^(i + 1)] };
		}))];
	}

	private static IMediaItemModel CreateModel(MediaItem item) {
		var model = new Mock<IMediaItemModel>();
		model.Setup(x => x.FilePath).Returns(item.FilePath);
		model.Setup(x => x.DirectoryPath).Returns(item.DirectoryPath);
		model.Setup(x => x.MediaType).Returns(item.MediaType);
		model.Setup(x => x.CreationTime).Returns(item.CreationTime);
		model.Setup(x => x.ModifiedTime).Returns(item.ModifiedTime);
		model.Setup(x => x.RegisteredTime).Returns(item.RegisteredTime);
		model.Setup(x => x.TakenTime).Returns(item.TakenTime);
		model.Setup(x => x.FileSize).Returns(item.FileSize);
		model.Setup(x => x.Rate).Returns(item.Rate);
		model.Setup(x => x.Duration).Returns(item.VideoFile?.Duration);
		model.Setup(x => x.Resolution).Returns(new ComparableSize(item.Width, item.Height));
		return model.Object;
	}
}