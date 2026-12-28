using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Localization;
using MediaDeck.Core.Services.Update;
using MediaDeck.ViewModels.Preferences.Config;
using MediaDeck.WebViewer.Localization;
using Shouldly;

namespace MediaDeck.Core.Tests.Repository;

/// <summary>
/// AGENTS.md で「一緒に更新すること」と定められているファイル同士が食い違っていないことを検証するテスト。
/// コードから参照されないファイル（リソース、マニフェスト、ワークフロー）の更新漏れを CI で検出するために使用する。
/// </summary>
public partial class RepositoryConsistencyTests {
	/// <summary>
	/// 日本語と英語のリソースファイルが同じキー（複数形は言語ごとの必須サフィックス）を持ち、
	/// 全キーのプレースホルダー一致および複数形キーの非空・改行数一致を検証します。
	/// </summary>
	/// <param name="stringsDirectory">リポジトリのルートからの Strings ディレクトリのパス</param>
	[Theory]
	[InlineData("MediaDeck/Strings")]
	[InlineData("MediaDeck.MediaItemTypes.UI/Strings")]
	public void Resw_JapaneseAndEnglish_HaveSameKeys(string stringsDirectory) {
		var root = FindRepositoryRoot();
		var pluralBaseKeys = GetPluralBaseKeys(root, stringsDirectory);
		var japaneseValues = LoadReswValues(Path.Combine(root, stringsDirectory, "ja", "Resources.resw"));
		var englishValues = LoadReswValues(Path.Combine(root, stringsDirectory, "en", "Resources.resw"));

		ValidatePluralKeys(japaneseValues, pluralBaseKeys, "ja");
		ValidateLanguageValues(japaneseValues, englishValues, pluralBaseKeys, "en", validateNonPluralEmptyAndLines: false);
	}

	/// <summary>
	/// 言語設定で選べる言語タグと、リソースフォルダの対応表。
	/// 言語を追加した場合はここにも追加する（docs/localization.md を参照）。
	/// </summary>
	private static readonly Dictionary<string, string> _languageResourceFolders = new(StringComparer.Ordinal) {
		["ja-JP"] = "ja",
		["en-US"] = "en",
		["zh-CN"] = "zh-Hans",
		["zh-TW"] = "zh-Hant",
		["ko-KR"] = "ko",
		["de-DE"] = "de",
		["es-ES"] = "es",
		["fr-FR"] = "fr",
		["pt-BR"] = "pt-BR",
		["ru-RU"] = "ru",
		["it-IT"] = "it",
	};

	/// <summary>
	/// 日本語・英語以外の翻訳リソースの (Strings ディレクトリ, 言語フォルダ) の組。
	/// </summary>
	public static TheoryData<string, string> TranslatedResourceFolders {
		get {
			var data = new TheoryData<string, string>();
			foreach (var stringsDirectory in new[] { "MediaDeck/Strings", "MediaDeck.MediaItemTypes.UI/Strings" }) {
				foreach (var folder in new[] { "zh-Hans", "zh-Hant", "ko", "de", "es", "fr", "pt-BR", "ru", "it" }) {
					data.Add(stringsDirectory, folder);
				}
			}
			return data;
		}
	}

	/// <summary>
	/// 翻訳リソースが日本語リソースと同じキー（複数形は言語ごとの必須サフィックス）を持ち、
	/// 各値のプレースホルダーと改行数が日本語リソースと一致することを検証します。
	/// </summary>
	/// <param name="stringsDirectory">リポジトリのルートからの Strings ディレクトリのパス</param>
	/// <param name="folder">言語のリソースフォルダ名</param>
	[Theory]
	[MemberData(nameof(TranslatedResourceFolders))]
	public void Resw_TranslatedLanguage_MatchesJapaneseKeysPlaceholdersAndLines(string stringsDirectory, string folder) {
		var root = FindRepositoryRoot();
		var pluralBaseKeys = GetPluralBaseKeys(root, stringsDirectory);
		var japaneseValues = LoadReswValues(Path.Combine(root, stringsDirectory, "ja", "Resources.resw"));
		var translatedValues = LoadReswValues(Path.Combine(root, stringsDirectory, folder, "Resources.resw"));

		ValidatePluralKeys(japaneseValues, pluralBaseKeys, "ja");
		ValidateLanguageValues(japaneseValues, translatedValues, pluralBaseKeys, folder);
	}

	/// <summary>
	/// <see cref="MediaDeck.Composition.Interfaces.IStringProvider.GetPluralString"/> の呼び出し元と
	/// <see cref="WebViewerWebStrings.PluralNames"/> が、すべて <c>MediaDeck/Strings</c> の複数形キー集合に存在することを検証します。
	/// </summary>
	[Fact]
	public void Resw_GetPluralStringCallSites_HaveMatchingPluralKeys() {
		var root = FindRepositoryRoot();
		var pluralBaseKeys = GetPluralBaseKeys(root, "MediaDeck/Strings");
		var japaneseValues = LoadReswValues(Path.Combine(root, "MediaDeck/Strings", "ja", "Resources.resw"));
		var referencedKeys = new HashSet<string>(StringComparer.Ordinal);

		string[] projectDirs = [
			"MediaDeck",
			"MediaDeck.Composition",
			"MediaDeck.Core",
			"MediaDeck.MediaItemTypes",
			"MediaDeck.MediaItemTypes.UI",
			"MediaDeck.Store",
			"MediaDeck.ViewModels",
			"MediaDeck.WebViewer",
		];

		foreach (var projectDir in projectDirs) {
			var fullDir = Path.Combine(root, projectDir);
			foreach (var file in Directory.EnumerateFiles(fullDir, "*.cs", SearchOption.AllDirectories)) {
				var normalized = file.Replace('\\', '/');
				if (normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase) || normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase)) {
					continue;
				}
				var content = File.ReadAllText(file);
				foreach (Match match in GetPluralStringCallRegex().Matches(content)) {
					referencedKeys.Add(match.Groups["key"].Value);
				}
				foreach (Match match in CreateMessageMultipleKeyRegex().Matches(content)) {
					referencedKeys.Add(match.Groups["key"].Value);
				}
			}
		}

		foreach (var name in WebViewerWebStrings.PluralNames) {
			referencedKeys.Add(WebViewerWebStrings.KeyPrefix + name);
		}

		referencedKeys.ShouldContain("Archive_FilesCountFormat");
		referencedKeys.ShouldContain(WebViewerWebStrings.KeyPrefix + "ResultCountFormat");

		foreach (var key in referencedKeys) {
			pluralBaseKeys.ShouldContain(key, $"複数形キー（_One 等）が定義されていない GetPluralString ベースキー: {key}");
			japaneseValues.ShouldContainKey($"{key}_Other", $"日本語リソースに {key}_Other がありません。");
			japaneseValues.ShouldNotContainKey(key, $"複数形ベースキー {key} がサフィックス無しで残っています。");
		}
	}

	/// <summary>
	/// XAML の <c>x:Uid</c> のキーが、その XAML と同じプロジェクトの <c>.resw</c> にあることを検証します。
	/// </summary>
	/// <remarks>
	/// <c>x:Uid</c> は XAML と同じプロジェクトのリソースから引かれるため、別のプロジェクトに置いたキーは使われません。
	/// 同じプロジェクトのどの <c>x:Uid</c> にも当たらない <c>Uid.プロパティ</c> 形式のキーが、別のプロジェクトの XAML の <c>x:Uid</c> と一致する場合も、置き場所の誤りとして検出します。
	/// </remarks>
	[Fact]
	public void Resw_XamlUids_HaveKeysInSameProject() {
		var root = FindRepositoryRoot();
		string[] projects = ["MediaDeck", "MediaDeck.MediaItemTypes.UI"];
		var uidsByProject = projects.ToDictionary(x => x, x => LoadXamlUids(Path.Combine(root, x)), StringComparer.Ordinal);
		uidsByProject["MediaDeck"].ShouldContain("Common_CancelButton");
		uidsByProject["MediaDeck.MediaItemTypes.UI"].ShouldContain("ExecConfig_ToolNameLabel");

		foreach (var project in projects) {
			var uidKeyBases = LoadReswValues(Path.Combine(root, project, "Strings", "ja", "Resources.resw")).Keys
				.Where(x => x.Contains('.', StringComparison.Ordinal))
				.Select(x => x[..x.IndexOf('.', StringComparison.Ordinal)])
				.ToHashSet(StringComparer.Ordinal);
			var ownUids = uidsByProject[project];
			var otherUids = projects.Where(x => x != project).SelectMany(x => uidsByProject[x]).ToHashSet(StringComparer.Ordinal);

			foreach (var uid in ownUids) {
				uidKeyBases.ShouldContain(uid, $"{project} の XAML の x:Uid=\"{uid}\" のキーが {project}/Strings にありません。");
			}
			foreach (var uidKeyBase in uidKeyBases.Where(x => !ownUids.Contains(x))) {
				otherUids.ShouldNotContain(uidKeyBase, $"{project}/Strings の {uidKeyBase}.* は別のプロジェクトの XAML の x:Uid のキーです（そのプロジェクトの Strings に置いてください）。");
			}
		}
	}

	/// <summary>
	/// XAML のダイアログの既定のボタン（<c>DefaultButton</c>）に、XAML かリソースで文言が付いていることを検証します。
	/// </summary>
	/// <remarks>
	/// 文言のないボタンは、エラーにならずに表示されないだけになる。Enter を自分で処理する入力欄（ドロップダウンなど）しかないと、確定できなくなる。
	/// </remarks>
	[Fact]
	public void Resw_ContentDialogs_HaveDefaultButtonTexts() {
		var root = FindRepositoryRoot();
		var values = LoadReswValues(Path.Combine(root, "MediaDeck", "Strings", "ja", "Resources.resw"));
		var dialogs = LoadAppSources("*.xaml")
			.Select(x => (File: x.Key, Element: XDocument.Parse(x.Value).Root!))
			.Where(x => x.Element.Name.LocalName == "ContentDialog" && x.Element.Attribute("DefaultButton") != null)
			.ToList();
		dialogs.ShouldNotBeEmpty("ダイアログが 1 つも見つかりません。検査の対象を確認してください。");

		foreach (var (file, element) in dialogs) {
			var property = $"{element.Attribute("DefaultButton")!.Value}ButtonText";
			var uid = element.Attributes().FirstOrDefault(x => x.Name.LocalName == "Uid")?.Value;
			var text = element.Attribute(property)?.Value ?? values.GetValueOrDefault($"{uid}.{property}");
			text.ShouldNotBeNullOrEmpty($"{file} の既定のボタンに文言がないため、ボタンが表示されません（{uid}.{property}）。");
		}
	}

	/// <summary>
	/// 実行方法（<see cref="ExecutionType"/>）のすべての値に、設定画面の選択肢に出す表示名があることを検証します。
	/// 表示名がないと、選択肢にリソースキーがそのまま表示されます。
	/// </summary>
	[Fact]
	public void Resw_ExecutionTypes_HaveDisplayNames() {
		var root = FindRepositoryRoot();
		var values = LoadReswValues(Path.Combine(root, "MediaDeck/Strings", "ja", "Resources.resw"));

		foreach (var executionType in Enum.GetValues<ExecutionType>()) {
			values.ShouldContainKey($"Execution_ExecutionType_{executionType}");
		}
	}

	/// <summary>
	/// 全 11 言語の <c>WebViewerWeb_LanguageTag</c> がリソースフォルダ名と一致し、
	/// <see cref="WebViewerWebStrings.Names"/> と <see cref="WebViewerWebStrings.PluralNames"/> のキーが揃っていることを検証します。
	/// </summary>
	[Fact]
	public void Resw_WebViewerLanguageTag_MatchesResourceFolder() {
		var root = FindRepositoryRoot();
		WebViewerWebStrings.Names.Intersect(WebViewerWebStrings.PluralNames, StringComparer.Ordinal).ShouldBeEmpty();

		foreach (var folder in _languageResourceFolders.Values) {
			var values = LoadReswValues(Path.Combine(root, "MediaDeck/Strings", folder, "Resources.resw"));
			values.ShouldContainKey("WebViewerWeb_LanguageTag");
			values["WebViewerWeb_LanguageTag"].ShouldBe(folder, $"{folder} の WebViewerWeb_LanguageTag");

			foreach (var name in WebViewerWebStrings.Names) {
				values.ShouldContainKey(WebViewerWebStrings.KeyPrefix + name, $"{folder} に {WebViewerWebStrings.KeyPrefix + name} がありません。");
			}

			foreach (var category in PluralRules.GetRequiredCategories(folder)) {
				var suffix = PluralRules.GetSuffix(category);
				foreach (var name in WebViewerWebStrings.PluralNames) {
					var key = WebViewerWebStrings.KeyPrefix + name + suffix;
					values.ShouldContainKey(key, $"{folder} に {key} がありません。");
				}
			}
		}
	}

	/// <summary>
	/// 翻訳リソースの言語変更ルート上の文言に、日本語リソースと同じ英語表記が残っていることを検証します。
	/// 読めない言語で起動しても言語設定にたどり着けるようにするためのもの。
	/// </summary>
	/// <param name="folder">言語のリソースフォルダ名</param>
	[Theory]
	[InlineData("zh-Hans")]
	[InlineData("zh-Hant")]
	[InlineData("ko")]
	[InlineData("de")]
	[InlineData("es")]
	[InlineData("fr")]
	[InlineData("pt-BR")]
	[InlineData("ru")]
	[InlineData("it")]
	public void Resw_TranslatedLanguageChangeRoute_KeepsEnglishGuidance(string folder) {
		var root = FindRepositoryRoot();
		var values = LoadReswValues(Path.Combine(root, "MediaDeck/Strings", folder, "Resources.resw"));

		var exactEnglishKeys = new[] {
			"NavMenu_MoreButtonLabel.Text",
			"NavMenu_MoreButton.ToolTipService.ToolTip",
			"NavMenu_MoreButton.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name",
		};
		foreach (var key in exactEnglishKeys) {
			values.ShouldContainKey(key);
			values[key].ShouldBe("Menu", $"{folder} の {key} は英語表記のみである必要があります。");
		}

		var expectedEnglishSubstrings = new Dictionary<string, string>(StringComparer.Ordinal) {
			["NavMenu_Config.Text"] = "Settings",
			["Config_Language_Name"] = "Language",
			["Config_Language_Description"] = "Switch display language",
			["Config_Language_SystemDefault"] = "System Default",
			["LanguageConfigPage_SectionHeader.Text"] = "Display language",
			["LanguageConfigPage_SectionDescription.Text"] = "The selected language takes effect after restarting the app.",
			["LanguageConfigPage_LanguageLabel.Text"] = "Language",
			["LanguageConfigPage_RestartNotice.Message"] = "Restart the app for the change to take effect.",
		};
		foreach (var (key, expectedEnglish) in expectedEnglishSubstrings) {
			values.ShouldContainKey(key);
			values[key].ShouldContain(expectedEnglish, Case.Sensitive, $"{folder} の {key} に英語表記が含まれていません。");
		}
	}

	/// <summary>
	/// 言語設定の選択肢、パッケージマニフェストの対応言語、リソースフォルダが一致していることを検証します。
	/// </summary>
	[Fact]
	public void SupportedLanguages_MatchPackageManifestsAndResourceFolders() {
		var root = FindRepositoryRoot();
		var supportedTags = LanguageConfigPageViewModel.SupportedLanguages
			.Select(x => x.Tag)
			.ToList();

		supportedTags.ShouldBeUnique();
		supportedTags.ShouldBe(_languageResourceFolders.Keys, ignoreOrder: true);
		WebViewerLanguageNegotiator.SupportedLanguageTags.ShouldBe(supportedTags, ignoreOrder: true, "Web ビューアの対応言語");

		foreach (var manifest in new[] { "Package.appxmanifest", "Package.Dev.appxmanifest" }) {
			var document = XDocument.Load(Path.Combine(root, "MediaDeck", manifest));
			var manifestLanguages = document.Descendants()
				.Where(x => x.Name.LocalName == "Resource")
				.Select(x => x.Attribute("Language")?.Value ?? string.Empty)
				.ToList();
			manifestLanguages.ShouldBe(supportedTags, ignoreOrder: true, $"{manifest} の Resources");
		}

		var expectedFolders = _languageResourceFolders.Values.ToList();
		foreach (var stringsDirectory in new[] { "MediaDeck/Strings", "MediaDeck.MediaItemTypes.UI/Strings" }) {
			var folders = Directory.GetDirectories(Path.Combine(root, stringsDirectory))
				.Select(x => Path.GetFileName(x))
				.ToList();
			folders.ShouldBe(expectedFolders, ignoreOrder: true, $"{stringsDirectory} の言語フォルダ");
		}
	}

	/// <summary>
	/// winget の登録ファイルを作るスクリプトの言語が、アプリの対応言語と一致していることを検証します。
	/// </summary>
	[Fact]
	public void SupportedLanguages_MatchWingetManifestScript() {
		var script = File.ReadAllText(Path.Combine(FindRepositoryRoot(), "tools", "build-winget-manifests.py"));

		var folders = WingetResourceFolderRegex().Matches(script)
			.ToDictionary(x => x.Groups["tag"].Value, x => x.Groups["folder"].Value, StringComparer.Ordinal);

		folders.ShouldBe(_languageResourceFolders, ignoreOrder: true);
	}

	/// <summary>
	/// 言語設定の選択肢のタグが、すべて地域まで含むことを検証します。
	/// WinUI に内蔵された文言は地域付きの言語名で用意されており、言語だけのタグでは OS の言語で表示されてしまうため。
	/// </summary>
	[Fact]
	public void SupportedLanguages_TagsIncludeRegion() {
		foreach (var language in LanguageConfigPageViewModel.SupportedLanguages) {
			CultureInfo.GetCultureInfo(language.Tag).IsNeutralCulture.ShouldBeFalse($"{language.Tag} に地域が含まれていません");
		}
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
			["LanguageConfigPage_RestartNotice.Message"] = "Restart the app for the change to take effect.",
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

		foreach (var folder in _languageResourceFolders.Values) {
			var readmePath = GetReadmePath(folder);
			var licenseLink = folder == "en" ? "LICENSE" : "../../LICENSE";
			var readme = File.ReadAllText(Path.Combine(root, readmePath));
			readme.ShouldContain("License-GPLv3", Case.Sensitive, readmePath);
			readme.ShouldContain($"[GNU General Public License v3.0]({licenseLink})", Case.Sensitive, readmePath);
			readme.ShouldContain("GPL-3.0-only", Case.Sensitive, readmePath);
			readme.ShouldNotContain($"[MIT License]({licenseLink})", Case.Sensitive, readmePath);
		}

		foreach (var language in new[] { "ja", "en" }) {
			var values = LoadReswValues(Path.Combine(root, "MediaDeck/Strings", language, "Resources.resw"));
			values.ShouldContainKey("About_License.Text");
			values["About_License.Text"].ShouldContain("GPL-3.0-only", Case.Sensitive, $"{language} のライセンス表記");
		}
	}

	/// <summary>
	/// ビルドにだけ使い、アプリに同梱しないパッケージ。
	/// </summary>
	private static readonly string[] _buildOnlyPackages = [
		"Microsoft.Windows.SDK.BuildTools",
		"Microsoft.Windows.SDK.BuildTools.MSIX",
	];

	/// <summary>
	/// アプリ本体に入るすべての NuGet パッケージ（間接的に入るものを含む）が、ライセンス情報画面の一覧（licenses.json の Packages）に載っていることを検証します。
	/// </summary>
	/// <remarks>
	/// アプリ本体の復元結果（project.assets.json）と比べるため、先にアプリ本体を復元しておく必要があります。
	/// </remarks>
	[Fact]
	public void Licenses_CoverAllPackagesOfApp() {
		var root = FindRepositoryRoot();
		var assetsPath = Path.Combine(root, "MediaDeck", "obj", "project.assets.json");
		File.Exists(assetsPath).ShouldBeTrue("アプリ本体が復元されていません。先に dotnet restore MediaDeck/MediaDeck.csproj を実行してください。");

		using var assets = JsonDocument.Parse(File.ReadAllText(assetsPath));
		var packages = assets.RootElement.GetProperty("libraries").EnumerateObject()
			.Where(x => x.Value.GetProperty("type").GetString() == "package")
			.Select(x => x.Name.Split('/')[0])
			.ToList();
		packages.ShouldContain("R3");

		using var licenses = LoadLicenses(root);
		var coveredPackages = licenses.RootElement.EnumerateArray()
			.SelectMany(x => x.GetProperty("Packages").EnumerateArray())
			.Select(x => x.GetString()!)
			.Concat(_buildOnlyPackages);

		packages.Except(coveredPackages, StringComparer.OrdinalIgnoreCase)
			.ShouldBeEmpty("ライセンスの一覧にないパッケージです。ライセンスを確認して、licenses.json と THIRD-PARTY-NOTICES.md に追加してください。");
	}

	/// <summary>
	/// ライセンス情報画面の一覧（licenses.json）と THIRD-PARTY-NOTICES.md の「アプリに同梱されるもの」の表が、同じソフトウェアを載せていることを検証します。
	/// </summary>
	[Fact]
	public void Licenses_MatchThirdPartyNotices() {
		var root = FindRepositoryRoot();
		var notices = File.ReadAllText(Path.Combine(root, "THIRD-PARTY-NOTICES.md")).ReplaceLineEndings("\n");
		var shippedSection = notices.Split("\n## ").Single(x => x.StartsWith("Shipped with the app", StringComparison.Ordinal));
		var noticeNames = shippedSection.Split('\n')
			.Where(x => x.StartsWith("| [", StringComparison.Ordinal))
			.Select(x => x[3..x.IndexOf(']', StringComparison.Ordinal)]);

		using var licenses = LoadLicenses(root);
		licenses.RootElement.EnumerateArray()
			.Select(x => x.GetProperty("LibraryName").GetString())
			.ShouldBe(noticeNames, ignoreOrder: true);
	}

	/// <summary>
	/// 同梱する FFmpeg のライセンス表記（FFmpeg-components.txt）が、リリースのワークフローで取得する FFmpeg と同じ版のものであることを検証します。
	/// </summary>
	[Fact]
	public void Licenses_FfmpegComponents_MatchReleaseWorkflow() {
		var root = FindRepositoryRoot();
		var components = File.ReadAllText(Path.Combine(root, "MediaDeck", "Licenses", "FFmpeg-components.txt"));

		foreach (var url in LoadFfmpegUrls(Path.Combine(root, ".github", "workflows", "release.yml"))) {
			var releaseTag = new Uri(url).Segments[^2].TrimEnd('/');
			components.ShouldContain($"release {releaseTag},", Case.Sensitive, "FFmpeg の版が変わっています。python tools/update-ffmpeg-notices.py で FFmpeg-components.txt を作り直してください。");
		}
	}

	/// <summary>
	/// 対応言語ごとに README があり、余分な翻訳版が残っていないことを検証します。
	/// </summary>
	[Fact]
	public void Readme_TranslatedFiles_MatchSupportedLanguages() {
		var root = FindRepositoryRoot();
		var expected = _languageResourceFolders.Values
			.Where(x => x != "en")
			.Select(x => $"README.{x}.md")
			.ToList();

		File.Exists(Path.Combine(root, "README.md")).ShouldBeTrue();
		Directory.GetFiles(Path.Combine(root, "docs", "readme"))
			.Select(x => Path.GetFileName(x))
			.ShouldBe(expected, ignoreOrder: true);
	}

	/// <summary>
	/// 各言語の README の構成（見出し・箇条書き・表・画像・コードブロック・外部リンク）が日本語版と一致し、
	/// 他のすべての言語版への切り替えリンクがあり、相対リンクの参照先が存在することを検証します。
	/// </summary>
	/// <param name="folder">言語のリソースフォルダ名</param>
	[Theory]
	[MemberData(nameof(ReadmeLanguages))]
	public void Readme_EachLanguage_MatchesJapaneseStructureAndLinks(string folder) {
		var root = FindRepositoryRoot();
		var readmePath = GetReadmePath(folder);
		var readmeFullPath = Path.Combine(root, readmePath);
		var readmeDirectory = Path.GetDirectoryName(readmeFullPath)!;
		var readme = File.ReadAllText(readmeFullPath);
		var japanese = File.ReadAllText(Path.Combine(root, GetReadmePath("ja")));

		ExtractReadmeStructure(readme).ShouldBe(ExtractReadmeStructure(japanese), $"{readmePath} の構成");

		var linkTargets = ReadmeLinkRegex().Matches(readme)
			.Select(x => x.Groups["url"].Value)
			.ToList();
		var relativeTargets = linkTargets
			.Where(x => !x.StartsWith("https://", StringComparison.Ordinal))
			.Select(x => Path.GetFullPath(Path.Combine(readmeDirectory, x.Split('#')[0])))
			.ToList();
		foreach (var target in relativeTargets) {
			File.Exists(target).ShouldBeTrue($"{readmePath} のリンク先がありません: {target}");
		}
		foreach (var other in _languageResourceFolders.Values.Where(x => x != folder)) {
			relativeTargets.ShouldContain(Path.GetFullPath(Path.Combine(root, GetReadmePath(other))), $"{readmePath} に {other} への切り替えリンクがありません。");
		}
	}

	/// <summary>
	/// README を用意する言語のリソースフォルダ名。
	/// </summary>
	public static TheoryData<string> ReadmeLanguages {
		get {
			return [.. _languageResourceFolders.Values];
		}
	}

	/// <summary>
	/// 言語ごとの README の、リポジトリのルートからのパスを返します。英語だけはルートの README.md を使います。
	/// </summary>
	/// <param name="folder">言語のリソースフォルダ名</param>
	/// <returns>README のパス</returns>
	private static string GetReadmePath(string folder) {
		return folder == "en" ? "README.md" : $"docs/readme/README.{folder}.md";
	}

	/// <summary>
	/// README から、言語に依存しない構成要素を出現順に取り出します。
	/// 英語版だけが本文を持つ開発者向けの節（最後の見出し以降）は、見出しだけを対象にします。
	/// </summary>
	/// <param name="readme">README の内容</param>
	/// <returns>構成要素の一覧</returns>
	private static List<string> ExtractReadmeStructure(string readme) {
		var result = new List<string>();
		var lines = readme.ReplaceLineEndings("\n").Split('\n');
		var lastSectionIndex = Array.FindLastIndex(lines, x => x.StartsWith("## ", StringComparison.Ordinal));
		var isInCodeBlock = false;

		foreach (var line in lines.Take(lastSectionIndex + 1)) {
			if (line.StartsWith("```", StringComparison.Ordinal)) {
				isInCodeBlock = !isInCodeBlock;
				result.Add(line);
				continue;
			}
			if (isInCodeBlock) {
				result.Add(line);
				continue;
			}
			var marker = ReadmeLineMarkerRegex().Match(line);
			if (marker.Success) {
				result.Add(marker.Value.Trim());
			}
			result.AddRange(ReadmeLinkRegex().Matches(line)
				.Select(x => x.Groups["url"].Value)
				.Where(x => x.StartsWith("https://", StringComparison.Ordinal)));
		}
		return result;
	}

	/// <summary>
	/// 11 言語の CHANGELOG を揃える最初の版。これより前の版は日本語（と一部は英語）だけに載せる。
	/// </summary>
	private static readonly Version _firstTranslatedChangelogVersion = new(1, 2, 0);

	/// <summary>
	/// 対応言語ごとに CHANGELOG があり、余分な翻訳版が残っていないこと、アプリが読む言語と一致していることを検証します。
	/// </summary>
	[Fact]
	public void Changelog_Files_MatchSupportedLanguages() {
		var root = FindRepositoryRoot();
		var expected = _languageResourceFolders.Values
			.Where(x => x != "en")
			.Select(x => $"CHANGELOG.{x}.md")
			.ToList();

		File.Exists(Path.Combine(root, "CHANGELOG.md")).ShouldBeTrue();
		Directory.GetFiles(Path.Combine(root, "docs", "changelog"))
			.Select(x => Path.GetFileName(x))
			.ShouldBe(expected, ignoreOrder: true);
		ReleaseNotesLocalizer.SupportedLanguages.ShouldBe(_languageResourceFolders.Values, ignoreOrder: true);
		foreach (var (languageTag, folder) in _languageResourceFolders) {
			ReleaseNotesLocalizer.ResolveLanguage(CultureInfo.GetCultureInfo(languageTag)).ShouldBe(folder);
		}
	}

	/// <summary>
	/// 各言語の CHANGELOG の版・見出し・箇条書きの並びが、v1.2.0 以降で日本語版と一致し、
	/// 他のすべての言語版への切り替えリンクがあり、相対リンクの参照先が存在することを検証します。
	/// </summary>
	/// <param name="folder">言語のリソースフォルダ名</param>
	[Theory]
	[MemberData(nameof(ReadmeLanguages))]
	public void Changelog_EachLanguage_MatchesJapaneseStructureAndLinks(string folder) {
		var root = FindRepositoryRoot();
		var changelogPath = ReleaseNotesLocalizer.GetChangelogPath(folder);
		var changelogFullPath = Path.Combine(root, changelogPath);
		var changelog = File.ReadAllText(changelogFullPath);
		var japanese = File.ReadAllText(Path.Combine(root, ReleaseNotesLocalizer.GetChangelogPath("ja")));

		var structure = ExtractChangelogStructure(changelog);
		structure.ShouldNotBeEmpty();
		structure.ShouldBe(ExtractChangelogStructure(japanese), $"{changelogPath} の構成");

		var linkTargets = ReadmeLinkRegex().Matches(changelog)
			.Select(x => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(changelogFullPath)!, x.Groups["url"].Value)))
			.ToList();
		foreach (var target in linkTargets) {
			File.Exists(target).ShouldBeTrue($"{changelogPath} のリンク先がありません: {target}");
		}
		foreach (var other in _languageResourceFolders.Values.Where(x => x != folder)) {
			linkTargets.ShouldContain(Path.GetFullPath(Path.Combine(root, ReleaseNotesLocalizer.GetChangelogPath(other))), $"{changelogPath} に {other} への切り替えリンクがありません。");
		}
	}

	/// <summary>
	/// アプリのバージョンの更新内容が、すべての言語の CHANGELOG に載っていることを検証します。
	/// </summary>
	/// <param name="folder">言語のリソースフォルダ名</param>
	[Theory]
	[MemberData(nameof(ReadmeLanguages))]
	public void Changelog_EachLanguage_HasNotesForCurrentAppVersion(string folder) {
		var root = FindRepositoryRoot();
		var version = XDocument.Load(Path.Combine(root, "Directory.Build.props")).Descendants("Version").First().Value;
		var changelog = File.ReadAllText(Path.Combine(root, ReleaseNotesLocalizer.GetChangelogPath(folder)));

		ReleaseNotesLocalizer.ExtractVersion(changelog, $"v{version}").ShouldNotBeNullOrWhiteSpace();
	}

	/// <summary>
	/// CHANGELOG から、11 言語を揃える版について、版の見出しと、見出し・箇条書きの記号を出現順に取り出します。
	/// </summary>
	/// <param name="changelog">CHANGELOG の内容</param>
	/// <returns>構成要素の一覧</returns>
	private static List<string> ExtractChangelogStructure(string changelog) {
		var result = new List<string>();
		var isTarget = false;
		foreach (var line in changelog.ReplaceLineEndings("\n").Split('\n')) {
			if (line.StartsWith("## ", StringComparison.Ordinal)) {
				isTarget = Version.TryParse(line[3..].Trim().TrimStart('v'), out var version) && (version >= _firstTranslatedChangelogVersion);
				if (isTarget) {
					result.Add(line.Trim());
				}
				continue;
			}
			var marker = ReadmeLineMarkerRegex().Match(line);
			if (isTarget && marker.Success) {
				result.Add(marker.Value.Trim());
			}
		}
		return result;
	}

	/// <summary>
	/// 文字列から書式プレースホルダー（{0}、{0:N0} など）の引数番号を取り出し、並べ替えて連結した文字列を返します。
	/// </summary>
	/// <remarks>
	/// 書式指定（<c>{1:D2}</c> の <c>:D2</c> など）は言語ごとの表記の慣習に合わせて変えてよいため、比較には引数番号だけを使う。
	/// </remarks>
	/// <param name="value">リソースの値</param>
	/// <returns>並べ替えたプレースホルダーを空白区切りで連結した文字列</returns>
	private static string ExtractPlaceholders(string value) {
		return string.Join(' ', PlaceholderRegex().Matches(value)
			.Select(x => $"{{{x.Groups["index"].Value}}}")
			.Order(StringComparer.Ordinal));
	}

	private static readonly string[] _allPluralSuffixes = ["_One", "_Few", "_Many", "_Other"];
	private static readonly string[] _nonOtherPluralSuffixes = ["_One", "_Few", "_Many"];

	/// <summary>
	/// 全言語のリソースファイルから、<c>_One</c> / <c>_Few</c> / <c>_Many</c> のいずれかが定義されている複数形ベースキーの集合を抽出します。
	/// <c>Feedback_Category_Other</c> のような <c>_Other</c> 単独の通常キーは除外されます。
	/// </summary>
	/// <param name="root">リポジトリルート。</param>
	/// <param name="stringsDirectory">リポジトリルートからの Strings ディレクトリのパス。</param>
	/// <returns>複数形ベースキー集合。</returns>
	private static HashSet<string> GetPluralBaseKeys(string root, string stringsDirectory) {
		var baseKeys = new HashSet<string>(StringComparer.Ordinal);
		foreach (var folder in _languageResourceFolders.Values) {
			var values = LoadReswValues(Path.Combine(root, stringsDirectory, folder, "Resources.resw"));
			foreach (var key in values.Keys) {
				foreach (var suffix in _nonOtherPluralSuffixes) {
					if (key.EndsWith(suffix, StringComparison.Ordinal)) {
						baseKeys.Add(key[..^suffix.Length]);
						break;
					}
				}
			}
		}
		return baseKeys;
	}

	/// <summary>
	/// 指定言語のリソースファイルにおいて、複数形ベースキーに対応する必須サフィックスが過不足なく定義され、サフィックス無しキーが残っていないことを検証します。
	/// </summary>
	/// <param name="values">検証対象言語のリソース辞書。</param>
	/// <param name="pluralBaseKeys">複数形ベースキー集合。</param>
	/// <param name="folder">リソースフォルダ名。</param>
	private static void ValidatePluralKeys(Dictionary<string, string> values, HashSet<string> pluralBaseKeys, string folder) {
		var requiredSuffixes = PluralRules.GetRequiredCategories(folder)
			.Select(PluralRules.GetSuffix)
			.ToHashSet(StringComparer.Ordinal);

		foreach (var baseKey in pluralBaseKeys) {
			values.ShouldNotContainKey(baseKey, $"{folder} に複数形ベースキー {baseKey} がサフィックス無しで残っています。");
			foreach (var suffix in _allPluralSuffixes) {
				var fullKey = baseKey + suffix;
				if (requiredSuffixes.Contains(suffix)) {
					values.ShouldContainKey(fullKey, $"{folder} に必須の複数形キー {fullKey} がありません。");
				} else {
					values.ShouldNotContainKey(fullKey, $"{folder} に不要な複数形キー {fullKey} が含まれています。");
				}
			}
		}
	}

	/// <summary>
	/// 指定言語のリソースが日本語リソースとキー（複数形は言語別サフィックス）・プレースホルダー・改行数で一致することを検証します。
	/// </summary>
	/// <param name="japaneseValues">日本語リソース辞書。</param>
	/// <param name="translatedValues">検証対象言語のリソース辞書。</param>
	/// <param name="pluralBaseKeys">複数形ベースキー集合。</param>
	/// <param name="folder">リソースフォルダ名。</param>
	/// <param name="validateNonPluralEmptyAndLines">非複数形キーの非空・改行数一致を検証するかどうか（英語では言語変更導線の 2 行目英語併記なし・日本語助詞に対応する空 Suffix キーが存在するため false）。</param>
	private static void ValidateLanguageValues(
		Dictionary<string, string> japaneseValues,
		Dictionary<string, string> translatedValues,
		HashSet<string> pluralBaseKeys,
		string folder,
		bool validateNonPluralEmptyAndLines = true) {
		ValidatePluralKeys(translatedValues, pluralBaseKeys, folder);

		var pluralKeySetJapanese = pluralBaseKeys.Select(x => $"{x}_Other").ToHashSet(StringComparer.Ordinal);
		var pluralKeySetTranslated = new HashSet<string>(StringComparer.Ordinal);
		var requiredSuffixes = PluralRules.GetRequiredCategories(folder).Select(PluralRules.GetSuffix).ToArray();
		foreach (var baseKey in pluralBaseKeys) {
			foreach (var suffix in requiredSuffixes) {
				pluralKeySetTranslated.Add(baseKey + suffix);
			}
		}

		var japaneseNonPluralKeys = japaneseValues.Keys.Except(pluralKeySetJapanese, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
		var translatedNonPluralKeys = translatedValues.Keys.Except(pluralKeySetTranslated, StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);

		japaneseNonPluralKeys.Except(translatedNonPluralKeys).ShouldBeEmpty($"{folder} のリソースにないキー");
		translatedNonPluralKeys.Except(japaneseNonPluralKeys).ShouldBeEmpty($"日本語のリソースにない {folder} のキー");

		foreach (var key in japaneseNonPluralKeys) {
			var japanese = japaneseValues[key];
			var translated = translatedValues[key];
			ExtractPlaceholders(translated).ShouldBe(ExtractPlaceholders(japanese), $"{folder} の {key} のプレースホルダーが日本語と一致しません。");
			if (validateNonPluralEmptyAndLines) {
				if (japanese.Length > 0) {
					translated.Trim().ShouldNotBeEmpty($"{folder} の {key} が空です。");
				}
				translated.Count(x => x == '\n').ShouldBe(japanese.Count(x => x == '\n'), $"{folder} の {key} の改行数が日本語と一致しません。");
			}
		}

		foreach (var baseKey in pluralBaseKeys) {
			var japanese = japaneseValues[$"{baseKey}_Other"];
			foreach (var suffix in requiredSuffixes) {
				var key = baseKey + suffix;
				var translated = translatedValues[key];
				if (japanese.Length > 0) {
					translated.Trim().ShouldNotBeEmpty($"{folder} の {key} が空です。");
				}
				ExtractPlaceholders(translated).ShouldBe(ExtractPlaceholders(japanese), $"{folder} の {key} のプレースホルダーが日本語の {baseKey}_Other と一致しません。");
				translated.Count(x => x == '\n').ShouldBe(japanese.Count(x => x == '\n'), $"{folder} の {key} の改行数が日本語の {baseKey}_Other と一致しません。");
			}
		}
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

	/// <summary>
	/// プロジェクトの XAML（bin / obj を除く）から <c>x:Uid</c> の値を集めます。
	/// </summary>
	/// <param name="projectDirectory">プロジェクトのディレクトリ</param>
	/// <returns><c>x:Uid</c> の値の集合</returns>
	private static HashSet<string> LoadXamlUids(string projectDirectory) {
		var result = new HashSet<string>(StringComparer.Ordinal);
		foreach (var file in Directory.EnumerateFiles(projectDirectory, "*.xaml", SearchOption.AllDirectories)) {
			var normalized = file.Replace('\\', '/');
			if (normalized.Contains("/bin/", StringComparison.OrdinalIgnoreCase) || normalized.Contains("/obj/", StringComparison.OrdinalIgnoreCase)) {
				continue;
			}
			foreach (Match match in XamlUidRegex().Matches(File.ReadAllText(file))) {
				result.Add(match.Groups["uid"].Value);
			}
		}
		return result;
	}

	private static JsonDocument LoadLicenses(string root) {
		return JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "MediaDeck.ViewModels", "Help", "licenses.json")));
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

	[GeneratedRegex(@"\{(?<index>\d+)(?:[,:][^}]*)?\}")]
	private static partial Regex PlaceholderRegex();

	[GeneratedRegex(@"^(?:#{1,6} |- |\d+\. |\|)")]
	private static partial Regex ReadmeLineMarkerRegex();

	[GeneratedRegex(@"(?:\]\(|(?:href|src)="")(?<url>[^"")]+)")]
	private static partial Regex ReadmeLinkRegex();

	[GeneratedRegex(@"x:Uid=""(?<uid>[^""]+)""")]
	private static partial Regex XamlUidRegex();

	[GeneratedRegex(@"ffmpeg_url:\s*(?<url>\S+)")]
	private static partial Regex FfmpegUrlRegex();

	[GeneratedRegex(@"GetPluralString\(\s*""(?<key>[^""]+)""")]
	private static partial Regex GetPluralStringCallRegex();

	[GeneratedRegex("""^    "(?<tag>[a-z]{2}-[A-Z]{2})": "(?<folder>[^"]+)",\r?$""", RegexOptions.Multiline)]
	private static partial Regex WingetResourceFolderRegex();

	[GeneratedRegex(@"CreateMessage\(\s*[^,]+,\s*""[^""]+""\s*,\s*""(?<key>[^""]+)""")]
	private static partial Regex CreateMessageMultipleKeyRegex();
}