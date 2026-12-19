using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.WebViewer.Media;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerMediaRepository"/> の単体テスト。
/// </summary>
public sealed class WebViewerMediaRepositoryTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly WebViewerMediaRepository _sut;

	/// <summary>
	/// <see cref="WebViewerMediaRepositoryTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public WebViewerMediaRepositoryTests() {
		this._sut = new WebViewerMediaRepository(this._dbFactory);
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
			DirectoryPath = Path.GetDirectoryName(path) ?? "/",
			MediaType = mediaType,
			Description = "",
			IsUnderFolderGroup = false,
			IsExists = exists,
			RegisteredTime = registered ?? new DateTime(2026, 1, 1),
			FileSize = 100,
		};
	}
}