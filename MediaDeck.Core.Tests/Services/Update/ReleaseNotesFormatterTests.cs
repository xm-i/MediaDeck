using MediaDeck.Core.Services.Update;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Update;

/// <summary>
/// <see cref="ReleaseNotesFormatter"/> の単体テストクラス
/// </summary>
public class ReleaseNotesFormatterTests {
	/// <summary>
	/// 見出し・箇条書き・強調・リンク・コードの記号を取り除き、箇条書きを「•」に置き換えることを確認します。
	/// </summary>
	[Fact]
	public void ToDisplayText_RemovesMarkdownSyntax() {
		// Arrange
		const string markdown = "### English\r\n#### Bug Fixes\r\n- Fixed **crash** when opening [files](https://example.com)\r\n  * Nested `code`\r\nPlain line";

		// Act
		var text = ReleaseNotesFormatter.ToDisplayText(markdown);

		// Assert
		text.ShouldBe("English\nBug Fixes\n• Fixed crash when opening files\n  • Nested code\nPlain line");
	}

	/// <summary>
	/// 空のリリースノートは空文字を返すことを確認します。
	/// </summary>
	/// <param name="markdown">リリースノート</param>
	[Theory]
	[InlineData("")]
	[InlineData("   ")]
	public void ToDisplayText_WhenEmpty_ReturnsEmpty(string markdown) {
		ReleaseNotesFormatter.ToDisplayText(markdown).ShouldBe(string.Empty);
	}
}