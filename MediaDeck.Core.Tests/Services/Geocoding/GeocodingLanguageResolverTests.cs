using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Services.Geocoding;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Geocoding;

/// <summary>
/// <see cref="GeocodingLanguageResolver"/> の単体テスト。
/// </summary>
public sealed class GeocodingLanguageResolverTests {
	/// <summary>
	/// 11 言語・地域タグ・非対応タグ・不正タグが期待通り正規化されることを検証します。
	/// </summary>
	[Theory]
	[InlineData("en", "en")]
	[InlineData("en-US", "en")]
	[InlineData("ja", "ja")]
	[InlineData("ja-JP", "ja")]
	[InlineData("zh-Hans", "zh-Hans")]
	[InlineData("zh-CN", "zh-Hans")]
	[InlineData("zh-SG", "zh-Hans")]
	[InlineData("zh", "zh-Hans")]
	[InlineData("zh-Hant", "zh-Hant")]
	[InlineData("zh-TW", "zh-Hant")]
	[InlineData("zh-HK", "zh-Hant")]
	[InlineData("zh-MO", "zh-Hant")]
	[InlineData("ko", "ko")]
	[InlineData("ko-KR", "ko")]
	[InlineData("de", "de")]
	[InlineData("de-DE", "de")]
	[InlineData("es", "es")]
	[InlineData("es-ES", "es")]
	[InlineData("fr", "fr")]
	[InlineData("fr-FR", "fr")]
	[InlineData("pt-BR", "pt-BR")]
	[InlineData("pt-PT", "pt-BR")]
	[InlineData("ru", "ru")]
	[InlineData("it", "it")]
	[InlineData("sv-SE", "en")]
	[InlineData("invalid_tag_123", "en")]
	public void ResolveLanguage_MapsLanguageTagsCorrectly(string input, string expected) {
		GeocodingLanguageResolver.ResolveLanguage(input).ShouldBe(expected);
	}

	/// <summary>
	/// 東アジア言語は広域→詳細のスペース区切り、欧米言語は詳細→広域のカンマ区切りになり、
	/// 連続重複名が 1 つに集約されることを検証します。
	/// </summary>
	[Fact]
	public void FormatDisplayName_AppliesLanguageOrderAndDeduplicatesConsecutiveNames() {
		ReverseGeocodingAddress[] tokyo = [
			new("country", "日本"),
			new("region", "東京都"),
			new("locality", "千代田区"),
			new("neighborhood", "丸の内"),
		];
		GeocodingLanguageResolver.FormatDisplayName(tokyo, "ja").ShouldBe("日本 東京都 千代田区 丸の内");
		GeocodingLanguageResolver.FormatDisplayName(tokyo, "zh-Hans").ShouldBe("日本 東京都 千代田区 丸の内");
		GeocodingLanguageResolver.FormatDisplayName(tokyo, "ko").ShouldBe("日本 東京都 千代田区 丸の内");

		ReverseGeocodingAddress[] paris = [
			new("country", "France"),
			new("region", "Ile-de-France"),
			new("county", "Paris"),
			new("locality", "Paris"),
		];
		GeocodingLanguageResolver.FormatDisplayName(paris, "en").ShouldBe("Paris, Ile-de-France, France");
		GeocodingLanguageResolver.FormatDisplayName(paris, "fr").ShouldBe("Paris, Ile-de-France, France");
		GeocodingLanguageResolver.FormatDisplayName(paris, "de").ShouldBe("Paris, Ile-de-France, France");

		GeocodingLanguageResolver.FormatDisplayName([], "ja").ShouldBeNull();
		GeocodingLanguageResolver.FormatDisplayName([new("country", " ")], "en").ShouldBeNull();
	}
}