using System.Text.RegularExpressions;
using System.Xml.Linq;
using Shouldly;

namespace MediaDeck.Core.Tests.Repository;

/// <summary>
/// AGENTS.md で「一緒に更新すること」と定められているファイル同士が食い違っていないことを検証するテスト。
/// コードから参照されないファイル（リソース、マニフェスト、ワークフロー）の更新漏れを CI で検出するために使用する。
/// </summary>
public partial class RepositoryConsistencyTests {
	/// <summary>
	/// 日本語と英語のリソースファイルが同じキーを持つことを検証します。
	/// </summary>
	/// <param name="stringsDirectory">リポジトリのルートからの Strings ディレクトリのパス</param>
	[Theory]
	[InlineData("MediaDeck/Strings")]
	[InlineData("MediaDeck.MediaItemTypes.UI/Strings")]
	public void Resw_JapaneseAndEnglish_HaveSameKeys(string stringsDirectory) {
		var root = FindRepositoryRoot();
		var japaneseKeys = LoadReswKeys(Path.Combine(root, stringsDirectory, "ja", "Resources.resw"));
		var englishKeys = LoadReswKeys(Path.Combine(root, stringsDirectory, "en", "Resources.resw"));

		japaneseKeys.Except(englishKeys).ShouldBeEmpty("英語のリソースにないキー");
		englishKeys.Except(japaneseKeys).ShouldBeEmpty("日本語のリソースにないキー");
	}

	/// <summary>
	/// Directory.Build.props のバージョンと、ストア版・開発版のパッケージマニフェストのバージョンが一致することを検証します。
	/// </summary>
	[Fact]
	public void AppVersion_IsSameInBuildPropsAndPackageManifests() {
		var root = FindRepositoryRoot();
		var props = XDocument.Load(Path.Combine(root, "Directory.Build.props"));
		var version = props.Descendants("Version").Single().Value;
		var fourPartVersion = $"{version}.0";

		props.Descendants("AssemblyVersion").Single().Value.ShouldBe(fourPartVersion);
		props.Descendants("FileVersion").Single().Value.ShouldBe(fourPartVersion);
		foreach (var manifest in new[] { "Package.appxmanifest", "Package.Dev.appxmanifest" }) {
			var document = XDocument.Load(Path.Combine(root, "MediaDeck", manifest));
			var identity = document.Descendants().Single(x => x.Name.LocalName == "Identity");
			identity.Attribute("Version")!.Value.ShouldBe(fourPartVersion, $"{manifest} のバージョン");
		}
	}

	/// <summary>
	/// 2 つのリリースワークフローが同じ固定 URL の FFmpeg を取得することを検証します。
	/// </summary>
	[Fact]
	public void FfmpegUrls_AreSameAndPinnedInReleaseWorkflows() {
		var root = FindRepositoryRoot();
		var releaseUrls = LoadFfmpegUrls(Path.Combine(root, ".github", "workflows", "release.yml"));
		var storeUrls = LoadFfmpegUrls(Path.Combine(root, ".github", "workflows", "release-store.yml"));

		releaseUrls.ShouldNotBeEmpty();
		storeUrls.ShouldBe(releaseUrls);
		foreach (var url in releaseUrls) {
			url.ShouldNotContain("latest");
		}
	}

	/// <summary>
	/// 日本語リソースの言語変更ルート上の文言に英語表記が含まれ、複数行表記の整形崩れがないことを検証します。
	/// </summary>
	[Fact]
	public void Resw_JapaneseLanguageChangeRoute_IncludesEnglishGuidance() {
		var root = FindRepositoryRoot();
		var japaneseValues = LoadReswValues(Path.Combine(root, "MediaDeck/Strings", "ja", "Resources.resw"));

		var exactEnglishValues = new Dictionary<string, string>(StringComparer.Ordinal) {
			["NavMenu_MoreButtonLabel.Text"] = "Menu",
			["NavMenu_MoreButton.ToolTipService.ToolTip"] = "Menu",
			["NavMenu_MoreButton.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name"] = "Menu",
		};

		foreach (var (key, expectedValue) in exactEnglishValues) {
			japaneseValues.ShouldContainKey(key);
			japaneseValues[key].ShouldBe(expectedValue, $"{key} は英語表記のみである必要があります。");
		}

		var expectedEnglishSubstrings = new Dictionary<string, string>(StringComparer.Ordinal) {
			["NavMenu_Config.Text"] = "Settings",
			["Config_Language_Name"] = "Language",
			["Config_Language_Description"] = "Switch display language",
			["Config_Language_SystemDefault"] = "System Default",
			["LanguageConfigPage_SectionHeader.Text"] = "Display language",
			["LanguageConfigPage_SectionDescription.Text"] = "The selected language takes effect after restarting the app.",
			["LanguageConfigPage_LanguageLabel.Text"] = "Language",
			["LanguageConfigPage_RestartNotice.Message"] = "Restart the app after saving for the change to take effect.",
		};

		foreach (var (key, expectedEnglish) in expectedEnglishSubstrings) {
			japaneseValues.ShouldContainKey(key);
			japaneseValues[key].ShouldContain(expectedEnglish, Case.Sensitive, $"{key} に英語表記が含まれていません。");
		}

		var descriptionLines = japaneseValues["Config_Language_Description"].Split('\n');
		descriptionLines.Length.ShouldBeLessThanOrEqualTo(2, "Config_Language_Description は MaxLines=2 に収まる必要があります。");
		foreach (var line in descriptionLines) {
			line.ShouldBe(line.Trim(), "Config_Language_Description の各行に余分な前後空白があります。");
		}

		var multilineKeys = new[] {
			"Config_Language_Description",
			"LanguageConfigPage_SectionDescription.Text",
			"LanguageConfigPage_RestartNotice.Message",
		};
		foreach (var key in multilineKeys) {
			var lines = japaneseValues[key].Split('\n');
			lines.Length.ShouldBeGreaterThanOrEqualTo(2, $"{key} は日英を改行で分けている必要があります。");
			foreach (var line in lines) {
				line.StartsWith(' ').ShouldBeFalse($"{key} の行頭に不要なスペースがあります。");
				line.StartsWith('\t').ShouldBeFalse($"{key} の行頭に不要なタブがあります。");
			}
		}
	}

	/// <summary>
	/// LICENSE・ビルド設定・README・アプリ内の表記が、どれも GPL-3.0-only で一致していることを検証します。
	/// </summary>
	[Fact]
	public void License_IsGpl3OnlyInLicenseFilePropsReadmeAndApp() {
		var root = FindRepositoryRoot();

		var licenseText = File.ReadAllText(Path.Combine(root, "LICENSE"));
		licenseText.ShouldContain("GNU GENERAL PUBLIC LICENSE");
		licenseText.ShouldContain("Version 3, 29 June 2007");
		licenseText.ShouldNotContain("MIT License");

		var props = XDocument.Load(Path.Combine(root, "Directory.Build.props"));
		props.Descendants("PackageLicenseExpression").Single().Value.ShouldBe("GPL-3.0-only");

		var readme = File.ReadAllText(Path.Combine(root, "README.md"));
		readme.ShouldContain("License-GPLv3");
		readme.ShouldContain("[GNU General Public License v3.0](LICENSE) (GPL-3.0-only)");
		readme.ShouldContain("[GNU General Public License v3.0](LICENSE)（GPL-3.0-only）");
		readme.ShouldNotContain("[MIT License](LICENSE)");

		foreach (var language in new[] { "ja", "en" }) {
			var values = LoadReswValues(Path.Combine(root, "MediaDeck/Strings", language, "Resources.resw"));
			values.ShouldContainKey("About_License.Text");
			values["About_License.Text"].ShouldContain("GPL-3.0-only", Case.Sensitive, $"{language} のライセンス表記");
		}
	}

	private static HashSet<string> LoadReswKeys(string path) {
		return LoadReswValues(path).Keys.ToHashSet(StringComparer.Ordinal);
	}

	private static Dictionary<string, string> LoadReswValues(string path) {
		return XDocument.Load(path)
			.Root!
			.Elements("data")
			.ToDictionary(
				x => x.Attribute("name")!.Value,
				x => x.Element("value")?.Value ?? string.Empty,
				StringComparer.Ordinal);
	}

	private static List<string> LoadFfmpegUrls(string path) {
		return FfmpegUrlRegex().Matches(File.ReadAllText(path))
			.Select(x => x.Groups["url"].Value)
			.ToList();
	}

	/// <summary>
	/// テストの実行ディレクトリから親をたどり、リポジトリのルート（AGENTS.md があるディレクトリ）を探します。
	/// </summary>
	/// <returns>リポジトリのルートのパス</returns>
	private static string FindRepositoryRoot() {
		for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent) {
			if (File.Exists(Path.Combine(directory.FullName, "AGENTS.md")) && File.Exists(Path.Combine(directory.FullName, "Directory.Build.props"))) {
				return directory.FullName;
			}
		}
		throw new DirectoryNotFoundException("リポジトリのルートが見つかりません。");
	}

	[GeneratedRegex(@"ffmpeg_url:\s*(?<url>\S+)")]
	private static partial Regex FfmpegUrlRegex();
}