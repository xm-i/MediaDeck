using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="SearchConditionManagerViewModel.IsFavoritesOnly"/> の結合テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class FavoritesOnlyTests {
	/// <summary>
	/// 切り替えると検索条件が付いて一覧がお気に入りだけになり、もう一度切り替えると、ほかの条件を残したまま元に戻ることを検証します。
	/// </summary>
	[Fact]
	public void IsFavoritesOnly_TogglesConditionAndResult() {
		using var env = new ViewerTestEnvironment(ViewerType.List);
		env.Seed((1, null), (2, null), (3, null));
		var manager = env.Calendar.SearchConditionManagerViewModel;
		var word = new WordSearchCondition { Word = "media" };
		env.UpdateConditions(x => x.Add(word));
		env.ReloadLibrary(3);
		var toggle = env.Calendar.MediaContentLibraryViewModel.FavoriteToggle;
		var second = env.Calendar.MediaContentLibraryViewModel.Files.Single(x => x.FileModel.Id == 2);
		toggle.Toggle([second.FileModel]);
		env.WaitUntil(() => second.IsFavorite.Value);

		manager.IsFavoritesOnly.Value = true;
		env.ReloadLibrary(1);

		env.Library.Files.Select(x => x.Id).ShouldBe([2]);
		manager.IsFavoritesOnly.Value.ShouldBeTrue();

		manager.IsFavoritesOnly.Value = false;
		env.ReloadLibrary(3);

		env.Library.SearchConditions.ShouldBe([word]);
		manager.IsFavoritesOnly.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 検索欄の側で条件を消したときや、すべての条件を消したときに、切り替えボタンも戻ることを検証します。
	/// </summary>
	[Fact]
	public void IsFavoritesOnly_FollowsConditions() {
		using var env = new ViewerTestEnvironment(ViewerType.List);
		var manager = env.Calendar.SearchConditionManagerViewModel;
		manager.IsFavoritesOnly.Value.ShouldBeFalse();

		env.UpdateConditions(FavoriteSearchCondition.Apply);
		env.WaitUntil(() => manager.IsFavoritesOnly.Value);

		env.UpdateConditions(x => x.Clear());
		env.WaitUntil(() => !manager.IsFavoritesOnly.Value);
		env.Library.SearchConditions.ShouldBeEmpty();
	}
}