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

	/// <summary>
	/// 選んだ日付の形式が、元のカルチャの区切りの記号に左右されずに使われ、時刻や月の書式は元のカルチャのままになることを検証します。
	/// </summary>
	/// <param name="cultureName">元のカルチャ</param>
	/// <param name="pattern">短い日付の書式</param>
	/// <param name="expected">期待する日付の表示</param>
	[Theory]
	[InlineData("de-DE", "yyyy/MM/dd", "2026/12/31")]
	[InlineData("ja-JP", "dd.MM.yyyy", "31.12.2026")]
	[InlineData("en-US", "yyyy-MM-dd", "2026-12-31")]
	[InlineData("ru-RU", "MM/dd/yyyy", "12/31/2026")]
	public void Customize_ShortDatePattern_ReplacesOnlyDate(string cultureName, string pattern, string expected) {
		var culture = new CultureInfo(cultureName);
		var date = new DateTime(2026, 12, 31, 14, 5, 0);

		var result = AppCultureResolver.Customize(culture, pattern, null);

		date.ToString("d", result).ShouldBe(expected);
		date.ToString("g", result).ShouldBe($"{expected} {date.ToString("t", culture)}");
		date.ToString("Y", result).ShouldBe(date.ToString("Y", culture));
		date.ToString("M", result).ShouldBe(date.ToString("M", culture));
		result.DateTimeFormat.FirstDayOfWeek.ShouldBe(culture.DateTimeFormat.FirstDayOfWeek);
		result.Name.ShouldBe(cultureName);
		result.IsReadOnly.ShouldBeTrue();
	}

	/// <summary>
	/// 地域設定が和暦でも、日付の形式を選んだ場合は西暦で表示することを検証します。
	/// </summary>
	[Fact]
	public void Customize_JapaneseEraCalendar_UsesGregorianYear() {
		var culture = new CultureInfo("ja-JP");
		culture.DateTimeFormat.Calendar = new JapaneseCalendar();

		var result = AppCultureResolver.Customize(culture, "yyyy/MM/dd", null);

		new DateTime(2026, 12, 31).ToString("d", result).ShouldBe("2026/12/31");
	}

	/// <summary>
	/// 選んだ週の始まりの曜日だけが置き換わり、元のカルチャは変わらないことを検証します。
	/// </summary>
	[Fact]
	public void Customize_FirstDayOfWeek_ReplacesOnlyFirstDay() {
		var culture = new CultureInfo("ja-JP");

		var result = AppCultureResolver.Customize(culture, null, DayOfWeek.Monday);

		result.DateTimeFormat.FirstDayOfWeek.ShouldBe(DayOfWeek.Monday);
		result.DateTimeFormat.ShortDatePattern.ShouldBe(culture.DateTimeFormat.ShortDatePattern);
		culture.DateTimeFormat.FirstDayOfWeek.ShouldBe(DayOfWeek.Sunday);
	}

	/// <summary>
	/// 置き換えるものがない場合と、存在しない曜日の場合は、元のカルチャのままになることを検証します。
	/// </summary>
	/// <param name="firstDayOfWeek">週の始まりの曜日</param>
	[Theory]
	[InlineData(null)]
	[InlineData((DayOfWeek)7)]
	[InlineData((DayOfWeek)(-1))]
	public void Customize_NothingToReplace_ReturnsSameCulture(DayOfWeek? firstDayOfWeek) {
		var culture = new CultureInfo("ja-JP");

		AppCultureResolver.Customize(culture, null, firstDayOfWeek).ShouldBeSameAs(culture);
	}

	/// <summary>
	/// 置き換えたカルチャから、置き換える前の書式を取り出せることを検証します。
	/// </summary>
	[Fact]
	public void WithoutCustomization_ReturnsOriginalFormat() {
		var culture = new CultureInfo("de-DE");
		var customized = AppCultureResolver.Customize(culture, "yyyy/MM/dd", DayOfWeek.Saturday);

		var result = AppCultureResolver.WithoutCustomization(customized);

		result.DateTimeFormat.ShortDatePattern.ShouldBe(culture.DateTimeFormat.ShortDatePattern);
		result.DateTimeFormat.DateSeparator.ShouldBe(culture.DateTimeFormat.DateSeparator);
		result.DateTimeFormat.FirstDayOfWeek.ShouldBe(DayOfWeek.Monday);
	}
}