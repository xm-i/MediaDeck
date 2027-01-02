using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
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
	private readonly SearchDefinitionsConfigModel _searchDefinitions = TestConfigModelFactory.Create().SearchDefinitions;
	private readonly CustomPropertiesManager _customProperties;
	private readonly WebViewerLibraryRepository _sut;

	/// <summary>
	/// <see cref="WebViewerLibraryRepositoryTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public WebViewerLibraryRepositoryTests() {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.SetupGet(x => x.Tags).Returns(this._tags);
		this._customProperties = TestCustomProperties.CreateManager(this._dbFactory);
		this._sut = new WebViewerLibraryRepository(this._dbFactory, tagsManager.Object, this._searchDefinitions, this._customProperties);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._customProperties.Dispose();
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
	/// 名前と条件のあるフィルターだけを返し、指定したフィルターの条件式だけを作ることを検証します。
	/// </summary>
	[Fact]
	public void Filters_AreListedAndConverted() {
		var filter = new FilterObject();
		filter.DisplayName.Value = "good";
		filter.FilterItemObjects.AddRange([
			new RateFilterItemObject { Rate = 4, SearchType = SearchTypeComparison.GreaterThanOrEqual },
			new MediaTypeFilterItemObject { MediaType = MediaType.Image }]);
		var empty = new FilterObject();
		empty.DisplayName.Value = "empty";
		this._searchDefinitions.FilteringConditions.Clear();
		this._searchDefinitions.FilteringConditions.AddRange([filter, empty]);

		this._sut.GetFilters().ShouldBe([new WebViewerFilter(filter.Id, "good")]);
		this._sut.CreateFilterConditions([Guid.NewGuid()]).ShouldBeEmpty();
		var item = WebViewerMediaRepositoryTests.CreateItem(1, "/a.jpg", MediaType.Image);
		item.Rate = 4;
		var conditions = this._sut.CreateFilterConditions([filter.Id]).Select(x => x.Compile()).ToList();
		conditions.Count.ShouldBe(2);
		conditions.ShouldAllBe(x => x(item));
		item.Rate = 3;
		conditions.Count(x => x(item)).ShouldBe(1);
	}

	/// <summary>
	/// カスタムプロパティのフィルターが、アプリ本体と同じファイルに一致することを検証します。
	/// </summary>
	[Fact]
	public async Task CreateFilterConditions_AppliesCustomPropertyFilters() {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		db.MediaItems.AddRange(
			WebViewerMediaRepositoryTests.CreateItem(1, "/a.jpg", MediaType.Image),
			WebViewerMediaRepositoryTests.CreateItem(2, "/b.jpg", MediaType.Image));
		await db.SaveChangesAsync();
		var author = await TestCustomProperties.AddPropertyAsync(this._customProperties, "作者", CustomPropertyValueType.Text);
		await TestCustomProperties.CreateEditor(this._dbFactory).SetAsync([2], author.Id, CustomPropertyValue.FromText("mika"));
		var filter = new FilterObject();
		filter.FilterItemObjects.Add(new CustomPropertyFilterItemObject { CustomPropertyId = author.Id, Operator = CustomPropertySearchOperator.Contains, Value = "MIK" });
		this._searchDefinitions.FilteringConditions.Add(filter);

		var condition = this._sut.CreateFilterConditions([filter.Id]).ShouldHaveSingleItem();

		(await db.MediaItems.Where(condition).Select(x => x.MediaItemId).ToListAsync()).ShouldBe([2]);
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