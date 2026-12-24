using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="SearchTextNormalizer"/> の単体テスト。
/// </summary>
public sealed class SearchTextNormalizerTests {
	/// <summary>
	/// 大文字小文字・全角半角の違いをそろえ、ひらがなとカタカナはそのままにすることを検証します。
	/// </summary>
	/// <param name="text">対象の文字列</param>
	/// <param name="expected">そろえた文字列</param>
	[Theory]
	[InlineData("Sunset.JPG", "sunset.jpg")]
	[InlineData("ＰＨＯＴＯ１２３", "photo123")]
	[InlineData("ｶﾞｲﾄﾞ", "ガイド")]
	[InlineData("カタカナ", "カタカナ")]
	[InlineData("ひらがな", "ひらがな")]
	[InlineData("МОСКВА", "москва")]
	[InlineData("ÉCOLE", "école")]
	[InlineData("ΑΘΗΝΑ", "αθηνα")]
	[InlineData("ー漢字", "ー漢字")]
	[InlineData("", "")]
	public void Normalize_FoldsCaseAndWidth(string text, string expected) {
		SearchTextNormalizer.Normalize(text).ShouldBe(expected);
	}

	/// <summary>
	/// <see langword="null"/> はそのまま返すことを検証します。
	/// </summary>
	[Fact]
	public void Normalize_ReturnsNull_ForNull() {
		SearchTextNormalizer.Normalize(null).ShouldBeNull();
	}

	/// <summary>
	/// ひらがなとカタカナ、アクセントの有無、濁点の有無は区別することを検証します。
	/// </summary>
	[Fact]
	public void Contains_DistinguishesKanaAccentsAndVoicedMarks() {
		SearchTextNormalizer.Contains(@"C:\写真\カメラ", "かめら").ShouldBeFalse();
		SearchTextNormalizer.Contains("café", "cafe").ShouldBeFalse();
		SearchTextNormalizer.Contains("かがみ", "かか").ShouldBeFalse();
	}

	/// <summary>
	/// 部分一致と前方一致で、表記の揺れを無視することを検証します。
	/// </summary>
	[Fact]
	public void ContainsAndStartsWith_IgnoreCaseAndWidth() {
		SearchTextNormalizer.Contains(@"C:\写真\カメラ", "ｶﾒﾗ").ShouldBeTrue();
		SearchTextNormalizer.Contains("Москва 2024", "МОСК").ShouldBeTrue();
		SearchTextNormalizer.StartsWith("ﾘﾝｺﾞ", "リン").ShouldBeTrue();
		SearchTextNormalizer.StartsWith("ﾘﾝｺﾞ", "りん").ShouldBeFalse();
		SearchTextNormalizer.Contains(null, "a").ShouldBeFalse();
		SearchTextNormalizer.Contains("a", null).ShouldBeFalse();
		SearchTextNormalizer.StartsWith(null, "a").ShouldBeFalse();
	}
}