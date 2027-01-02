using System.Globalization;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.CustomProperties;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.CustomProperties;

/// <summary>
/// <see cref="CustomPropertyValueText"/> と <see cref="CustomPropertyTypeDisplay"/> の単体テスト。
/// </summary>
public class CustomPropertyValueTextTests {
	/// <summary>
	/// 数値の入力は、桁区切り、全角、地域の小数点、全角の空白を受け付け、数値でない文字と大きすぎる値は受け付けないことを検証します。
	/// </summary>
	/// <param name="culture">カルチャ名</param>
	/// <param name="text">入力した文字</param>
	/// <param name="expected">読み取る数値。読めない場合は <c>null</c></param>
	[Theory]
	[InlineData("ja-JP", "1200", 1200.0)]
	[InlineData("ja-JP", " 1,234,567.5 ", 1234567.5)]
	[InlineData("ja-JP", "１，２００", 1200.0)]
	[InlineData("ja-JP", "−3", -3.0)]
	[InlineData("ja-JP", "-0.5", -0.5)]
	[InlineData("de-DE", "1.234,5", 1234.5)]
	[InlineData("fr-FR", "1 234,5", 1234.5)]
	[InlineData("de-CH", "1’234.5", 1234.5)]
	[InlineData("de-CH", "1'234.5", 1234.5)]
	[InlineData("ja-JP", "", null)]
	[InlineData("ja-JP", "千円", null)]
	[InlineData("ja-JP", "1e5", null)]
	[InlineData("ja-JP", "12-3", null)]
	public void TryParseNumber_AcceptsLocalizedInput(string culture, string text, double? expected) {
		using var scope = new TestCultureScope(culture);

		CustomPropertyValueText.TryParseNumber(text, out var number).ShouldBe(expected is not null);
		number.ShouldBe(expected ?? number);
	}

	/// <summary>
	/// 画面に出した数値をそのまま入力し直しても、同じ値になることを検証します。
	/// </summary>
	/// <param name="culture">カルチャ名</param>
	[Theory]
	[InlineData("ja-JP")]
	[InlineData("en-US")]
	[InlineData("de-DE")]
	[InlineData("fr-FR")]
	[InlineData("pt-BR")]
	[InlineData("ru-RU")]
	[InlineData("it-IT")]
	[InlineData("es-ES")]
	[InlineData("de-CH")]
	public void FormatNumber_CanBeParsedBack(string culture) {
		using var scope = new TestCultureScope(culture);

		foreach (var number in new[] { 0, 1200, 12345678, -1234.5, 0.125, 999.999 }) {
			CustomPropertyValueText.TryParseNumber(CustomPropertyValueText.FormatNumber(number), out var parsed).ShouldBeTrue();
			parsed.ShouldBe(number, $"{culture}: {CustomPropertyValueText.FormatNumber(number)}");
		}
	}

	/// <summary>
	/// 種類ごとの表示と、複数の値の区切り、削除された選択肢を除くことを検証します。
	/// </summary>
	[Fact]
	public void Format_ByValueType() {
		using var scope = new TestCultureScope("ja-JP");
		var strings = new StubStringProvider();

		CustomPropertyValueText.Format(Define(CustomPropertyValueType.Number), CustomPropertyValue.FromNumber(1800), strings).ShouldBe("1,800");
		CustomPropertyValueText.Format(Define(CustomPropertyValueType.Date), CustomPropertyValue.FromDate(new DateOnly(2026, 1, 15)), strings)
			.ShouldBe(new DateOnly(2026, 1, 15).ToString("d", CultureInfo.CurrentCulture));
		CustomPropertyValueText.Format(Define(CustomPropertyValueType.Date), CustomPropertyValue.FromText("日付でない"), strings).ShouldBeEmpty();
		CustomPropertyValueText.Format(Define(CustomPropertyValueType.Boolean), CustomPropertyValue.FromBoolean(true), strings).ShouldNotBeEmpty();
		CustomPropertyValueText.Format(Define(CustomPropertyValueType.Text), [CustomPropertyValue.FromText("山田"), CustomPropertyValue.FromText("佐藤")], strings)
			.ShouldBe("山田, 佐藤");
		CustomPropertyValueText.Format(Define(CustomPropertyValueType.Choice), [CustomPropertyValue.FromChoice(1), CustomPropertyValue.FromChoice(9)], strings).ShouldBe("壁紙");
		CustomPropertyValueText.Format(Define(CustomPropertyValueType.Text), [], strings).ShouldBeEmpty();
	}

	/// <summary>
	/// すべての種類に、重複のない名前とアイコンがあることを検証します。
	/// </summary>
	[Fact]
	public void TypeDisplay_CoversAllTypes() {
		var types = Enum.GetValues<CustomPropertyValueType>();
		var strings = new StubStringProvider();

		types.Select(x => CustomPropertyTypeDisplay.GetName(x, strings)).Distinct().Count().ShouldBe(types.Length);
		types.Select(CustomPropertyTypeDisplay.GetIconGlyph).Distinct().Count().ShouldBe(types.Length);
		CustomPropertyTypeDisplay.GetSummary(Define(CustomPropertyValueType.Text), strings).ShouldBe("CustomPropertyValueType_Text");
		CustomPropertyTypeDisplay.GetSummary(Define(CustomPropertyValueType.Text) with {
			IsArray = true
		}, strings).ShouldBe("CustomProperties_MultipleSummaryFormat");
	}

	private static CustomPropertyDefinition Define(CustomPropertyValueType valueType) {
		return new(1, "名前", valueType, false, null, null, CustomPropertyMediaTypes.None, CustomPropertyMediaTypes.None, [new(1, "壁紙")]);
	}
}