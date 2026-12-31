using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="RecentSearchConditionHistory"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class RecentSearchConditionHistoryTests : IDisposable {
	private readonly ObservableList<ITagModel> _tags = [];
	private readonly Subject<TagMergedEvent> _tagMerged = new();
	private readonly ITagsManager _tagsManager;
	private readonly AppStateModel _appState = new(new DefaultTabStateModel(new SearchStateModel(), new ViewerStateModel()));
	private readonly RecentSearchConditionHistory _sut;

	/// <summary>
	/// <see cref="RecentSearchConditionHistoryTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public RecentSearchConditionHistoryTests() {
		var tagsManager = new Mock<ITagsManager>();
		tagsManager.Setup(x => x.Tags).Returns(this._tags);
		tagsManager.Setup(x => x.TagMerged).Returns(this._tagMerged);
		tagsManager.Setup(x => x.FindTagById(It.IsAny<int>())).Returns<int>(id => this._tags.FirstOrDefault(x => x.TagId == id));
		this._tagsManager = tagsManager.Object;
		this._sut = new RecentSearchConditionHistory(this._appState, this._tagsManager);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._sut.Dispose();
		this._tagMerged.Dispose();
	}

	/// <summary>
	/// 記録している条件の内容を、比較しやすい文字列の並びで取得します。
	/// </summary>
	/// <returns>各条件の表示テキスト</returns>
	private string[] EntryTexts() {
		return [.. this._appState.RecentSearchConditions.Select(x => x.DisplayText)];
	}

	/// <summary>
	/// 新しい順に記録し、同じ条件は先頭へ移し、除外の条件は別の条件として扱うことを確認します。
	/// </summary>
	[Fact]
	public void Add_MovesSameConditionToTop() {
		this._sut.Add(new WordSearchCondition { Word = "cat" });
		this._sut.Add(new WordSearchCondition { Word = "dog" });
		this._sut.Add(new WordSearchCondition { Word = "cat", IsExcluded = true });
		this._sut.Add(new WordSearchCondition { Word = "cat" });

		this.EntryTexts().ShouldBe(["Word=cat", "NOT Word=cat", "Word=dog"]);
	}

	/// <summary>
	/// 上限を超えた分は、古いものから捨てることを確認します。
	/// </summary>
	[Fact]
	public void Add_DropsOldestOverLimit() {
		for (var i = 0; i < RecentSearchConditionHistory.MaxEntries + 2; i++) {
			this._sut.Add(new WordSearchCondition { Word = $"word{i}" });
		}

		this._sut.Entries.Count.ShouldBe(RecentSearchConditionHistory.MaxEntries);
		this.EntryTexts()[^1].ShouldBe("Word=word2");
	}

	/// <summary>
	/// 比較条件を設定する前の条件は記録せず、設定したあとの条件は記録することを確認します。
	/// </summary>
	[Fact]
	public void Add_IgnoresUnconfiguredStubs() {
		this._sut.Add(new PropertySearchCondition { PropertyName = "Rate" });
		this._sut.Add(new MetadataSearchCondition());
		this._sut.Add(new PropertySearchCondition { PropertyName = "Rate", Operator = SearchTypeComparison.GreaterThanOrEqual, Value = "4", IsConfigured = true });

		this.EntryTexts().ShouldBe(["prop.Rate >= 4"]);
	}

	/// <summary>
	/// 適用中の条件とは別のインスタンスを記録し、一致した別名は残さないことを確認します。
	/// </summary>
	[Fact]
	public void Add_StoresCopyWithoutMatchedAlias() {
		this._tags.Add(Mock.Of<ITagModel>(x => x.TagId == 1 && x.TagName == "cat"));
		var condition = new TagSearchCondition(this._tagsManager) { TagId = 1, RepresentativeText = "neko" };

		this._sut.Add(condition);

		this._sut.Entries.ShouldHaveSingleItem().ShouldNotBeSameAs(condition);
		this.EntryTexts().ShouldBe(["TagName=cat"]);
		condition.RepresentativeText.ShouldBe("neko");
	}

	/// <summary>
	/// 統合されたタグの条件は統合先のタグの条件になり、同じ条件が重なるときは新しいほうだけを残すことを確認します。
	/// </summary>
	[Fact]
	public void Entries_FollowTagMerge() {
		var source = Mock.Of<ITagModel>(x => x.TagId == 1 && x.TagName == "neko");
		var target = Mock.Of<ITagModel>(x => x.TagId == 2 && x.TagName == "cat");
		this._tags.AddRange([source, target]);
		this._sut.Add(new TagSearchCondition(this._tagsManager) { TagId = 2 });
		this._sut.Add(new TagSearchCondition(this._tagsManager) { TagId = 1, IsExcluded = true });
		this._sut.Add(new TagSearchCondition(this._tagsManager) { TagId = 1 });
		this._sut.Add(new WordSearchCondition { Word = "sea" });

		this._tagMerged.OnNext(new TagMergedEvent(source, target));
		this._tags.Remove(source);

		this.EntryTexts().ShouldBe(["Word=sea", "TagName=cat", "NOT TagName=cat"]);
	}

	/// <summary>
	/// 削除されたタグとアルバムの条件は取り除き、名前を変えたアルバムの条件は新しい名前にすることを確認します。
	/// </summary>
	[Fact]
	public void Entries_FollowTagRemovalAndAlbumPathChange() {
		var tag = Mock.Of<ITagModel>(x => x.TagId == 1 && x.TagName == "cat");
		this._tags.Add(tag);
		this._sut.Add(new TagSearchCondition(this._tagsManager) { TagId = 1 });
		this._sut.Add(new AlbumSearchCondition { AlbumPath = "Old/2026" });
		this._sut.Add(new AlbumSearchCondition { AlbumPath = "Deleted" });

		this._tags.Remove(tag);
		AlbumNotifications.AlbumPathChanged.OnNext(new AlbumPathChange("Old", "New"));
		AlbumNotifications.AlbumPathChanged.OnNext(new AlbumPathChange("Deleted", null));

		this.EntryTexts().ShouldBe(["Album=New/2026"]);
	}
}