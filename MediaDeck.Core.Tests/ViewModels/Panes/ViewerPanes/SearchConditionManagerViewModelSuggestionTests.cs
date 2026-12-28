using System.Collections.Specialized;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="SearchConditionManagerViewModel"/> の検索欄の候補の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public class SearchConditionManagerViewModelSuggestionTests {
	/// <summary>
	/// 候補に出ている条件の内容を、比較しやすい文字列の並びで取得します。
	/// </summary>
	private static string[] GetSuggestionTexts(SearchConditionManagerViewModel manager) {
		return [.. manager.FilteredSearchConditionCandidates.Select(x => x.SearchCondition.DisplayText)];
	}

	/// <summary>
	/// 検索欄が、候補から選んだ条件を行に追加したときと同じ操作をします。
	/// </summary>
	private static void Choose(ViewerTestEnvironment env, SearchConditionRowViewModel row, SearchConditionViewModel suggestion) {
		row.Items.Add(suggestion);
		env.WaitUntil(() => row.Items.All(x => !ReferenceEquals(x, suggestion)));
	}

	/// <summary>
	/// 入力を変えたとき、続けて出す候補は作り直さず、途中で一覧を空にしないことを検証します。
	/// </summary>
	[Fact]
	public void Refresh_KeepsRemainingSuggestionsWithoutClearing() {
		using var env = new ViewerTestEnvironment();
		var manager = env.Calendar.SearchConditionManagerViewModel;
		env.SetFolders(("photos", 1), ("photos 2026", 1234));
		var items = manager.FilteredSearchConditionCandidates;

		manager.RefreshSearchTokenCandidates("photo");
		GetSuggestionTexts(manager).ShouldBe(["Folder=photos 2026&IncludeSubFolders", "Folder=photos&IncludeSubFolders"]);
		items[0].CountText.Value.ShouldBe("1,234");
		var photos = items[1];

		var counts = new List<int>();
		void OnChanged(object? sender, NotifyCollectionChangedEventArgs e) {
			counts.Add(items.Count);
		}
		items.CollectionChanged += OnChanged;
		manager.RefreshSearchTokenCandidates("photos");
		items.CollectionChanged -= OnChanged;

		// 完全一致になった「photos」が先頭に移る
		items[0].ShouldBeSameAs(photos);
		counts.ShouldAllBe(x => x > 0);

		manager.ClearSearchTokenCandidates();
		items.ShouldBeEmpty();
	}

	/// <summary>
	/// 候補を消したあとは、フォルダが変わっても候補が出直さないことを検証します。
	/// </summary>
	[Fact]
	public void FolderChange_RefreshesOnlyWhileShowingSuggestions() {
		using var env = new ViewerTestEnvironment();
		var manager = env.Calendar.SearchConditionManagerViewModel;
		env.SetFolders(("photos", 1));
		manager.RefreshSearchTokenCandidates("photos");

		env.SetFolders(("photos", 1), ("photos 2026", 1));
		env.WaitUntil(() => manager.FilteredSearchConditionCandidates.Count == 2);

		manager.ClearSearchTokenCandidates();
		env.SetFolders(("photos", 1));
		env.RunPending();
		manager.FilteredSearchConditionCandidates.ShouldBeEmpty();
	}

	/// <summary>
	/// 何も入力していないときは、検索欄で使った条件を新しい順に出し、入力先の行に既にあるものは除くことを検証します。
	/// </summary>
	[Fact]
	public void EmptyWord_ShowsRecentConditionsNotInRow() {
		using var env = new ViewerTestEnvironment();
		var manager = env.Calendar.SearchConditionManagerViewModel;
		manager.AddWordCondition("cat");
		manager.AddWordCondition("-dog");
		env.WaitUntil(() => manager.Rows[0].Items.Count == 2);

		manager.RefreshSearchTokenCandidates(string.Empty);
		manager.FilteredSearchConditionCandidates.ShouldBeEmpty();

		var secondRow = manager.AddOrRow();
		manager.RefreshSearchTokenCandidates(string.Empty, secondRow);
		GetSuggestionTexts(manager).ShouldBe(["NOT Word=dog", "Word=cat"]);
		manager.FilteredSearchConditionCandidates.ShouldAllBe(x => x.IsRecent && x.CountText.Value.Length == 0);

		Choose(env, secondRow, manager.FilteredSearchConditionCandidates[1]);
		env.Library.SearchConditions.Select(x => x.DisplayText).ShouldBe(["Word=cat", "NOT Word=dog", "OR", "Word=cat"]);
	}

	/// <summary>
	/// 候補から選んだ条件と、値を設定したプロパティの条件を記録し、設定する前の条件は記録しないことを検証します。
	/// </summary>
	[Fact]
	public void ChosenSuggestions_AreRecorded() {
		using var env = new ViewerTestEnvironment();
		var manager = env.Calendar.SearchConditionManagerViewModel;
		var recent = env.RootProvider.GetRequiredService<AppStateModel>().RecentSearchConditions;
		env.SetFolders(("photos", 1));

		manager.RefreshSearchTokenCandidates("photos");
		Choose(env, manager.Rows[0], manager.FilteredSearchConditionCandidates[0]);
		recent.Select(x => x.DisplayText).ShouldBe(["Folder=photos&IncludeSubFolders"]);

		manager.RefreshSearchTokenCandidates("prop.Rate");
		var rate = manager.FilteredSearchConditionCandidates.ShouldHaveSingleItem();
		Choose(env, manager.Rows[0], rate);
		recent.Count.ShouldBe(1);

		manager.ConfigurePropertyCondition(rate.SearchCondition, "Rate", SearchTypeComparison.GreaterThanOrEqual, "4");
		recent.Select(x => x.DisplayText).ShouldBe(["prop.Rate >= 4", "Folder=photos&IncludeSubFolders"]);
	}

	/// <summary>
	/// 同じ候補を、OR の別の行にも追加できることを検証します。
	/// </summary>
	[Fact]
	public void SameSuggestion_CanBeAddedToAnotherRow() {
		using var env = new ViewerTestEnvironment();
		var manager = env.Calendar.SearchConditionManagerViewModel;
		env.SetFolders(("photos", 1));

		manager.RefreshSearchTokenCandidates("photos");
		Choose(env, manager.Rows[0], manager.FilteredSearchConditionCandidates[0]);
		manager.ClearSearchTokenCandidates();
		var secondRow = manager.AddOrRow();
		manager.RefreshSearchTokenCandidates("photos", secondRow);
		Choose(env, secondRow, manager.FilteredSearchConditionCandidates[0]);

		env.Library.SearchConditions.OfType<FolderSearchCondition>().Count().ShouldBe(2);
		manager.Rows.Count.ShouldBe(2);
		manager.Rows.ShouldAllBe(x => x.Items.Count == 1);
	}
}