using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Tags;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Tags;

/// <summary>
/// <see cref="TagExtensions"/> の単体テスト。
/// </summary>
public class TagExtensionsTests {
	[Theory]
	[InlineData("test", true, null, "testtag")] // タグ名一致
	[InlineData("TEST", true, null, "testtag")] // タグ名大文字小文字無視一致
	[InlineData("alias", true, "TestAlias", "tag")] // エイリアス一致
	[InlineData("ruby", true, "TestAlias", "tag")] // ルビ一致
	[InlineData("romaji", true, "TestAlias", "tag")] // ローマ字一致
	[InlineData("nomatch", false, null, "tag")] // 不一致
	[InlineData("", false, null, "tag")] // 空文字
	[InlineData(null, false, null, "tag")] // null
	public void MatchesFilter_ShouldFilterCorrectly(string? searchText, bool expectedResult, string? expectedRepresentativeText, string tagName) {
		// Arrange
		var tagMock = new Mock<ITagModel>();
		tagMock.SetupGet(x => x.TagName).Returns(tagName);

		var aliasList = new List<ITagAliasModel>();
		if (tagName == "tag") {
			var aliasMock = new Mock<ITagAliasModel>();
			aliasMock.SetupGet(x => x.Alias).Returns("TestAlias");
			aliasMock.SetupGet(x => x.Ruby).Returns("testruby");
			aliasMock.SetupGet(x => x.Romaji).Returns("testromaji");
			aliasList.Add(aliasMock.Object);
		}
		tagMock.SetupGet(x => x.TagAliases).Returns(aliasList);

		// Act
		var result = tagMock.Object.MatchesFilter(searchText ?? string.Empty, out var representativeText);

		// Assert
		result.ShouldBe(expectedResult);
		representativeText.ShouldBe(expectedRepresentativeText);
	}

	/// <summary>
	/// タグ名・ルビ・別名の一致で、大文字小文字（キリル文字を含む）・全角半角・ひらがなカタカナの違いを無視することを検証します。
	/// </summary>
	/// <param name="searchText">検索テキスト</param>
	/// <param name="expectedRepresentativeText">一致した別名（タグ名・ルビで一致した場合は null）</param>
	[Theory]
	[InlineData("ねこ", null)] // ルビ「ネコ」とひらがなで一致
	[InlineData("ﾈｺ", null)] // 半角カタカナで一致
	[InlineData("ＣＡＴ", null)] // 全角英字でタグ名「Cat」に一致
	[InlineData("кошка", "КОШКА")] // キリル文字の大文字小文字を無視して別名に一致
	public void MatchesFilter_IgnoresCaseWidthAndKana(string searchText, string? expectedRepresentativeText) {
		var tagMock = new Mock<ITagModel>();
		tagMock.SetupGet(x => x.TagName).Returns("Cat");
		tagMock.SetupGet(x => x.Ruby).Returns("ネコ");
		var aliasMock = new Mock<ITagAliasModel>();
		aliasMock.SetupGet(x => x.Alias).Returns("КОШКА");
		tagMock.SetupGet(x => x.TagAliases).Returns([aliasMock.Object]);

		tagMock.Object.MatchesFilter(searchText, out var representativeText).ShouldBeTrue();
		representativeText.ShouldBe(expectedRepresentativeText);
	}
}