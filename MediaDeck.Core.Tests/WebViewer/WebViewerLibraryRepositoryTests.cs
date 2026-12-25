using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Tables;
using MediaDeck.WebViewer.Media;
using Microsoft.EntityFrameworkCore;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerLibraryRepository"/> の単体テスト。
/// </summary>
public sealed class WebViewerLibraryRepositoryTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly ObservableList<ITagModel> _tags = [];
	private readonly WebViewerLibraryRepository _sut;

	/// <summary>
	/// <see cref="WebViewerLibraryRepositoryTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public WebViewerLibraryRepositoryTests() {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.SetupGet(x => x.Tags).Returns(this._tags);
		this._sut = new WebViewerLibraryRepository(this._dbFactory, tagsManager.Object);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// タグを名前の順に、親タグの ID と使用数を付けて返すことを検証します。
	/// </summary>
	[Fact]
	public void GetTags_ReturnsTagsOrderedByName() {
		this._tags.AddRange([CreateTag(1, "travel", null, 5), CreateTag(2, "hokkaido", 1, 2)]);

		this._sut.GetTags().ShouldBe([new WebViewerTag(2, "hokkaido", 1, 2), new WebViewerTag(1, "travel", null, 5)]);
	}

	/// <summary>
	/// アルバムをパスの順に、存在するファイルの数とスマートアルバムかどうかを付けて返すことを検証します。
	/// </summary>
	[Fact]
	public async Task GetAlbumsAsync_ReturnsAlbumsWithExistingFileCounts() {
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.MediaItems.AddRange(
				WebViewerMediaRepositoryTests.CreateItem(1, "/a.jpg", MediaType.Image),
				WebViewerMediaRepositoryTests.CreateItem(2, "/missing.jpg", MediaType.Image, exists: false));
			db.Albums.AddRange(
				new Album { AlbumId = 1, Path = "trip/2026" },
				new Album { AlbumId = 2, Path = "best", SmartSearchConditionJson = "[]" });
			await db.SaveChangesAsync();
			await db.Database.ExecuteSqlRawAsync("""
				INSERT INTO "MediaItemAlbums" ("MediaItemId", "AlbumId", "AddedTime") VALUES (1, 1, '2026-01-01'), (2, 1, '2026-01-01');
				""");
		}

		(await this._sut.GetAlbumsAsync(CancellationToken.None)).ShouldBe([new WebViewerAlbum("best", 0, true), new WebViewerAlbum("trip/2026", 1, false)]);
	}

	/// <summary>
	/// タグを作成します。
	/// </summary>
	/// <param name="id">タグ ID</param>
	/// <param name="name">タグ名</param>
	/// <param name="parentId">親タグの ID</param>
	/// <param name="count">使用数</param>
	/// <returns>タグ</returns>
	private static ITagModel CreateTag(int id, string name, int? parentId, int count) {
		var tag = new Mock<ITagModel>();
		tag.SetupGet(x => x.TagId).Returns(id);
		tag.SetupGet(x => x.TagName).Returns(name);
		tag.SetupGet(x => x.ParentTagId).Returns(parentId);
		tag.SetupGet(x => x.UsageCount).Returns(new ReactiveProperty<int>(count));
		return tag.Object;
	}
}