using MediaDeck.Composition.Startup;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="VelopackInstallLocation"/> の配置先の扱いを検証するテストクラスです。
/// </summary>
public sealed class VelopackInstallLocationTests {
	/// <summary>
	/// 指定がないときのデータの保存先。
	/// </summary>
	private static readonly string DefaultDataDirectory = Path.Combine(Path.GetTempPath(), "mediadeck-default-data");

	/// <summary>
	/// 実行フォルダー（末尾の区切り文字の有無を問わない）の親をルートフォルダーとして返すことを検証します。
	/// </summary>
	[Fact]
	public void GetRootDirectory_ReturnsParentOfCurrentDirectory() {
		var root = Path.Combine(Path.GetTempPath(), "mediadeck-velopack-root");
		var current = Path.Combine(root, "current");

		VelopackInstallLocation.GetRootDirectory(current).ShouldBe(root);
		VelopackInstallLocation.GetRootDirectory(current + Path.DirectorySeparatorChar).ShouldBe(root);
	}

	/// <summary>
	/// 書き込めるルートフォルダーでは例外を出さず、確認用のファイルも残さないことを検証します。
	/// </summary>
	[Fact]
	public void EnsureWritable_WithWritableRoot_LeavesNoProbeFile() {
		var root = Directory.CreateTempSubdirectory("mediadeck-velopack-").FullName;
		try {
			var current = Directory.CreateDirectory(Path.Combine(root, "current")).FullName;

			Should.NotThrow(() => VelopackInstallLocation.EnsureWritable(current));

			Directory.GetFiles(root).ShouldBeEmpty();
		} finally {
			TestFiles.DeleteDirectory(root);
		}
	}

	/// <summary>
	/// ルートフォルダーが存在しないなど書き込めない場合は <see cref="UnauthorizedAccessException"/> を出すことを検証します。
	/// </summary>
	[Fact]
	public void EnsureWritable_WhenRootDoesNotExist_ThrowsUnauthorizedAccessException() {
		var missingRoot = Path.Combine(Path.GetTempPath(), $"mediadeck-missing-{Guid.NewGuid():N}");
		var current = Path.Combine(missingRoot, "current");

		Should.Throw<UnauthorizedAccessException>(() => VelopackInstallLocation.EnsureWritable(current));
	}

	/// <summary>
	/// ポータブル版で、更新で入れ替わる実行フォルダーの中を指す保存先が、ルートフォルダーを基準にした同じ相対位置に置き換わることを検証します。
	/// </summary>
	/// <param name="relativePath">実行フォルダーから見た保存先の相対パス。</param>
	/// <param name="expectedRelativePath">ルートフォルダーから見た、置き換え後の保存先の相対パス。</param>
	[Theory]
	[InlineData("data", "data")]
	[InlineData("data/library", "data/library")]
	[InlineData("..data", "..data")]
	[InlineData(".", "")]
	public void KeepOutOfAppDirectory_PortableInsideAppDirectory_MovesUnderRoot(string relativePath, string expectedRelativePath) {
		WithVelopackRoot(isPortable: true, (root, current) => {
			var dataDirectory = Path.GetFullPath(relativePath, current);
			var expected = Path.TrimEndingDirectorySeparator(Path.GetFullPath(expectedRelativePath, root));

			VelopackInstallLocation.KeepOutOfAppDirectory(current, dataDirectory, DefaultDataDirectory).ShouldBe(expected);
			VelopackInstallLocation.KeepOutOfAppDirectory(current + Path.DirectorySeparatorChar, dataDirectory, DefaultDataDirectory).ShouldBe(expected);
		});
	}

	/// <summary>
	/// インストーラー版で、上書きインストールとアンインストールで消えるルートフォルダーの中を指す保存先が、
	/// 既定の保存先を基準にした同じ相対位置に置き換わることを検証します。
	/// </summary>
	/// <param name="relativePath">実行フォルダーから見た保存先の相対パス。</param>
	/// <param name="expectedRelativePath">既定の保存先から見た、置き換え後の保存先の相対パス。</param>
	[Theory]
	[InlineData("data", "data")]
	[InlineData("data/library", "data/library")]
	[InlineData(".", "")]
	[InlineData("../data", "data")]
	[InlineData("../current-data", "current-data")]
	[InlineData("..", "")]
	public void KeepOutOfAppDirectory_InstalledInsideRoot_MovesUnderDefaultDataDirectory(string relativePath, string expectedRelativePath) {
		WithVelopackRoot(isPortable: false, (_, current) => {
			var dataDirectory = Path.GetFullPath(relativePath, current);
			var expected = Path.TrimEndingDirectorySeparator(Path.GetFullPath(expectedRelativePath, DefaultDataDirectory));

			VelopackInstallLocation.KeepOutOfAppDirectory(current, dataDirectory, DefaultDataDirectory).ShouldBe(expected);
			VelopackInstallLocation.KeepOutOfAppDirectory(current + Path.DirectorySeparatorChar, dataDirectory, DefaultDataDirectory).ShouldBe(expected);
		});
	}

	/// <summary>
	/// インストーラー版でも、ルートフォルダーの外を指す保存先は、名前が似ているフォルダーを含めて変わらないことを検証します。
	/// </summary>
	[Fact]
	public void KeepOutOfAppDirectory_InstalledOutsideRoot_ReturnsSamePath() {
		WithVelopackRoot(isPortable: false, (root, current) => {
			foreach (var dataDirectory in new[] { $"{root}-data", Path.GetFullPath("../other", root) }) {
				VelopackInstallLocation.KeepOutOfAppDirectory(current, dataDirectory, DefaultDataDirectory).ShouldBe(dataDirectory);
			}
		});
	}

	/// <summary>
	/// ポータブル版で、実行フォルダーの外を指す保存先は、名前が似ているフォルダーを含めて変わらないことを検証します。
	/// </summary>
	/// <param name="relativePath">実行フォルダーから見た保存先の相対パス。</param>
	[Theory]
	[InlineData("..")]
	[InlineData("../data")]
	[InlineData("../current-data")]
	[InlineData("../../other")]
	public void KeepOutOfAppDirectory_PortableOutsideAppDirectory_ReturnsSamePath(string relativePath) {
		WithVelopackRoot(isPortable: true, (_, current) => {
			var dataDirectory = Path.GetFullPath(relativePath, current);

			VelopackInstallLocation.KeepOutOfAppDirectory(current, dataDirectory, DefaultDataDirectory).ShouldBe(dataDirectory);
		});
	}

	/// <summary>
	/// 更新プログラムのない配置（開発中のビルドなど）では、実行フォルダーの中を指す保存先も変わらないことを検証します。
	/// </summary>
	[Fact]
	public void KeepOutOfAppDirectory_WithoutUpdater_ReturnsSamePath() {
		WithVelopackRoot(isPortable: false, (root, current) => {
			TestFiles.Delete(Path.Combine(root, "Update.exe"));
			var dataDirectory = Path.Combine(current, "data");

			VelopackInstallLocation.KeepOutOfAppDirectory(current, dataDirectory, DefaultDataDirectory).ShouldBe(dataDirectory);
		});
	}

	/// <summary>
	/// Velopack と同じ配置の一時フォルダーを作り、検証後に削除します。
	/// </summary>
	/// <param name="isPortable">ポータブル版の配置にする場合は <c>true</c>、インストーラー版の配置にする場合は <c>false</c>。</param>
	/// <param name="verify">ルートフォルダーと実行フォルダーを受け取る検証処理。</param>
	private static void WithVelopackRoot(bool isPortable, Action<string, string> verify) {
		var root = Directory.CreateTempSubdirectory("mediadeck-velopack-").FullName;
		try {
			var current = Directory.CreateDirectory(Path.Combine(root, "current")).FullName;
			File.WriteAllBytes(Path.Combine(root, "Update.exe"), []);
			if (isPortable) {
				File.WriteAllBytes(Path.Combine(root, ".portable"), []);
			}

			verify(root, current);
		} finally {
			TestFiles.DeleteDirectory(root);
		}
	}
}