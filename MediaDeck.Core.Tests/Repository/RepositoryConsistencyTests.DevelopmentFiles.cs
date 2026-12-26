using System.Text.RegularExpressions;
using System.Xml.Linq;
using Shouldly;

namespace MediaDeck.Core.Tests.Repository;

/// <summary>
/// AI アシスタント向けの手順書や開発用の設定が、互いに、またはリポジトリの内容と食い違っていないことを検証するテスト。
/// </summary>
public partial class RepositoryConsistencyTests {
	/// <summary>
	/// 手順書（.agents/skills）ごとに、同じ名前と説明の Claude Code 用の入り口（.claude/skills）があることを検証します。
	/// 入り口がないか説明が違うと、Claude Code は手順書を使うべき場面に気付けません。
	/// </summary>
	[Fact]
	public void Skills_ClaudeEntries_MatchSharedSkills() {
		var root = FindRepositoryRoot();
		var skills = LoadSkills(Path.Combine(root, ".agents", "skills"));
		var entries = LoadSkills(Path.Combine(root, ".claude", "skills"));
		skills.ShouldNotBeEmpty();
		entries.Keys.Order(StringComparer.Ordinal).ShouldBe(skills.Keys.Order(StringComparer.Ordinal), ".agents/skills と .claude/skills の手順書が一致しません。");

		foreach (var (name, skill) in skills) {
			var header = SkillHeaderRegex().Match(skill).Value;
			header.ShouldContain($"name: {name}\n", Case.Sensitive, $".agents/skills/{name} の name がフォルダー名と一致しません。");
			SkillHeaderRegex().Match(entries[name]).Value.ShouldBe(header, $".claude/skills/{name} の冒頭（name と description）が本体と一致しません。");
			entries[name].ShouldContain($"`.agents/skills/{name}/SKILL.md`", Case.Sensitive, $".claude/skills/{name} が本体の場所を示していません。");
		}
	}

	/// <summary>
	/// 手順書がリンクしているリポジトリ内のファイルが存在することを検証します。
	/// </summary>
	[Fact]
	public void Skills_LinkedFiles_Exist() {
		var root = FindRepositoryRoot();
		var links = LoadSkills(Path.Combine(root, ".agents", "skills"))
			.SelectMany(x => SkillLinkRegex().Matches(x.Value).Select(match => (Skill: x.Key, Path: match.Groups["path"].Value)))
			.ToArray();
		links.ShouldNotBeEmpty();

		foreach (var (skill, path) in links) {
			Path.Exists(Path.Combine(root, path)).ShouldBeTrue($".agents/skills/{skill} のリンク先 {path} がありません。");
		}
	}

	/// <summary>
	/// VS Code の起動設定が、アプリの現在のターゲットフレームワークの出力先を指していることを検証します。
	/// </summary>
	[Fact]
	public void LaunchSettings_TargetFramework_MatchesApp() {
		var root = FindRepositoryRoot();
		var targetFramework = XDocument.Load(Path.Combine(root, "MediaDeck", "MediaDeck.csproj")).Descendants("TargetFramework").Single().Value;

		File.ReadAllText(Path.Combine(root, ".vscode", "launch.json")).ShouldContain($"/{targetFramework}/", Case.Sensitive);
	}

	/// <summary>
	/// 手順書を、フォルダー名をキーにして読み込みます。改行は LF に揃えます。
	/// </summary>
	/// <param name="directory">手順書のフォルダーが並ぶディレクトリ</param>
	/// <returns>フォルダー名と SKILL.md の内容</returns>
	private static Dictionary<string, string> LoadSkills(string directory) {
		return Directory.EnumerateDirectories(directory)
			.ToDictionary(
				x => Path.GetFileName(x),
				x => File.ReadAllText(Path.Combine(x, "SKILL.md")).ReplaceLineEndings("\n"),
				StringComparer.Ordinal);
	}

	[GeneratedRegex(@"\A---\n.*?\n---\n", RegexOptions.Singleline)]
	private static partial Regex SkillHeaderRegex();

	[GeneratedRegex(@"\]\(file:///(?<path>[^)#]+)")]
	private static partial Regex SkillLinkRegex();
}