using MediaDeck.Composition.Interfaces;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="StringProviderFormatExtensions"/> の単体テスト。
/// </summary>
public sealed class StringProviderFormatExtensionsTests {
	/// <summary>
	/// 書式のリソースがある場合は、その記号で組み立てることを検証します（日本語・中国語の全角括弧と読点）。
	/// </summary>
	[Fact]
	public void Formats_UseResourceSymbols() {
		using var _ = new TestCultureScope("ja-JP");
		var sp = CreateProvider(new Dictionary<string, string> {
			[StringProviderFormatExtensions.ParenthesizedFormatKey] = "{0}（{1}）",
			[StringProviderFormatExtensions.ListSeparatorKey] = "、",
			[StringProviderFormatExtensions.ParenthesizedCountFormatKey] = "（{0}）",
			[StringProviderFormatExtensions.CountSuffixFormatKey] = "（{0}）",
			[StringProviderFormatExtensions.FilterOperatorFirstKey] = "false",
		});

		sp.FormatParenthesized("評価", "昇順").ShouldBe("評価（昇順）");
		sp.JoinList(["画像", "動画", "PDF"]).ShouldBe("画像、動画、PDF");
		sp.GetListSeparator().ShouldBe("、");
		sp.FormatParenthesizedCount(1234).ShouldBe("（1,234）");
		sp.FormatCountSuffix(12L).ShouldBe("（12）");
		sp.IsFilterOperatorFirst().ShouldBeFalse();
	}

	/// <summary>
	/// 書式のリソースが見つからない（キーがそのまま返る）場合は、英語の記号で組み立てることを検証します。
	/// </summary>
	[Fact]
	public void Formats_FallBackToEnglishSymbols_WhenResourceIsMissing() {
		using var _ = new TestCultureScope("en-US");
		var sp = CreateProvider([]);

		sp.FormatParenthesized("Rating", "Ascending").ShouldBe("Rating (Ascending)");
		sp.JoinList(["Image", "Video"]).ShouldBe("Image, Video");
		sp.FormatParenthesizedCount(1234).ShouldBe("(1,234)");
		sp.FormatCountSuffix(5).ShouldBe(" (5)");
		sp.FormatCountSuffix("1.2k").ShouldBe(" (1.2k)");
		sp.FormatCountSuffix(null).ShouldBe(" ()");
		sp.IsFilterOperatorFirst().ShouldBeTrue();
	}

	/// <summary>
	/// 件数の桁区切りは現在のカルチャに従うことを検証します。
	/// </summary>
	[Fact]
	public void FormatParenthesizedCount_UsesCurrentCultureGroupSeparator() {
		using var _ = new TestCultureScope("de-DE");
		var sp = CreateProvider([]);

		sp.FormatParenthesizedCount(1234567).ShouldBe("(1.234.567)");
	}

	/// <summary>
	/// 書式のリソースが壊れている場合は、英語の記号で組み立てることを検証します。
	/// </summary>
	[Fact]
	public void FormatParenthesized_FallsBack_WhenResourceFormatIsBroken() {
		var sp = CreateProvider(new Dictionary<string, string> {
			[StringProviderFormatExtensions.ParenthesizedFormatKey] = "{0} ({2})",
			[StringProviderFormatExtensions.FilterOperatorFirstKey] = "yes",
		});

		sp.FormatParenthesized("A", "B").ShouldBe("A (B)");
		sp.IsFilterOperatorFirst().ShouldBeTrue();
	}

	/// <summary>
	/// 指定した値を返し、ない場合はキーをそのまま返す文字列プロバイダーを作ります。
	/// </summary>
	/// <param name="values">リソースの値。</param>
	/// <returns>文字列プロバイダー。</returns>
	private static IStringProvider CreateProvider(Dictionary<string, string> values) {
		var mock = new Mock<IStringProvider>();
		mock.Setup(x => x.GetString(It.IsAny<string>()))
			.Returns((string key) => values.TryGetValue(key, out var value) ? value : key);
		return mock.Object;
	}
}