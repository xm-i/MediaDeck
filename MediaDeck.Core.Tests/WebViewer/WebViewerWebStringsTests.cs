using MediaDeck.Composition.Interfaces;
using MediaDeck.WebViewer.Localization;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.WebViewer;

/// <summary>
/// <see cref="WebViewerWebStrings"/> の単体テスト。
/// </summary>
public sealed class WebViewerWebStringsTests {
	/// <summary>
	/// 各言語で必須の複数形サフィックスのみを <see cref="IStringProvider.GetString(string)"/> に問い合わせ、不要なサフィックスを問い合わせないことを検証します。
	/// </summary>
	/// <param name="languageTag">言語タグ。</param>
	/// <param name="expectedSuffixes">問い合わせるべきサフィックス一覧。</param>
	/// <param name="unexpectedSuffixes">問い合わせてはならないサフィックス一覧。</param>
	[Theory]
	[InlineData("ja", new[] { "_Other" }, new[] { "_One", "_Few", "_Many" })]
	[InlineData("en", new[] { "_One", "_Other" }, new[] { "_Few", "_Many" })]
	[InlineData("fr", new[] { "_One", "_Other" }, new[] { "_Few", "_Many" })]
	[InlineData("ru", new[] { "_One", "_Few", "_Many", "_Other" }, new string[0])]
	public void Resolve_QueriesOnlyRequiredPluralSuffixes(string languageTag, string[] expectedSuffixes, string[] unexpectedSuffixes) {
		var queriedKeys = new List<string>();
		var stringProvider = new Mock<IStringProvider>();
		stringProvider
			.Setup(x => x.GetString(It.IsAny<string>()))
			.Returns<string>(key => {
				queriedKeys.Add(key);
				return key == "WebViewerWeb_LanguageTag" ? languageTag : $"val:{key}";
			});

		var resolved = WebViewerWebStrings.Resolve(stringProvider.Object);

		resolved["LanguageTag"].ShouldBe(languageTag);
		foreach (var name in WebViewerWebStrings.PluralNames) {
			resolved.ShouldNotContainKey(name);
			queriedKeys.ShouldNotContain(WebViewerWebStrings.KeyPrefix + name);

			foreach (var suffix in expectedSuffixes) {
				var resolvedName = name + suffix;
				var fullKey = WebViewerWebStrings.KeyPrefix + resolvedName;
				queriedKeys.ShouldContain(fullKey);
				resolved[resolvedName].ShouldBe($"val:{fullKey}");
			}
			foreach (var suffix in unexpectedSuffixes) {
				var resolvedName = name + suffix;
				var fullKey = WebViewerWebStrings.KeyPrefix + resolvedName;
				queriedKeys.ShouldNotContain(fullKey);
				resolved.ShouldNotContainKey(resolvedName);
			}
		}
	}

	/// <summary>
	/// 通常キーと複数形キーに重複がないことを検証します。
	/// </summary>
	[Fact]
	public void NamesAndPluralNames_DoNotOverlap() {
		WebViewerWebStrings.Names.Intersect(WebViewerWebStrings.PluralNames, StringComparer.Ordinal).ShouldBeEmpty();
	}
}