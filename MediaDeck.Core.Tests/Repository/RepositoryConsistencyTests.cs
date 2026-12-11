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

	private static HashSet<string> LoadReswKeys(string path) {
		return XDocument.Load(path)
			.Root!
			.Elements("data")
			.Select(x => x.Attribute("name")!.Value)
			.ToHashSet(StringComparer.Ordinal);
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