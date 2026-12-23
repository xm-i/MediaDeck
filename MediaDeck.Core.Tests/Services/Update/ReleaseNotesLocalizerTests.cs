using System.Globalization;
using MediaDeck.Core.Services.Update;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Update;

/// <summary>
/// <see cref="ReleaseNotesLocalizer"/> の単体テストクラス
/// </summary>
public class ReleaseNotesLocalizerTests {
	private const string BilingualNotes = "### English\n#### Bug Fixes\n- Fixed a crash\n\n### 日本語\n#### 不具合修正\n- 強制終了を修正しました";

	/// <summary>
	/// 地域付きのカルチャからも CHANGELOG の言語を選び、対応していない言語では英語を選ぶことを確認します。
	/// </summary>
	/// <param name="culture">UI カルチャ名</param>
	/// <param name="expected">期待する言語</param>
	[Theory]
	[InlineData("ja-JP", "ja")]
	[InlineData("en-GB", "en")]
	[InlineData("zh-CN", "zh-Hans")]
	[InlineData("zh-TW", "zh-Hant")]
	[InlineData("zh-Hant", "zh-Hant")]
	[InlineData("de", "de")]
	[InlineData("fr-CA", "fr")]
	[InlineData("pt-BR", "pt-BR")]
	[InlineData("nl-NL", "en")]
	[InlineData("", "en")]
	public void ResolveLanguage_ReturnsChangelogLanguage(string culture, string expected) {
		ReleaseNotesLocalizer.ResolveLanguage(CultureInfo.GetCultureInfo(culture)).ShouldBe(expected);
	}

	/// <summary>
	/// 英語と日本語を併記したリリースノートから、表示言語の部分だけを取り出し、載っていない言語では英語にすることを確認します。
	/// </summary>
	/// <param name="language">表示する言語</param>
	/// <param name="expected">期待する更新内容</param>
	[Theory]
	[InlineData("en", "#### Bug Fixes\n- Fixed a crash")]
	[InlineData("ja", "#### 不具合修正\n- 強制終了を修正しました")]
	[InlineData("de", "#### Bug Fixes\n- Fixed a crash")]
	public void SelectLanguage_WhenBilingual_ReturnsOnlyOneLanguage(string language, string expected) {
		ReleaseNotesLocalizer.SelectLanguage(BilingualNotes, language).ShouldBe(expected);
		ReleaseNotesLocalizer.SelectLanguage(BilingualNotes.Replace("\n", "\r\n", StringComparison.Ordinal), language).ShouldBe(expected);
	}

	/// <summary>
	/// 言語の見出しがない以前の形式のリリースノートは、全文をそのまま返すことを確認します。
	/// </summary>
	[Fact]
	public void SelectLanguage_WhenNoLanguageHeading_ReturnsWholeNotes() {
		const string notes = "### 新機能\n- 追加しました\n\n### 改善\n- 改善しました";

		ReleaseNotesLocalizer.SelectLanguage(notes, "ja").ShouldBe(notes);
		ReleaseNotesLocalizer.SelectLanguage(notes, "en").ShouldBe(notes);
	}

	/// <summary>
	/// CHANGELOG から指定した版の節だけを取り出し、似た版や次の見出し以降を含めないことを確認します。
	/// </summary>
	[Fact]
	public void ExtractVersion_ReturnsOnlyRequestedVersion() {
		const string changelog = "# Versionsverlauf\n\n## v1.3.10\n\n### Verbesserungen\n- C\n\n## v1.3.1\n\n### Verbesserungen\n- B\n\n### Fehlerbehebungen\n- A\n\n## Ältere Versionen\n\nText";

		ReleaseNotesLocalizer.ExtractVersion(changelog, "v1.3.1").ShouldBe("### Verbesserungen\n- B\n\n### Fehlerbehebungen\n- A");
		ReleaseNotesLocalizer.ExtractVersion(changelog, "v1.3.0").ShouldBeNull();
	}
}