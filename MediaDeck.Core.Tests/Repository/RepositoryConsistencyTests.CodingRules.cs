using System.Globalization;
using System.Text.RegularExpressions;
using Shouldly;

namespace MediaDeck.Core.Tests.Repository;

/// <summary>
/// AGENTS.md の実装上のルールのうち、コンパイラとアナライザーが検出しないものを、ソースの文字列から検証するテスト。
/// </summary>
public partial class RepositoryConsistencyTests {
	/// <summary>
	/// 検査を始めた時点（2026-12-26）で残っていた違反。直したらここからも消し、新しい違反は加えずに直すこと。
	/// </summary>
	private static readonly string[] _knownCodingRuleViolations = [
		"MediaDeck.ViewModels/FileChangeSyncViewModel.cs: AwaitOperation の指定がない SubscribeAwait",
		"MediaDeck.ViewModels/FileChangeSyncViewModel.cs: AwaitOperation の指定がない SubscribeAwait",
		"MediaDeck/Views/Resources/Styles/TabView.xaml: FontSize の直書き 12",
		"MediaDeck/Views/Resources/Styles/TabView.xaml: 4px 刻みでない余白 0,6,0,0",
		"MediaDeck/Views/Resources/Styles/TagChip.xaml: FontSize の直書き 12",
	];

	/// <summary>
	/// 非同期の購読に <c>SubscribeAwait</c> を使い、<c>AwaitOperation</c> を明示していることを検証します。
	/// </summary>
	[Fact]
	public void CodingRules_AsyncSubscriptions_UseSubscribeAwaitWithExplicitOperation() {
		var sources = LoadAppSources("*.cs");
		sources.Values.Sum(x => SubscribeAwaitRegex().Count(x)).ShouldBeGreaterThan(0, "SubscribeAwait が 1 つも見つかりません。検査の対象を確認してください。");

		ShouldHaveOnlyKnownViolations(".cs", sources.SelectMany(x => FindSubscriptionViolations(x.Value).Select(violation => $"{x.Key}: {violation}")));
	}

	/// <summary>
	/// XAML の文字サイズにトークンを使い、余白が 4px 刻み（細かい調整は 0 / 1 / 2）であることを検証します。
	/// </summary>
	[Fact]
	public void CodingRules_XamlSizes_UseTokensAndFourPixelGrid() {
		var sources = LoadAppSources("*.xaml");
		sources.Values.Sum(x => XamlSpacingRegex().Count(x)).ShouldBeGreaterThan(0, "余白の指定が 1 つも見つかりません。検査の対象を確認してください。");

		ShouldHaveOnlyKnownViolations(".xaml", sources.SelectMany(x => FindXamlSizeViolations(x.Value).Select(violation => $"{x.Key}: {violation}")));
	}

	/// <summary>
	/// 購読の検査が、違反だけを検出することを検証します。
	/// </summary>
	/// <param name="source">C# のコード</param>
	/// <param name="expectedCount">検出される違反の数</param>
	[Theory]
	[InlineData("a.SubscribeAwait(async (x, ct) => await F(x), AwaitOperation.Drop)", 0)]
	[InlineData("a.SubscribeAwait(async (x, ct) => {\n\tawait F(x);\n}, AwaitOperation.Sequential)\n.AddTo(d);", 0)]
	[InlineData("a.SubscribeAwait(async (x, ct) => await F(x)).AddTo(d);", 1)]
	[InlineData("a.SubscribeAwait(async (x, ct) => await F(x)); b.SubscribeAwait(G, AwaitOperation.Drop);", 1)]
	[InlineData("a.Subscribe(async x => await F(x));", 1)]
	[InlineData("a.Subscribe(\n\tasync x => await F(x));", 1)]
	[InlineData("a.Subscribe(x => F(x));", 0)]
	public void FindSubscriptionViolations_ReturnsOnlyViolations(string source, int expectedCount) {
		FindSubscriptionViolations(source).Count().ShouldBe(expectedCount);
	}

	/// <summary>
	/// XAML のサイズの検査が、違反だけを検出することを検証します。
	/// </summary>
	/// <param name="xaml">XAML の一部</param>
	/// <param name="expectedCount">検出される違反の数</param>
	[Theory]
	[InlineData("<TextBlock FontSize=\"{StaticResource BodyFontSize}\" Margin=\"0,4,8,-12\" />", 0)]
	[InlineData("<StackPanel Spacing=\"2\" Padding=\"1\" />", 0)]
	[InlineData("<TextBlock FontSize=\"14\" />", 1)]
	[InlineData("<Setter Property=\"FontSize\" Value=\"14\" />", 1)]
	[InlineData("<Grid RowSpacing=\"6\" ColumnSpacing=\"8\" />", 1)]
	[InlineData("<Setter Property=\"Margin\" Value=\"0,3\" />", 1)]
	[InlineData("<Setter Property=\"Padding\" Value=\"{StaticResource CardPadding}\" />", 0)]
	public void FindXamlSizeViolations_ReturnsOnlyViolations(string xaml, int expectedCount) {
		FindXamlSizeViolations(xaml).Count().ShouldBe(expectedCount);
	}

	/// <summary>
	/// 見つかった違反が、既知のものと過不足なく一致することを検証します。
	/// </summary>
	/// <param name="extension">検査したファイルの拡張子</param>
	/// <param name="violations">見つかった違反</param>
	private static void ShouldHaveOnlyKnownViolations(string extension, IEnumerable<string> violations) {
		var known = _knownCodingRuleViolations.Where(x => x.Contains($"{extension}: ", StringComparison.Ordinal)).Order(StringComparer.Ordinal);
		violations.Order(StringComparer.Ordinal).ShouldBe(
			known,
			$"AGENTS.md の「実装上のルール」に合わせて直してください。既知の違反を直した場合は、{nameof(_knownCodingRuleViolations)} からも消してください。");
	}

	/// <summary>
	/// C# のコードから、非同期の購読のルールに反する呼び出しを探します。
	/// </summary>
	/// <param name="source">C# のコード</param>
	/// <returns>違反の説明</returns>
	private static IEnumerable<string> FindSubscriptionViolations(string source) {
		foreach (Match _ in AsyncSubscribeRegex().Matches(source)) {
			yield return "async のラムダ式を渡した Subscribe";
		}
		foreach (Match match in SubscribeAwaitRegex().Matches(source)) {
			if (!GetArguments(source, match.Index + match.Length).Contains("AwaitOperation.", StringComparison.Ordinal)) {
				yield return "AwaitOperation の指定がない SubscribeAwait";
			}
		}
	}

	/// <summary>
	/// XAML から、文字サイズと余白のルールに反する値を探します。
	/// </summary>
	/// <param name="xaml">XAML</param>
	/// <returns>違反の説明</returns>
	private static IEnumerable<string> FindXamlSizeViolations(string xaml) {
		foreach (Match match in XamlFontSizeRegex().Matches(xaml)) {
			yield return $"FontSize の直書き {match.Groups["value"].Value}";
		}
		foreach (Match match in XamlSpacingRegex().Matches(xaml)) {
			var value = match.Groups["value"].Value;
			if (!value.Split([',', ' '], StringSplitOptions.RemoveEmptyEntries).All(x => IsAllowedSpacing(double.Parse(x, CultureInfo.InvariantCulture)))) {
				yield return $"4px 刻みでない余白 {value}";
			}
		}
	}

	/// <summary>
	/// 余白に使ってよい値（4 の倍数か、細かい調整の 1 / 2）かどうかを返します。
	/// </summary>
	/// <param name="value">余白の値</param>
	/// <returns>使ってよい場合は <c>true</c></returns>
	private static bool IsAllowedSpacing(double value) {
		return value % 4 == 0 || Math.Abs(value) is 1 or 2;
	}

	/// <summary>
	/// 開き括弧の直後から、対応する閉じ括弧までの文字列を返します。
	/// </summary>
	/// <param name="source">C# のコード</param>
	/// <param name="start">開き括弧の直後の位置</param>
	/// <returns>引数の文字列</returns>
	private static string GetArguments(string source, int start) {
		var depth = 1;
		for (var i = start; i < source.Length; i++) {
			depth += source[i] switch {
				'(' => 1,
				')' => -1,
				_ => 0,
			};
			if (depth == 0) {
				return source[start..i];
			}
		}
		return source[start..];
	}

	/// <summary>
	/// アプリを構成するプロジェクト（テストとサブモジュールを除く）のソースを読み込みます。
	/// </summary>
	/// <param name="searchPattern">ファイル名のパターン</param>
	/// <returns>リポジトリのルートからのパス（区切りは <c>/</c>）と内容</returns>
	private static Dictionary<string, string> LoadAppSources(string searchPattern) {
		var root = FindRepositoryRoot();
		return Directory.EnumerateDirectories(root, "MediaDeck*")
			.Where(x => !x.EndsWith(".Tests", StringComparison.Ordinal))
			.SelectMany(x => Directory.EnumerateFiles(x, searchPattern, SearchOption.AllDirectories))
			.Select(x => (Path: Path.GetRelativePath(root, x).Replace('\\', '/'), FullPath: x))
			.Where(x => !x.Path.Contains("/bin/", StringComparison.OrdinalIgnoreCase) && !x.Path.Contains("/obj/", StringComparison.OrdinalIgnoreCase))
			.ToDictionary(x => x.Path, x => File.ReadAllText(x.FullPath), StringComparer.Ordinal);
	}

	[GeneratedRegex(@"\bSubscribe\(\s*async\b")]
	private static partial Regex AsyncSubscribeRegex();

	[GeneratedRegex(@"\bSubscribeAwait\(")]
	private static partial Regex SubscribeAwaitRegex();

	[GeneratedRegex(@"(?:\bFontSize=""|Property=""FontSize""\s+Value="")(?<value>[\d.]+)""")]
	private static partial Regex XamlFontSizeRegex();

	[GeneratedRegex(@"(?:\b(?:Margin|Padding|(?:Row|Column)?Spacing)=""|Property=""(?:Margin|Padding|(?:Row|Column)?Spacing)""\s+Value="")(?<value>[-\d., ]+)""")]
	private static partial Regex XamlSpacingRegex();
}