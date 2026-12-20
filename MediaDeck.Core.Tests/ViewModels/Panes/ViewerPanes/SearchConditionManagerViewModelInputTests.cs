using MediaDeck.ViewModels.Panes.ViewerPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.ViewerPanes;

/// <summary>
/// <see cref="SearchConditionManagerViewModel"/> の検索欄の入力の解釈のユニットテストクラスです。
/// </summary>
public class SearchConditionManagerViewModelInputTests {
	/// <summary>
	/// IME の区切り（「、」「，」「､」）で分けた単語と、最後の区切りより後ろの入力中の文字列を返すことを検証します。
	/// </summary>
	/// <param name="text">検索欄の入力</param>
	/// <param name="expectedWords">確定する単語（「|」区切り）</param>
	/// <param name="expectedRemainder">入力中の残り</param>
	[Theory]
	[InlineData("猫、", "猫", "")]
	[InlineData("猫、犬、と", "猫|犬", "と")]
	[InlineData("猫，犬", "猫", "犬")]
	[InlineData("猫､ 犬 、", "猫|犬", "")]
	[InlineData("、、猫", "", "猫")]
	public void SplitByExtraDelimiters_SplitsCompletedWords(string text, string expectedWords, string expectedRemainder) {
		var words = SearchConditionManagerViewModel.SplitByExtraDelimiters(text, out var remainder);

		words.ShouldNotBeNull();
		words.ShouldBe(expectedWords.Length == 0 ? [] : expectedWords.Split('|'));
		remainder.ShouldBe(expectedRemainder);
	}

	/// <summary>
	/// IME の区切りがない入力（半角の「,」はツールキット側で扱う）は分けず、入力をそのまま残すことを検証します。
	/// </summary>
	/// <param name="text">検索欄の入力</param>
	[Theory]
	[InlineData("猫")]
	[InlineData("cat,dog")]
	[InlineData("")]
	public void SplitByExtraDelimiters_ReturnsNull_WhenNoExtraDelimiter(string text) {
		SearchConditionManagerViewModel.SplitByExtraDelimiters(text, out var remainder).ShouldBeNull();
		remainder.ShouldBe(text);
	}
}