using System.Xml.Linq;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Localization;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition.Localization;

/// <summary>
/// <see cref="PluralRules"/> および実リソースファイルを用いた複数形解決の単体テスト。
/// </summary>
public sealed class PluralRulesTests {
	/// <summary>
	/// 各対応言語における代表件数の複数形カテゴリ選択を検証します。
	/// </summary>
	/// <param name="languageTag">言語タグ。</param>
	/// <param name="count">件数。</param>
	/// <param name="expected">期待するカテゴリ。</param>
	[Theory]
	// 日本語・中国語・韓国語は常に Other
	[InlineData("ja", 0, PluralCategory.Other)]
	[InlineData("ja-JP", 1, PluralCategory.Other)]
	[InlineData("ja-JP", 2, PluralCategory.Other)]
	[InlineData("ja-JP", 5, PluralCategory.Other)]
	[InlineData("zh-Hans", 1, PluralCategory.Other)]
	[InlineData("zh-CN", 2, PluralCategory.Other)]
	[InlineData("zh-Hant", 1, PluralCategory.Other)]
	[InlineData("zh-TW", 2, PluralCategory.Other)]
	[InlineData("ko", 0, PluralCategory.Other)]
	[InlineData("ko-KR", 1, PluralCategory.Other)]
	[InlineData("ko-KR", 5, PluralCategory.Other)]
	// 英語・ドイツ語・スペイン語・イタリア語は 1 のみ One
	[InlineData("en", 0, PluralCategory.Other)]
	[InlineData("en-US", 1, PluralCategory.One)]
	[InlineData("en-US", 2, PluralCategory.Other)]
	[InlineData("en-US", -1, PluralCategory.One)]
	[InlineData("de-DE", 0, PluralCategory.Other)]
	[InlineData("de-DE", 1, PluralCategory.One)]
	[InlineData("de-DE", 2, PluralCategory.Other)]
	[InlineData("es-ES", 0, PluralCategory.Other)]
	[InlineData("es-ES", 1, PluralCategory.One)]
	[InlineData("es-ES", 2, PluralCategory.Other)]
	[InlineData("it-IT", 0, PluralCategory.Other)]
	[InlineData("it-IT", 1, PluralCategory.One)]
	[InlineData("it-IT", 2, PluralCategory.Other)]
	// フランス語・ポルトガル語は 0 と 1 が One
	[InlineData("fr", 0, PluralCategory.One)]
	[InlineData("fr-FR", 1, PluralCategory.One)]
	[InlineData("fr-FR", 2, PluralCategory.Other)]
	[InlineData("pt-BR", 0, PluralCategory.One)]
	[InlineData("pt-BR", 1, PluralCategory.One)]
	[InlineData("pt-BR", 2, PluralCategory.Other)]
	[InlineData("pt_BR", 0, PluralCategory.One)]
	// 複数タグ指定・大文字小文字揺れ・未知タグ・空文字
	[InlineData("ru-RU;en-US", 2, PluralCategory.Few)]
	[InlineData("FR-fr,en-US", 0, PluralCategory.One)]
	[InlineData("sv-SE", 1, PluralCategory.One)]
	[InlineData("sv-SE", 2, PluralCategory.Other)]
	[InlineData("", 1, PluralCategory.One)]
	[InlineData("", 2, PluralCategory.Other)]
	[InlineData(null, 1, PluralCategory.One)]
	public void SelectCategory_ReturnsExpectedCategory(string? languageTag, long count, PluralCategory expected) {
		PluralRules.SelectCategory(languageTag, count).ShouldBe(expected);
	}

	/// <summary>
	/// ロシア語の境界値（11-14、21-24、100 番台、負数、最小・最大値）のカテゴリ選択を検証します。
	/// </summary>
	/// <param name="count">件数。</param>
	/// <param name="expected">期待するカテゴリ。</param>
	[Theory]
	[InlineData(0, PluralCategory.Many)]
	[InlineData(1, PluralCategory.One)]
	[InlineData(2, PluralCategory.Few)]
	[InlineData(3, PluralCategory.Few)]
	[InlineData(4, PluralCategory.Few)]
	[InlineData(5, PluralCategory.Many)]
	[InlineData(10, PluralCategory.Many)]
	[InlineData(11, PluralCategory.Many)]
	[InlineData(12, PluralCategory.Many)]
	[InlineData(13, PluralCategory.Many)]
	[InlineData(14, PluralCategory.Many)]
	[InlineData(15, PluralCategory.Many)]
	[InlineData(20, PluralCategory.Many)]
	[InlineData(21, PluralCategory.One)]
	[InlineData(22, PluralCategory.Few)]
	[InlineData(24, PluralCategory.Few)]
	[InlineData(25, PluralCategory.Many)]
	[InlineData(100, PluralCategory.Many)]
	[InlineData(101, PluralCategory.One)]
	[InlineData(102, PluralCategory.Few)]
	[InlineData(111, PluralCategory.Many)]
	[InlineData(112, PluralCategory.Many)]
	[InlineData(114, PluralCategory.Many)]
	[InlineData(121, PluralCategory.One)]
	[InlineData(-1, PluralCategory.One)]
	[InlineData(-2, PluralCategory.Few)]
	[InlineData(-5, PluralCategory.Many)]
	[InlineData(long.MinValue, PluralCategory.Many)] // abs 末尾が 08
	[InlineData(long.MaxValue, PluralCategory.Many)] // abs 末尾が 07
	public void SelectCategory_RussianBoundaries_ReturnsExpectedCategory(long count, PluralCategory expected) {
		PluralRules.SelectCategory("ru-RU", count).ShouldBe(expected);
	}

	/// <summary>
	/// 各言語でリソースファイルに定義すべき必須カテゴリ一覧を検証します。
	/// </summary>
	[Fact]
	public void GetRequiredCategories_ReturnsExpectedCategoriesPerLanguage() {
		PluralRules.GetRequiredCategories("ja").ShouldBe([PluralCategory.Other]);
		PluralRules.GetRequiredCategories("zh-Hans").ShouldBe([PluralCategory.Other]);
		PluralRules.GetRequiredCategories("zh-Hant").ShouldBe([PluralCategory.Other]);
		PluralRules.GetRequiredCategories("ko").ShouldBe([PluralCategory.Other]);
		PluralRules.GetRequiredCategories("en-US").ShouldBe([PluralCategory.One, PluralCategory.Other]);
		PluralRules.GetRequiredCategories("de-DE").ShouldBe([PluralCategory.One, PluralCategory.Other]);
		PluralRules.GetRequiredCategories("es-ES").ShouldBe([PluralCategory.One, PluralCategory.Other]);
		PluralRules.GetRequiredCategories("fr-FR").ShouldBe([PluralCategory.One, PluralCategory.Other]);
		PluralRules.GetRequiredCategories("pt-BR").ShouldBe([PluralCategory.One, PluralCategory.Other]);
		PluralRules.GetRequiredCategories("it-IT").ShouldBe([PluralCategory.One, PluralCategory.Other]);
		PluralRules.GetRequiredCategories("ru-RU").ShouldBe([PluralCategory.One, PluralCategory.Few, PluralCategory.Many, PluralCategory.Other]);
		PluralRules.GetRequiredCategories("unknown").ShouldBe([PluralCategory.Other]);
	}

	/// <summary>
	/// 候補キー一覧の優先順位を検証します。
	/// </summary>
	[Fact]
	public void GetCandidateKeys_ReturnsPriorityOrder() {
		PluralRules.GetCandidateKeys("Sample", "ru", 2).ShouldBe(["Sample_Few", "Sample_Other", "Sample"]);
		PluralRules.GetCandidateKeys("Sample", "en", 1).ShouldBe(["Sample_One", "Sample_Other", "Sample"]);
		PluralRules.GetCandidateKeys("Sample", "en", 2).ShouldBe(["Sample_Other", "Sample"]);
		PluralRules.GetCandidateKeys("Sample", "ja", 1).ShouldBe(["Sample_Other", "Sample"]);
	}

	/// <summary>
	/// <see cref="PluralRules.FormatPlural"/> のフォールバック、引数省略、複数引数、不正書式、空キーを検証します。
	/// </summary>
	[Fact]
	public void FormatPlural_HandlesFallbacksAndEdgeCases() {
		var dict = new Dictionary<string, string>(StringComparer.Ordinal) {
			["Items_One"] = "{0} item",
			["Items_Other"] = "{0} items",
			["FallbackOnly_Other"] = "other:{0}",
			["BaseOnly"] = "base:{0}",
			["Broken_Other"] = "{0",
			["Multi_One"] = "{0} and {1} tab",
			["Multi_Other"] = "{0} and {1} tabs",
		};
		string? Lookup(string key) {
			return dict.TryGetValue(key, out var value) ? value : null;
		}

		PluralRules.FormatPlural(string.Empty, "en", 1, Lookup).ShouldBe(string.Empty);
		PluralRules.FormatPlural("Items", "en", 1, Lookup).ShouldBe("1 item");
		PluralRules.FormatPlural("Items", "en", 3, Lookup).ShouldBe("3 items");
		PluralRules.FormatPlural("FallbackOnly", "en", 1, Lookup).ShouldBe("other:1");
		PluralRules.FormatPlural("BaseOnly", "en", 1, Lookup).ShouldBe("base:1");
		PluralRules.FormatPlural("Missing", "en", 1, Lookup).ShouldBe("Missing");
		PluralRules.FormatPlural("Broken", "en", 2, Lookup).ShouldBe("{0");
		PluralRules.FormatPlural("Multi", "en", 1, Lookup, "Tab A", 1).ShouldBe("Tab A and 1 tab");
		PluralRules.FormatPlural("Multi", "en", 4, Lookup, "Tab A", 4).ShouldBe("Tab A and 4 tabs");
	}

	/// <summary>
	/// 実際の <c>MediaDeck/Strings</c> のリソースファイルを用いて、主要言語の件数表記が複数形規則通りに解決されることを検証します。
	/// </summary>
	[Theory]
	[InlineData("en", "Archive_FilesCountFormat", 1, "1 file")]
	[InlineData("en", "Archive_FilesCountFormat", 2, "2 files")]
	[InlineData("en", "Pdf_PagesCountFormat", 1, "1 page")]
	[InlineData("en", "Pdf_PagesCountFormat", 0, "0 pages")]
	[InlineData("en", "StatusBar_ItemCountFormat", 1, "1 item")]
	[InlineData("en", "StatusBar_ItemCountFormat", 5, "5 items")]
	[InlineData("de", "Archive_FilesCountFormat", 1, "1 Datei")]
	[InlineData("de", "Archive_FilesCountFormat", 2, "2 Dateien")]
	[InlineData("fr", "Archive_FilesCountFormat", 0, "0 fichier")]
	[InlineData("fr", "Archive_FilesCountFormat", 1, "1 fichier")]
	[InlineData("fr", "Archive_FilesCountFormat", 2, "2 fichiers")]
	[InlineData("pt-BR", "Archive_FilesCountFormat", 0, "0 arquivo")]
	[InlineData("pt-BR", "Archive_FilesCountFormat", 1, "1 arquivo")]
	[InlineData("pt-BR", "Archive_FilesCountFormat", 2, "2 arquivos")]
	[InlineData("ru", "Archive_FilesCountFormat", 1, "1 файл")]
	[InlineData("ru", "Archive_FilesCountFormat", 2, "2 файла")]
	[InlineData("ru", "Archive_FilesCountFormat", 5, "5 файлов")]
	[InlineData("ru", "Archive_FilesCountFormat", 21, "21 файл")]
	[InlineData("ja", "Archive_FilesCountFormat", 1, "1 個のファイル")]
	[InlineData("ja", "Archive_FilesCountFormat", 5, "5 個のファイル")]
	public void ActualResw_FormatsPluralStringsAsExpected(string folder, string baseKey, long count, string expected) {
		var provider = new ReswStringProvider(folder);

		provider.GetPluralString(baseKey, count).ShouldBe(expected);
	}

	/// <summary>
	/// 実際の <c>MediaDeck/Strings</c> の <c>TabViewModel_OtherTabsFormat</c> で複数引数フォーマットが期待通りになることを検証します。
	/// </summary>
	[Theory]
	[InlineData("en", 1, "Main and 1 other tab")]
	[InlineData("en", 3, "Main and 3 other tabs")]
	[InlineData("ru", 1, "Main и еще 1 вкладка")]
	[InlineData("ru", 2, "Main и еще 2 вкладки")]
	[InlineData("ru", 5, "Main и еще 5 вкладок")]
	[InlineData("ja", 1, "Main、他 1 個のタブ")]
	public void ActualResw_TabViewModelOtherTabsFormat_FormatsAsExpected(string folder, long otherCount, string expected) {
		var provider = new ReswStringProvider(folder);

		provider.GetPluralString("TabViewModel_OtherTabsFormat", otherCount, "Main", otherCount).ShouldBe(expected);
	}

	/// <summary>
	/// 実際の .resw ファイルを読み込むテスト用 <see cref="IStringProvider"/>。
	/// </summary>
	private sealed class ReswStringProvider : IStringProvider {
		private readonly string _languageTag;
		private readonly Dictionary<string, string> _values;

		public ReswStringProvider(string folder) {
			var root = FindRepositoryRoot();
			var path = Path.Combine(root, "MediaDeck", "Strings", folder, "Resources.resw");
			this._values = XDocument.Load(path)
				.Root!
				.Elements("data")
				.ToDictionary(
					x => x.Attribute("name")!.Value,
					x => x.Element("value")?.Value ?? string.Empty,
					StringComparer.Ordinal);
			this._languageTag = this._values.TryGetValue("WebViewerWeb_LanguageTag", out var tag) ? tag : folder;
		}

		public string GetString(string key) {
			return this._values.TryGetValue(key, out var value) ? value : key;
		}

		public string GetString(string key, params object?[] args) {
			return string.Format(this.GetString(key), args);
		}

		public string GetPluralString(string baseKey, long count, params object?[] args) {
			return PluralRules.FormatPlural(
				baseKey,
				this._languageTag,
				count,
				key => this._values.TryGetValue(key, out var value) ? value : null,
				args);
		}

		private static string FindRepositoryRoot() {
			for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent) {
				if (File.Exists(Path.Combine(directory.FullName, "AGENTS.md")) && File.Exists(Path.Combine(directory.FullName, "Directory.Build.props"))) {
					return directory.FullName;
				}
			}
			throw new DirectoryNotFoundException("リポジトリのルートが見つかりません。");
		}
	}
}