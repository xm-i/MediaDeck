using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Tables;
using MediaDeck.WebViewer.Media;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerSuggestionRepository"/> の単体テスト。
/// </summary>
public sealed class WebViewerSuggestionRepositoryTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly ObservableList<ITagModel> _tags = [];
	private readonly ManualTimeProvider _timeProvider = new();
	private readonly WebViewerSuggestionRepository _sut;

	/// <summary>
	/// <see cref="WebViewerSuggestionRepositoryTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public WebViewerSuggestionRepositoryTests() {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.SetupGet(x => x.Tags).Returns(this._tags);
		this._sut = new WebViewerSuggestionRepository(this._dbFactory, tagsManager.Object, this._timeProvider);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// タグはタグ名・別名で探し、名前が前方一致するもの、使用数の多いものの順に返すことを検証します。
	/// </summary>
	[Fact]
	public async Task SuggestAsync_ReturnsMatchingTagsOrderedByPrefixAndUsage() {
		this._tags.AddRange([
			CreateTag(1, "black cat", 50),
			CreateTag(2, "cat", 3),
			CreateTag(3, "dog", 10, "catlike"),
			CreateTag(4, "bird", 100),
		]);

		var result = await this._sut.SuggestAsync("cat", CancellationToken.None);

		result.Select(x => x.Value).ShouldBe(["2", "1", "3"]);
		result.ShouldAllBe(x => x.Kind == WebViewerSuggestionKind.Tag);
		result[2].Detail.ShouldBe("catlike");
		result[1].Count.ShouldBe(50);
	}

	/// <summary>
	/// フォルダーはフォルダー名で探し、ファイルを直接含まない親フォルダーも、サブフォルダーを含めた件数で返すことを検証します。
	/// </summary>
	[Fact]
	public async Task SuggestAsync_ReturnsFoldersIncludingParents() {
		var root = Path.DirectorySeparatorChar.ToString();
		var photosDir = Path.Combine(root, "photos");
		var tripDir = Path.Combine(photosDir, "trip");
		var homeDir = Path.Combine(photosDir, "home");
		await this.AddAsync(
			WebViewerMediaRepositoryTests.CreateItem(1, Path.Combine(tripDir, "a.jpg"), MediaType.Image),
			WebViewerMediaRepositoryTests.CreateItem(2, Path.Combine(tripDir, "b.jpg"), MediaType.Image),
			WebViewerMediaRepositoryTests.CreateItem(3, Path.Combine(homeDir, "c.jpg"), MediaType.Image),
			WebViewerMediaRepositoryTests.CreateItem(4, Path.Combine(homeDir, "missing.jpg"), MediaType.Image, exists: false));

		var photos = await this._sut.SuggestAsync("photo", CancellationToken.None);
		var folder = photos.ShouldHaveSingleItem();
		folder.Kind.ShouldBe(WebViewerSuggestionKind.Folder);
		folder.Value.ShouldBe(photosDir);
		folder.Label.ShouldBe("photos");
		folder.Count.ShouldBe(3);

		var trip = await this._sut.SuggestAsync("TRIP", CancellationToken.None);
		trip.ShouldHaveSingleItem().Count.ShouldBe(2);
	}

	/// <summary>
	/// フォルダーの一覧はしばらく使い回し、時間が経つと読み込み直すことを検証します。
	/// </summary>
	[Fact]
	public async Task SuggestAsync_CachesFoldersForAWhile() {
		var photosDir = Path.Combine(Path.DirectorySeparatorChar.ToString(), "photos");
		await this.AddAsync(WebViewerMediaRepositoryTests.CreateItem(1, Path.Combine(photosDir, "a.jpg"), MediaType.Image));
		(await this._sut.SuggestAsync("photos", CancellationToken.None)).Single().Count.ShouldBe(1);

		await this.AddAsync(WebViewerMediaRepositoryTests.CreateItem(2, Path.Combine(photosDir, "b.jpg"), MediaType.Image));
		(await this._sut.SuggestAsync("photos", CancellationToken.None)).Single().Count.ShouldBe(1);

		this._timeProvider.Now += TimeSpan.FromMinutes(1);
		(await this._sut.SuggestAsync("photos", CancellationToken.None)).Single().Count.ShouldBe(2);
	}

	/// <summary>
	/// 空や長すぎる文字列では候補を返さないことを検証します。
	/// </summary>
	[Fact]
	public async Task SuggestAsync_EmptyOrTooLongQuery_ReturnsEmpty() {
		this._tags.Add(CreateTag(1, "cat", 1));

		(await this._sut.SuggestAsync(null, CancellationToken.None)).ShouldBeEmpty();
		(await this._sut.SuggestAsync("  ", CancellationToken.None)).ShouldBeEmpty();
		(await this._sut.SuggestAsync(new string('c', WebViewerSuggestionRepository.MaxQueryLength + 1), CancellationToken.None)).ShouldBeEmpty();
	}

	/// <summary>
	/// 種別ごとの候補の数を上限で切り詰め、フォルダーは名前が前方一致するもの、件数の多いものの順に並べることを検証します。
	/// </summary>
	[Fact]
	public void SuggestFolders_LimitsAndOrders() {
		var rootDir = Path.Combine(Path.DirectorySeparatorChar.ToString(), "root");
		var folders = WebViewerSuggestionRepository.AggregateFolders(
			Enumerable.Range(1, 20).Select(i => (Path.Combine(rootDir, $"my{i:D2}"), i)).Append((Path.Combine(rootDir, "m"), 1)));

		var result = WebViewerSuggestionRepository.SuggestFolders(folders, "m").ToList();

		result.Count.ShouldBe(WebViewerSuggestionRepository.MaxSuggestionsPerKind);
		result[0].Value.ShouldBe(Path.Combine(rootDir, "my20"));
		result[1].Value.ShouldBe(Path.Combine(rootDir, "my19"));
	}

	/// <summary>
	/// 親フォルダーへファイル数を足し上げることを検証します。
	/// </summary>
	[Fact]
	public void AggregateFolders_AddsCountsToParents() {
		var root = Path.DirectorySeparatorChar.ToString();
		var dirA = Path.Combine(root, "a");
		var dirAB = Path.Combine(dirA, "b");
		var dirAC = Path.Combine(dirA, "c");
		var folders = WebViewerSuggestionRepository.AggregateFolders([(dirAB, 2), (dirAC, 3), (dirA, 1)])
			.ToDictionary(x => x.Path, x => x.Count);

		folders[dirAB].ShouldBe(2);
		folders[dirAC].ShouldBe(3);
		folders[dirA].ShouldBe(6);
		folders[root].ShouldBe(6);
	}

	/// <summary>
	/// すぐ下のフォルダーを名前の順に返し、サブフォルダーが 1 つしかないフォルダーはまとめて 1 つにすることを検証します。
	/// </summary>
	[Fact]
	public void SelectChildFolders_ReturnsChildrenAndCompressesSingleChains() {
		var root = Path.Combine(Path.DirectorySeparatorChar.ToString(), "root", "photos");
		var folders = WebViewerSuggestionRepository.AggregateFolders([
			(Path.Combine(root, "b"), 2),
			(Path.Combine(root, "a", "x", "y"), 3),
			(Path.Combine(root, "b", "z"), 4)]);

		WebViewerSuggestionRepository.SelectChildFolders(folders, null).ShouldBe([new WebViewerFolder(root, root, 9, true)]);
		WebViewerSuggestionRepository.SelectChildFolders(folders, root).ShouldBe([
			new WebViewerFolder(Path.Combine(root, "a", "x", "y"), Path.Combine("a", "x", "y"), 3, false),
			new WebViewerFolder(Path.Combine(root, "b"), "b", 6, true)]);
		WebViewerSuggestionRepository.SelectChildFolders(folders, "unknown").ShouldBeEmpty();
	}

	/// <summary>
	/// テスト用のタグを生成します。
	/// </summary>
	/// <param name="id">タグ ID</param>
	/// <param name="name">タグ名</param>
	/// <param name="usageCount">使用数</param>
	/// <param name="alias">別名。ない場合は <c>null</c></param>
	/// <returns>タグ</returns>
	private static ITagModel CreateTag(int id, string name, int usageCount, string? alias = null) {
		var tag = new Mock<ITagModel>();
		tag.SetupGet(x => x.TagId).Returns(id);
		tag.SetupGet(x => x.TagName).Returns(name);
		tag.SetupGet(x => x.Romaji).Returns(string.Empty);
		tag.SetupGet(x => x.UsageCount).Returns(new ReactiveProperty<int>(usageCount));
		var aliases = new List<ITagAliasModel>();
		if (alias != null) {
			var aliasModel = new Mock<ITagAliasModel>();
			aliasModel.SetupGet(x => x.Alias).Returns(alias);
			aliases.Add(aliasModel.Object);
		}
		tag.SetupGet(x => x.TagAliases).Returns(aliases);
		return tag.Object;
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
}