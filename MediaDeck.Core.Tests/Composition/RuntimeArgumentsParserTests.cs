using MediaDeck.Composition.Startup;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="RuntimeArgumentsParser"/> のコマンドライン引数解析を検証するテストクラスです。
/// </summary>
public sealed class RuntimeArgumentsParserTests {
	/// <summary>
	/// スラッシュ形式（/base:&lt;path&gt;）で指定されたベースディレクトリがトリム・正規化されて設定されることを検証します。
	/// </summary>
	[Fact]
	public void Parse_WithSlashColonFormat_SetsNormalizedBaseDirectory() {
		var targetPath = Path.Combine(Path.GetTempPath(), "mediadeck-slash-base");

		var options = RuntimeArgumentsParser.Parse([$"/Base:  {targetPath}  "]);

		options.BaseDirectory.ShouldBe(Path.GetFullPath(targetPath));
	}

	/// <summary>
	/// ダブルハイフン等号形式（--base=&lt;path&gt;）で指定されたベースディレクトリが正規化されて設定されることを検証します。
	/// </summary>
	[Fact]
	public void Parse_WithDoubleDashEqualsFormat_SetsNormalizedBaseDirectory() {
		var relativeSegment = Path.Combine("relative-base", "sub", "..", "final");

		var options = RuntimeArgumentsParser.Parse([$"--base={relativeSegment}"]);

		options.BaseDirectory.ShouldBe(Path.GetFullPath(relativeSegment));
	}

	/// <summary>
	/// ダブルハイフン空白区切り形式（--base &lt;path&gt;）で次の引数が消費され、ベースディレクトリが設定されることを検証します。
	/// </summary>
	[Fact]
	public void Parse_WithDoubleDashSeparateArg_ConsumesNextArgAndSetsBaseDirectory() {
		var targetPath = Path.Combine(Path.GetTempPath(), "mediadeck-separate-base");

		var options = RuntimeArgumentsParser.Parse(["--base", $"  {targetPath}  ", "--unknown=ignored"]);

		options.BaseDirectory.ShouldBe(Path.GetFullPath(targetPath));
	}

	/// <summary>
	/// 複数回ベースディレクトリが指定された場合に大文字小文字を区別せず後の指定が優先されることを検証します。
	/// </summary>
	[Fact]
	public void Parse_WhenBaseSpecifiedMultipleTimes_UsesLastValueCaseInsensitively() {
		var firstPath = Path.Combine(Path.GetTempPath(), "mediadeck-first");
		var secondPath = Path.Combine(Path.GetTempPath(), "mediadeck-second");

		var options = RuntimeArgumentsParser.Parse(["--BASE", firstPath, $"/base:{secondPath}"]);

		options.BaseDirectory.ShouldBe(Path.GetFullPath(secondPath));
	}

	/// <summary>
	/// 未知のキーや不正な形式・空値の引数ではベースディレクトリが設定されないことを検証します。
	/// </summary>
	/// <param name="args">検証対象のコマンドライン引数配列。</param>
	[Theory]
	[MemberData(nameof(GetIgnoredArgumentsCases))]
	public void Parse_WithIgnoredOrInvalidArguments_ReturnsNullBaseDirectory(string[] args) {
		var options = RuntimeArgumentsParser.Parse(args);

		options.BaseDirectory.ShouldBeNull();
	}

	/// <summary>
	/// ベースディレクトリとして解釈されない各種引数パターンを返します。
	/// </summary>
	/// <returns>テストケースの引数配列一覧。</returns>
	public static TheoryData<string[]> GetIgnoredArgumentsCases() {
		return new() {
			([]),
			(["plain-argument"]),
			(["--other=value"]),
			(["/other:value"]),
			(["/base"]),
			(["/base:"]),
			(["/base:   "]),
			(["/:value"]),
			(["--base="]),
			(["--base=   "]),
			(["--=value"]),
			(["--base"]),
			(["--base", "   "]),
			(["--", Path.GetTempPath()]),
		};
	}

	/// <summary>
	/// Velopack や Squirrel のフック引数およびその値トークンが除外され、ユーザー指定引数が順序通り保持されることを検証します。
	/// </summary>
	[Fact]
	public void FilterRestartArguments_RemovesUpdaterHookArgsAndPreservesUserArgs() {
		var baseDir = Path.Combine(Path.GetTempPath(), "mediadeck-base");
		string[] args = [
			"--veloapp-updated",
			"1.2.0",
			"--base",
			baseDir,
			"--squirrel-firstrun",
			"--veloapp-install",
			"1.0.0",
			"/custom:value",
			"--veloapp-obsolete"
		];

		var filtered = RuntimeArgumentsParser.FilterRestartArguments(args);

		filtered.ShouldBe(["--base", baseDir, "/custom:value"]);
	}

	/// <summary>
	/// 空配列やフック引数を含まない引数配列がそのまま返されることを検証します。
	/// </summary>
	[Fact]
	public void FilterRestartArguments_WithEmptyOrUserOnlyArgs_ReturnsExpectedArgs() {
		RuntimeArgumentsParser.FilterRestartArguments([]).ShouldBeEmpty();

		var dataDir = Path.Combine(Path.GetTempPath(), "mediadeck-data");
		string[] userArgs = [$"--base={dataDir}", "/flag:true"];
		RuntimeArgumentsParser.FilterRestartArguments(userArgs).ShouldBe(userArgs);
	}

	/// <summary>
	/// 空配列を渡した場合に <see cref="RuntimeArgumentsParser.FormatRestartCommandLine"/> が <c>null</c> を返すことを検証します。
	/// </summary>
	[Fact]
	public void FormatRestartCommandLine_WithEmptyArgs_ReturnsNull() {
		RuntimeArgumentsParser.FormatRestartCommandLine([]).ShouldBeNull();
	}

	/// <summary>
	/// 空白や引用符を含む引数や末尾バックスラッシュが Windows 標準コマンドライン規則で正しくエスケープ・結合されることを検証します。
	/// </summary>
	[Fact]
	public void FormatRestartCommandLine_FormatsAndEscapesArgumentsCorrectly() {
		var spacedPath = Path.Combine("dir with spaces", "sub") + @"\";
		string[] args = [
			"--base",
			spacedPath,
			@"say ""hi""",
			"",
			"/flag:true"
		];

		var commandLine = RuntimeArgumentsParser.FormatRestartCommandLine(args);

		commandLine.ShouldBe($"--base \"{spacedPath}\\\" \"say \\\"hi\\\"\" \"\" /flag:true");
	}

	/// <summary>
	/// どの形式の指定でも、ベースディレクトリが解決済みの絶対パス 1 つにまとまり、他の引数は順序通り残ることを検証します。
	/// </summary>
	/// <param name="args">起動引数の配列。</param>
	/// <param name="expectedOthers">ベースディレクトリの指定の後ろに残る引数の配列。</param>
	[Theory]
	[InlineData(new[] { "--base", "data" }, new string[0])]
	[InlineData(new[] { "--BASE=data", "/flag:true" }, new[] { "/flag:true" })]
	[InlineData(new[] { "plain", "/base:old", "--other", "value", "--base", "data" }, new[] { "plain", "--other", "value" })]
	[InlineData(new[] { "--base", "data", "--other" }, new[] { "--other" })]
	[InlineData(new[] { "--other", "--base", "--base=data" }, new[] { "--other", "--base" })]
	public void ReplaceBaseDirectory_ReplacesEveryFormatWithResolvedPath(string[] args, string[] expectedOthers) {
		var resolvedPath = Path.Combine(Path.GetTempPath(), "mediadeck resolved");

		var replaced = RuntimeArgumentsParser.ReplaceBaseDirectory(args, resolvedPath);

		replaced.ShouldBe(["--base", resolvedPath, .. expectedOthers]);
		RuntimeArgumentsParser.Parse(replaced).BaseDirectory.ShouldBe(resolvedPath);
	}
}