using MediaDeck.Composition.Startup;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="VelopackInstallLocation"/> の配置先の扱いを検証するテストクラスです。
/// </summary>
public sealed class VelopackInstallLocationTests {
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
			Directory.Delete(root, true);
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
	/// 更新で入れ替わる実行フォルダーの中を指す保存先が、ルートフォルダーを基準にした同じ相対位置に置き換わることを検証します。
	/// </summary>
	/// <param name="relativePath">実行フォルダーから見た保存先の相対パス。</param>
	/// <param name="expectedRelativePath">ルートフォルダーから見た、置き換え後の保存先の相対パス。</param>
	[Theory]
	[InlineData("data", "data")]
	[InlineData("data/library", "data/library")]
	[InlineData("..data", "..data")]
	[InlineData(".", "")]
	public void KeepOutOfAppDirectory_WhenInsideAppDirectory_MovesUnderRoot(string relativePath, string expectedRelativePath) {
		WithVelopackRoot((root, current) => {
			var dataDirectory = Path.GetFullPath(relativePath, current);
			var expected = Path.TrimEndingDirectorySeparator(Path.GetFullPath(expectedRelativePath, root));

			VelopackInstallLocation.KeepOutOfAppDirectory(current, dataDirectory).ShouldBe(expected);
			VelopackInstallLocation.KeepOutOfAppDirectory(current + Path.DirectorySeparatorChar, dataDirectory).ShouldBe(expected);
		});
	}

	/// <summary>
	/// 実行フォルダーの外を指す保存先は、名前が似ているフォルダーを含めて変わらないことを検証します。
	/// </summary>
	/// <param name="relativePath">実行フォルダーから見た保存先の相対パス。</param>
	[Theory]
	[InlineData("..")]
	[InlineData("../data")]
	[InlineData("../current-data")]
	[InlineData("../../other")]
	public void KeepOutOfAppDirectory_WhenOutsideAppDirectory_ReturnsSamePath(string relativePath) {
		WithVelopackRoot((_, current) => {
			var dataDirectory = Path.GetFullPath(relativePath, current);

			VelopackInstallLocation.KeepOutOfAppDirectory(current, dataDirectory).ShouldBe(dataDirectory);
		});
	}

	/// <summary>
	/// 更新プログラムのない配置（開発中のビルドなど）では、実行フォルダーの中を指す保存先も変わらないことを検証します。
	/// </summary>
	[Fact]
	public void KeepOutOfAppDirectory_WithoutUpdater_ReturnsSamePath() {
		WithVelopackRoot((root, current) => {
			File.Delete(Path.Combine(root, "Update.exe"));
			var dataDirectory = Path.Combine(current, "data");

			VelopackInstallLocation.KeepOutOfAppDirectory(current, dataDirectory).ShouldBe(dataDirectory);
		});
	}

	/// <summary>
	/// Velopack と同じ配置の一時フォルダーを作り、検証後に削除します。
	/// </summary>
	/// <param name="verify">ルートフォルダーと実行フォルダーを受け取る検証処理。</param>
	private static void WithVelopackRoot(Action<string, string> verify) {
		var root = Directory.CreateTempSubdirectory("mediadeck-velopack-").FullName;
		try {
			var current = Directory.CreateDirectory(Path.Combine(root, "current")).FullName;
			File.WriteAllBytes(Path.Combine(root, "Update.exe"), []);

			verify(root, current);
		} finally {
			Directory.Delete(root, true);
		}
	}
}