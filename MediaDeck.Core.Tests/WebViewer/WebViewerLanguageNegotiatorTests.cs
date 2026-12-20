using MediaDeck.WebViewer.Localization;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerLanguageNegotiator"/> の単体テスト。
/// </summary>
public sealed class WebViewerLanguageNegotiatorTests {
	/// <summary>
	/// Accept-Language の値から、優先度と対応言語に従って言語が選ばれることを検証します。
	/// </summary>
	/// <param name="acceptLanguage">Accept-Language ヘッダーの値。</param>
	/// <param name="expected">選ばれるべき言語タグ（null はアプリの表示言語を使う）。</param>
	[Theory]
	[InlineData("ja", "ja-JP")]
	[InlineData("ja-JP,en;q=0.8", "ja-JP")]
	[InlineData("EN-gb", "en-US")]
	[InlineData("fr-CA,fr;q=0.9", "fr-FR")]
	[InlineData("pt-PT", "pt-BR")]
	[InlineData("en;q=0.5,de;q=0.9", "de-DE")]
	[InlineData("ko;q=0.7,it;q=0.7", "ko-KR")]
	[InlineData("xx,yy-ZZ,es-MX;q=0.1", "es-ES")]
	[InlineData("zh", "zh-CN")]
	[InlineData("zh-Hans-CN", "zh-CN")]
	[InlineData("zh-SG", "zh-CN")]
	[InlineData("zh-Hant", "zh-TW")]
	[InlineData("zh-HK", "zh-TW")]
	[InlineData("zh-MO", "zh-TW")]
	[InlineData("ru;q=0,en", "en-US")]
	[InlineData("*", null)]
	[InlineData("xx-YY", null)]
	[InlineData("", null)]
	[InlineData(null, null)]
	[InlineData(" , ;q=1", null)]
	public void Negotiate_ReturnsBestSupportedLanguage(string? acceptLanguage, string? expected) {
		WebViewerLanguageNegotiator.Negotiate(acceptLanguage).ShouldBe(expected);
	}

	/// <summary>
	/// 優先度の値が不正な場合でも例外にならないことを検証します。
	/// </summary>
	[Fact]
	public void Negotiate_InvalidQuality_DoesNotThrow() {
		Should.NotThrow(() => WebViewerLanguageNegotiator.Negotiate("ja;q=abc,en;q="));
	}
}