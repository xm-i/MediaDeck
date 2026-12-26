using System.Globalization;
using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="AppCultureResolver"/> の単体テスト。
/// </summary>
public sealed class AppCultureResolverTests {
	/// <summary>
	/// 地域設定の言語が表示言語と異なる場合は、書式のカルチャを表示言語の既定の地域にすることを検証します。
	/// </summary>
	/// <param name="languageTag">表示言語</param>
	/// <param name="regional">地域設定</param>
	/// <param name="expectedUi">期待する UI カルチャ</param>
	/// <param name="expectedFormat">期待する書式のカルチャ</param>
	[Theory]
	[InlineData("de", "ja-JP", "de", "de-DE")]
	[InlineData("ja", "en-US", "ja", "ja-JP")]
	[InlineData("zh-Hans", "en-US", "zh-Hans", "zh-CN")]
	[InlineData("zh-Hant", "ja-JP", "zh-Hant", "zh-TW")]
	[InlineData("pt-BR", "de-DE", "pt-BR", "pt-BR")]
	public void Resolve_DifferentLanguage_UsesDefaultRegionOfDisplayLanguage(string languageTag, string regional, string expectedUi, string expectedFormat) {
		var result = AppCultureResolver.Resolve(languageTag, new CultureInfo(regional));

		result.ShouldNotBeNull();
		result.Value.UICulture.Name.ShouldBe(expectedUi);
		result.Value.FormatCulture.Name.ShouldBe(expectedFormat);
	}

	/// <summary>
	/// 地域設定の言語が表示言語と同じ場合は、地域設定の書式を尊重することを検証します。
	/// </summary>
	/// <param name="languageTag">表示言語</param>
	/// <param name="regional">地域設定</param>
	[Theory]
	[InlineData("en", "en-GB")]
	[InlineData("de", "de-CH")]
	[InlineData("zh-Hant", "zh-TW")]
	[InlineData("zh-Hant", "zh-HK")]
	public void Resolve_SameLanguage_KeepsRegionalCulture(string languageTag, string regional) {
		var regionalCulture = new CultureInfo(regional);

		var result = AppCultureResolver.Resolve(languageTag, regionalCulture);

		result.ShouldNotBeNull();
		result.Value.UICulture.Name.ShouldBe(languageTag);
		result.Value.FormatCulture.ShouldBeSameAs(regionalCulture);
	}

	/// <summary>
	/// 言語タグが空または不正な場合は、カルチャを変更しないことを検証します。
	/// </summary>
	/// <param name="languageTag">表示言語</param>
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("  ")]
	[InlineData("WebViewerWeb_LanguageTag")]
	public void Resolve_InvalidTag_ReturnsNull(string? languageTag) {
		AppCultureResolver.Resolve(languageTag, new CultureInfo("en-US")).ShouldBeNull();
	}
}