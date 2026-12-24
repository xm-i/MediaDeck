using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="SearchConditionRowViewModel"/> のユニットテストクラスです。
/// </summary>
public class SearchConditionRowViewModelTests {
	private const string Placeholder = "検索条件を追加...";

	/// <summary>
	/// トークンの件数変化（初期状態・1 件追加・2 件追加・1 件削除・最後の 1 件削除）に応じて
	/// <see cref="SearchConditionRowViewModel.PlaceholderText"/> が切り替わることを検証します。
	/// </summary>
	[Fact]
	public void PlaceholderText_TogglesByItemCount() {
		var stringProvider = new StubStringProvider();
		using var hasSearchConditionsToSave = new BindableReactiveProperty<bool>(false);
		using var row = new SearchConditionRowViewModel(false, hasSearchConditionsToSave, Placeholder);
		using var first = new SearchConditionViewModel(new WordSearchCondition { Word = "cat" }, stringProvider);
		using var second = new SearchConditionViewModel(new WordSearchCondition { Word = "dog" }, stringProvider);

		// 初期状態（0 件）ではプレースホルダが表示される
		row.PlaceholderText.Value.ShouldBe(Placeholder);

		// 1 件追加すると空文字列になる
		row.Items.Add(first);
		row.PlaceholderText.Value.ShouldBe(string.Empty);

		// 2 件目を追加しても空文字列のまま
		row.Items.Add(second);
		row.PlaceholderText.Value.ShouldBe(string.Empty);

		// 1 件削除して残り 1 件になっても空文字列のまま
		row.Items.Remove(first);
		row.PlaceholderText.Value.ShouldBe(string.Empty);

		// 最後の 1 件を削除して 0 件になると元のプレースホルダに戻る
		row.Items.Remove(second);
		row.PlaceholderText.Value.ShouldBe(Placeholder);
	}

	/// <summary>
	/// <see cref="SearchConditionRowViewModel.Items"/> を一括クリア（Reset）して 0 件にした場合も
	/// <see cref="SearchConditionRowViewModel.PlaceholderText"/> が元の文字列に戻ることを検証します。
	/// </summary>
	[Fact]
	public void PlaceholderText_RestoresOnClear() {
		var stringProvider = new StubStringProvider();
		using var hasSearchConditionsToSave = new BindableReactiveProperty<bool>(false);
		using var row = new SearchConditionRowViewModel(false, hasSearchConditionsToSave, Placeholder);
		using var first = new SearchConditionViewModel(new WordSearchCondition { Word = "cat" }, stringProvider);
		using var second = new SearchConditionViewModel(new WordSearchCondition { Word = "dog" }, stringProvider);

		row.Items.Add(first);
		row.Items.Add(second);
		row.PlaceholderText.Value.ShouldBe(string.Empty);

		row.Items.Clear();
		row.PlaceholderText.Value.ShouldBe(Placeholder);
	}

	/// <summary>
	/// 破棄後に <see cref="SearchConditionRowViewModel.Items"/> を変更しても例外が発生せず、
	/// <see cref="SearchConditionRowViewModel.PlaceholderText"/> が更新されないことを検証します。
	/// </summary>
	[Fact]
	public void PlaceholderText_StopsUpdatingAfterDispose() {
		var stringProvider = new StubStringProvider();
		using var hasSearchConditionsToSave = new BindableReactiveProperty<bool>(false);
		var row = new SearchConditionRowViewModel(false, hasSearchConditionsToSave, Placeholder);
		using var item = new SearchConditionViewModel(new WordSearchCondition { Word = "cat" }, stringProvider);

		row.PlaceholderText.Value.ShouldBe(Placeholder);
		row.Dispose();

		Should.NotThrow(() => row.Items.Add(item));
		row.PlaceholderText.Value.ShouldBe(Placeholder);
	}
}