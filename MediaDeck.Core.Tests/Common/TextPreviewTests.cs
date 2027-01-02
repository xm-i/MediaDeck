using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="TextPreview"/> の単体テスト。
/// </summary>
public class TextPreviewTests {
	private const int MaxLength = 10;
	private const int MaxLines = 3;

	/// <summary>
	/// 文字数と行数が上限に収まる値は、そのまま表示することを検証します。
	/// </summary>
	[Theory]
	[InlineData("")]
	[InlineData("Canon")]
	[InlineData("1234567890")]
	[InlineData("a\nb\nc")]
	[InlineData("a\r\nb\r\nc")]
	public void Create_WithinLimits_ReturnsOriginalText(string text) {
		TextPreview.Create(text, MaxLength, MaxLines).ShouldBe(new TextPreview(text, false));
	}

	/// <summary>
	/// 文字数か行数の上限を超える値は、「…」を含めて上限に収まるように省略することを検証します。
	/// </summary>
	[Theory]
	[InlineData("12345678901", "123456789…")]
	[InlineData("12345678 abc", "12345678…")]
	[InlineData("a\nb\nc\nd", "a\nb\nc…")]
	[InlineData("a\r\nb\r\nc\r\nd", "a\r\nb\r\nc…")]
	[InlineData("a\rb\u2028c\u0085d", "a\rb\u2028c…")]
	[InlineData("a\n\n\n\nb", "a…")]
	[InlineData("a\nb\nc\nd1234567890", "a\nb\nc…")]
	public void Create_OverLimits_TruncatesWithEllipsis(string text, string expected) {
		TextPreview.Create(text, MaxLength, MaxLines).ShouldBe(new TextPreview(expected, true));
	}

	/// <summary>
	/// 末尾の空白と改行だけがはみ出す値は、省略したとはみなさず、末尾を除いて表示することを検証します。
	/// </summary>
	[Theory]
	[InlineData("Canon               ", "Canon")]
	[InlineData("a\nb\n\n\n\n", "a\nb")]
	public void Create_OnlyTrailingWhiteSpaceOverflows_IsNotTruncated(string text, string expected) {
		TextPreview.Create(text, MaxLength, MaxLines).ShouldBe(new TextPreview(expected, false));
	}

	/// <summary>
	/// 絵文字や結合文字の途中で切らないことを検証します。
	/// </summary>
	[Theory]
	[InlineData("12345678😀90", "12345678…")]
	[InlineData("1234567😀890", "1234567😀…")]
	[InlineData("12345678か\u309990", "12345678…")]
	public void Create_DoesNotSplitTextElement(string text, string expected) {
		TextPreview.Create(text, MaxLength, MaxLines).ShouldBe(new TextPreview(expected, true));
	}

	/// <summary>
	/// 先頭の取り出しでは、上限に収まる値は同じ文字列を返し、超える値は文字の途中で切らないことを検証します。
	/// </summary>
	[Theory]
	[InlineData("12345", "12345")]
	[InlineData("123456", "12345")]
	[InlineData("1234😀", "1234")]
	public void TakeStart_ReturnsHeadWithinLimit(string text, string expected) {
		TextPreview.TakeStart(text, 5).ShouldBe(expected);
	}

	/// <summary>
	/// 上限を超える行だけを、文字の途中を避けて改行することを検証します。
	/// </summary>
	[Theory]
	[InlineData("", "")]
	[InlineData("12345\n12345\r\n\r\n12345", "12345\n12345\r\n\r\n12345")]
	[InlineData("123456", "12345\n6")]
	[InlineData("123456789012", "12345\n67890\n12")]
	[InlineData("12\r\n1234567\r\n12", "12\r\n12345\n67\r\n12")]
	[InlineData("1234😀5", "1234\n😀5")]
	public void BreakLongLines_BreaksOnlyLongLines(string text, string expected) {
		TextPreview.BreakLongLines(text, 5).ShouldBe(expected);
	}

	/// <summary>
	/// 1 文字だけで上限を超える場合も、文字を壊さずに最後まで処理することを検証します。
	/// </summary>
	[Fact]
	public void BreakLongLines_TextElementLongerThanLimit_IsKeptWhole() {
		var element = "a" + new string('\u0301', 10);

		TextPreview.BreakLongLines(element, 5).ShouldBe(element);
		TextPreview.BreakLongLines(element + "b" + element, 5).ShouldBe($"{element}\nb\n{element}");
	}
}