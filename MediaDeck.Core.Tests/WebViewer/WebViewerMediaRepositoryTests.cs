using System.ComponentModel;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.WebViewer.Media;
using Microsoft.EntityFrameworkCore;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerMediaRepository"/> の単体テスト。
/// </summary>
public sealed class WebViewerMediaRepositoryTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly Mock<ISearchConditionSerializer> _serializer = new();
	private readonly WebViewerMediaRepository _sut;

	/// <summary>
	/// <see cref="WebViewerMediaRepositoryTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public WebViewerMediaRepositoryTests() {
		this._sut = new WebViewerMediaRepository(this._dbFactory, this._serializer.Object);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 登録日時の新しい順に返し、存在しないファイルとフォルダグループは含めないことを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_ReturnsNewestFirstAndSkipsMissingAndFolderGroups() {
		await this.AddAsync(
			CreateItem(1, "/photos/old.jpg", MediaType.Image, registered: new DateTime(2026, 1, 1)),
			CreateItem(2, "/photos/new.jpg", MediaType.Image, registered: new DateTime(2026, 3, 1)),
			CreateItem(3, "/photos/missing.jpg", MediaType.Image, registered: new DateTime(2026, 4, 1), exists: false),
			CreateItem(4, "/photos/group", MediaType.FolderGroup, registered: new DateTime(2026, 5, 1)),
			CreateItem(5, "/videos/clip.mp4", MediaType.Video, registered: new DateTime(2026, 2, 1)));

		var result = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 10, null), CancellationToken.None);

		result.TotalCount.ShouldBe(3);
		result.MaxMediaItemId.ShouldBe(5);
		result.Items.Select(x => x.Id).ShouldBe([2, 5, 1]);
	}

	/// <summary>
	/// 空白で区切ったキーワードはすべてを含むものに絞り込み、種別でも絞り込めることを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_FiltersByAllKeywordsAndMediaType() {
		await this.AddAsync(
			CreateItem(1, "/trip/beach sunset.jpg", MediaType.Image),
			CreateItem(2, "/trip/beach.mp4", MediaType.Video),
			CreateItem(3, "/home/sunset.jpg", MediaType.Image));

		var keyword = await this._sut.SearchAsync(new WebViewerSearchRequest("beach\u3000sunset", null, 0, 10, null), CancellationToken.None);
		keyword.Items.Select(x => x.Id).ShouldBe([1]);

		var type = await this._sut.SearchAsync(new WebViewerSearchRequest("beach", MediaType.Video, 0, 10, null), CancellationToken.None);
		type.Items.Select(x => x.Id).ShouldBe([2]);
	}

	/// <summary>
	/// 1 ページ目で返した ID の上限を次のページで指定すると、その間に登録されたファイルで並びがずれないことを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_WithMaxId_KeepsPagingStableWhenItemsAreAdded() {
		var time = new DateTime(2026, 1, 1);
		await this.AddAsync(
			CreateItem(1, "/a.jpg", MediaType.Image, registered: time),
			CreateItem(2, "/b.jpg", MediaType.Image, registered: time),
			CreateItem(3, "/c.jpg", MediaType.Image, registered: time));

		var first = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 2, null), CancellationToken.None);
		await this.AddAsync(CreateItem(4, "/d.jpg", MediaType.Image, registered: time.AddDays(1)));
		var second = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 2, 2, first.MaxMediaItemId), CancellationToken.None);

		first.Items.Select(x => x.Id).ShouldBe([3, 2]);
		second.Items.Select(x => x.Id).ShouldBe([1]);
		second.TotalCount.ShouldBe(3);
	}

	/// <summary>
	/// 評価の下限とフィルターの条件式の両方に一致するものに絞り込むことを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_FiltersByRateAndConditions() {
		MediaItem[] items = [CreateItem(1, "/a.jpg", MediaType.Image), CreateItem(2, "/b.jpg", MediaType.Image), CreateItem(3, "/c.mp4", MediaType.Video)];
		items[0].Rate = -1;
		items[1].Rate = 4;
		items[2].Rate = 5;
		await this.AddAsync(items);

		var rated = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 10, null) { MinRate = 4 }, CancellationToken.None);
		rated.Items.Select(x => x.Id).ShouldBe([2, 3], ignoreOrder: true);
		var filtered = await this._sut.SearchAsync(
			new WebViewerSearchRequest(null, null, 0, 10, null) { MinRate = 4, FilterConditions = [x => x.MediaType == MediaType.Video] },
			CancellationToken.None);
		filtered.Items.Select(x => x.Id).ShouldBe([3]);
	}

	/// <summary>
	/// アルバムで絞り込むとサブアルバムのファイルも含め、スマートアルバムは保存した検索条件で探すことを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_FiltersByAlbum() {
		await this.AddAsync(
			CreateItem(1, "/a.jpg", MediaType.Image),
			CreateItem(2, "/b.jpg", MediaType.Image),
			CreateItem(3, "/c.jpg", MediaType.Image));
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.Albums.AddRange(
				new Album { AlbumId = 1, Path = "trip/2026" },
				new Album { AlbumId = 2, Path = "tripod" },
				new Album { AlbumId = 3, Path = "best", SmartSearchConditionJson = "smart" });
			await db.SaveChangesAsync();
			await db.Database.ExecuteSqlRawAsync("""
				INSERT INTO "MediaItemAlbums" ("MediaItemId", "AlbumId", "AddedTime") VALUES (1, 1, '2026-01-01'), (2, 2, '2026-01-01');
				""");
		}
		this._serializer.Setup(x => x.Deserialize("smart")).Returns([new WordSearchCondition { Word = "c.jpg" }]);

		var album = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 10, null) { AlbumPath = "trip" }, CancellationToken.None);
		album.Items.Select(x => x.Id).ShouldBe([1]);
		var smart = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 10, null) { AlbumPath = "best" }, CancellationToken.None);
		smart.Items.Select(x => x.Id).ShouldBe([3]);
	}

	/// <summary>
	/// 詳しい情報に、評価がない場合は 0、タグは名前の順で返し、見つからない場合は <c>null</c> を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task FindInfoAsync_ReturnsDetails() {
		var item = CreateItem(1, Path.Combine(Path.GetTempPath(), "a.jpg"), MediaType.Image);
		item.Rate = -1;
		item.TakenTime = new DateTime(2026, 4, 3, 10, 22, 33);
		item.CameraMake = "SONY";
		item.CameraModel = "ILCE-7M4";
		item.LensModel = " ";
		await this.AddAsync(item);
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			await db.Database.ExecuteSqlRawAsync("""
				INSERT INTO "Tags" ("TagId", "TagName", "Detail") VALUES (1, 'travel', ''), (2, 'cat', '');
				INSERT INTO "MediaItemTags" ("MediaItemId", "TagId") VALUES (1, 1), (1, 2);
				""");
		}

		var info = await this._sut.FindInfoAsync(1, CancellationToken.None);

		info.ShouldNotBeNull();
		info.TakenTime.ShouldBe(new DateTime(2026, 4, 3, 10, 22, 33));
		info.Camera.ShouldBe("SONY ILCE-7M4");
		info.Lens.ShouldBeNull();
		info.Rate.ShouldBe(0);
		info.Tags.ShouldBe(["cat", "travel"]);
		(await this._sut.FindInfoAsync(2, CancellationToken.None)).ShouldBeNull();
	}

	/// <summary>
	/// カメラの表示名は、機種にメーカー名が含まれている場合に重ねて書かないことを検証します。
	/// </summary>
	/// <param name="make">メーカー</param>
	/// <param name="model">機種</param>
	/// <param name="expected">表示名</param>
	[Theory]
	[InlineData("Canon", "Canon EOS R6", "Canon EOS R6")]
	[InlineData("Apple", "iPhone 15", "Apple iPhone 15")]
	[InlineData("Apple", null, "Apple")]
	[InlineData(null, "X100V", "X100V")]
	[InlineData(null, " ", null)]
	public void CreateCameraName_AvoidsRepeatingMake(string? make, string? model, string? expected) {
		WebViewerMediaRepository.CreateCameraName(make, model).ShouldBe(expected);
	}

	/// <summary>
	/// 何も登録されていない場合は空の結果を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_EmptyLibrary_ReturnsEmpty() {
		var result = await this._sut.SearchAsync(new WebViewerSearchRequest("x", null, 0, 10, null), CancellationToken.None);

		result.TotalCount.ShouldBe(0);
		result.MaxMediaItemId.ShouldBeNull();
		result.Items.ShouldBeEmpty();
	}

	/// <summary>
	/// 取得件数は上限で切り詰め、負の読み飛ばし件数は 0 として扱うことを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_ClampsSkipAndTake() {
		await this.AddAsync(Enumerable.Range(1, WebViewerMediaRepository.MaxTake + 5)
			.Select(i => CreateItem(i, $"/f{i}.jpg", MediaType.Image))
			.ToArray());

		var result = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, -10, 10_000, null), CancellationToken.None);

		result.Items.Count.ShouldBe(WebViewerMediaRepository.MaxTake);
	}

	/// <summary>
	/// ID で取得でき、動画の長さとサムネイルの情報も読み込むことを検証します。
	/// </summary>
	[Fact]
	public async Task FindAsync_ReturnsRecordWithVideoDuration() {
		var video = CreateItem(7, "/videos/clip.mp4", MediaType.Video);
		video.VideoFile = new VideoFile { MediaItemId = 7, MediaItem = video, Duration = 12.5 };
		video.ThumbnailFileName = "ab/cdef.jpg";
		video.ThumbnailSize = 300;
		video.LargeThumbnailSize = 1920;
		await this.AddAsync(video);

		var record = await this._sut.FindAsync(7, CancellationToken.None);

		record.ShouldNotBeNull();
		record.FilePath.ShouldBe("/videos/clip.mp4");
		record.Duration.ShouldBe(12.5);
		record.ThumbnailFileName.ShouldBe("ab/cdef.jpg");
		record.LargeThumbnailSize.ShouldBe(1920);
		(await this._sut.FindAsync(999, CancellationToken.None)).ShouldBeNull();
	}

	/// <summary>
	/// キーワードは空白（全角を含む）で区切り、重複と長すぎる語を除くことを検証します。
	/// </summary>
	[Fact]
	public void CreateKeywordConditions_SplitsAndLimits() {
		WebViewerMediaRepository.CreateKeywordConditions(null).ShouldBeEmpty();
		WebViewerMediaRepository.CreateKeywordConditions("   ").ShouldBeEmpty();
		WebViewerMediaRepository.CreateKeywordConditions("a  b\u3000a").Length.ShouldBe(2);
		WebViewerMediaRepository.CreateKeywordConditions(new string('x', WebViewerMediaRepository.MaxKeywordLength + 1)).ShouldBeEmpty();
		WebViewerMediaRepository.CreateKeywordConditions(string.Join(' ', Enumerable.Range(0, 20))).Length.ShouldBe(WebViewerMediaRepository.MaxKeywordCount);
	}

	/// <summary>
	/// フォルダーで絞り込むとサブフォルダーのファイルも含め、名前が前方一致するだけの別のフォルダーは含めないことを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_FiltersByFolderIncludingSubfolders() {
		var root = Path.DirectorySeparatorChar.ToString();
		var photosDir = Path.Combine(root, "photos");
		var photos2026Dir = Path.Combine(photosDir, "2026");
		var photos2Dir = Path.Combine(root, "photos2");
		await this.AddAsync(
			CreateItem(1, Path.Combine(photosDir, "a.jpg"), MediaType.Image),
			CreateItem(2, Path.Combine(photos2026Dir, "b.jpg"), MediaType.Image),
			CreateItem(3, Path.Combine(photos2Dir, "c.jpg"), MediaType.Image));

		var result = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 10, null) { FolderPath = photosDir }, CancellationToken.None);

		result.Items.Select(x => x.Id).ShouldBe([2, 1]);
	}

	/// <summary>
	/// タグで絞り込むと、すべてのタグ（子孫タグを含む）が付いたものに絞り込むことを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_FiltersByAllTagsIncludingDescendants() {
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.Tags.AddRange(
				new Tag { TagId = 1, TagName = "animal", Detail = "" },
				new Tag { TagId = 2, TagName = "cat", Detail = "", ParentTagId = 1 },
				new Tag { TagId = 3, TagName = "outdoor", Detail = "" });
			await db.SaveChangesAsync();
		}
		var catOutdoor = CreateItem(1, "/a.jpg", MediaType.Image);
		catOutdoor.MediaItemTags = [new MediaItemTag { MediaItemId = 1, TagId = 2 }, new MediaItemTag { MediaItemId = 1, TagId = 3 }];
		var animal = CreateItem(2, "/b.jpg", MediaType.Image);
		animal.MediaItemTags = [new MediaItemTag { MediaItemId = 2, TagId = 1 }];
		var outdoor = CreateItem(3, "/c.jpg", MediaType.Image);
		outdoor.MediaItemTags = [new MediaItemTag { MediaItemId = 3, TagId = 3 }];
		await this.AddAsync(catOutdoor, animal, outdoor);

		var parent = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 10, null) { TagIds = [1] }, CancellationToken.None);
		parent.Items.Select(x => x.Id).ShouldBe([2, 1]);

		var both = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 10, null) { TagIds = [1, 3] }, CancellationToken.None);
		both.Items.Select(x => x.Id).ShouldBe([1]);
	}

	/// <summary>
	/// 指定したキーで並べ替え、同じ値どうしは ID で並べ、逆順にもできることを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_SortsByKeysWithStableTieBreakAndReverse() {
		var items = new[] { (1, 300L), (2, 100L), (3, 200L), (4, 100L) }
			.Select(x => {
				var item = CreateItem(x.Item1, $"/f{x.Item1}.jpg", MediaType.Image);
				item.FileSize = x.Item2;
				return item;
			})
			.ToArray();
		await this.AddAsync(items);
		IReadOnlyList<WebViewerSortKey> sort = [new(SortItemKey.FileSize, ListSortDirection.Ascending)];

		var ascending = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 10, null) { Sort = sort }, CancellationToken.None);
		ascending.Items.Select(x => x.Id).ShouldBe([2, 4, 3, 1]);

		var reversed = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 10, null) { Sort = sort, Reverse = true }, CancellationToken.None);
		reversed.Items.Select(x => x.Id).ShouldBe([1, 3, 4, 2]);

		// 既定の並び順を逆にすると、登録日時の古い順になる
		var defaultReversed = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 10, null) { Reverse = true }, CancellationToken.None);
		defaultReversed.Items.Select(x => x.Id).ShouldBe([1, 2, 3, 4]);
	}

	/// <summary>
	/// ランダムの並べ替えは、同じシード値であればページをまたいでも重複や抜けがないことを検証します。
	/// </summary>
	[Fact]
	public async Task SearchAsync_RandomSortIsStableAcrossPagesWithSameSeed() {
		await this.AddAsync(Enumerable.Range(1, 20).Select(i => CreateItem(i, $"/r{i}.jpg", MediaType.Image)).ToArray());
		IReadOnlyList<WebViewerSortKey> sort = [new(SortItemKey.Random, ListSortDirection.Ascending)];

		var first = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 0, 10, null) { Sort = sort, Seed = 42 }, CancellationToken.None);
		var second = await this._sut.SearchAsync(new WebViewerSearchRequest(null, null, 10, 10, first.MaxMediaItemId) { Sort = sort, Seed = 42 }, CancellationToken.None);

		first.Items.Concat(second.Items).Select(x => x.Id).Order().ShouldBe(Enumerable.Range(1, 20).Select(i => (long)i));
	}

	/// <summary>
	/// メディアアイテムを登録します。
	/// </summary>
	/// <param name="items">登録するメディアアイテム</param>
	/// <returns>処理を表すタスク</returns>
	private async Task AddAsync(params MediaItem[] items) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		db.MediaItems.AddRange(items);
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// テスト用のメディアアイテムを生成します。
	/// </summary>
	/// <param name="id">メディアアイテム ID</param>
	/// <param name="path">ファイルのパス</param>
	/// <param name="mediaType">メディアの種別</param>
	/// <param name="registered">登録日時。省略時は固定の日時</param>
	/// <param name="exists">ファイルが存在するかどうか</param>
	/// <returns>メディアアイテム</returns>
	internal static MediaItem CreateItem(long id, string path, MediaType mediaType, DateTime? registered = null, bool exists = true) {
		return new MediaItem {
			MediaItemId = id,
			FilePath = path,
			DirectoryPath = Path.GetDirectoryName(path) ?? Path.DirectorySeparatorChar.ToString(),
			MediaType = mediaType,
			Description = "",
			IsUnderFolderGroup = false,
			IsExists = exists,
			RegisteredTime = registered ?? new DateTime(2026, 1, 1),
			FileSize = 100,
		};
	}
}