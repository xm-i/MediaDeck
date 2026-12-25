using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.WebViewer.Media;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerLibraryRepository"/> の単体テスト。
/// </summary>
public sealed class WebViewerLibraryRepositoryTests {
	private readonly ObservableList<ITagModel> _tags = [];
	private readonly WebViewerLibraryRepository _sut;

	/// <summary>
	/// <see cref="WebViewerLibraryRepositoryTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public WebViewerLibraryRepositoryTests() {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.SetupGet(x => x.Tags).Returns(this._tags);
		this._sut = new WebViewerLibraryRepository(tagsManager.Object);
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