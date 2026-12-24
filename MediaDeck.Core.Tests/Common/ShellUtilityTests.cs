using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="ShellUtility"/> の単体テスト。
/// </summary>
public class ShellUtilityTests {
	/// <summary>
	/// <see cref="ShellUtility.CreateShowInExplorerStartInfo(string)"/> が Windows フォルダ配下の絶対パスで
	/// explorer.exe を指定し、対象ファイルを /select 引数に設定することを検証します。
	/// </summary>
	[Fact]
	public void CreateShowInExplorerStartInfo_ShouldUseAbsoluteExplorerPathAndSelectArgument() {
		var samplePath = Path.Combine("C:", "temp", "sample.jpg");
		var expectedExplorerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

		var psi = ShellUtility.CreateShowInExplorerStartInfo(samplePath);

		if (OperatingSystem.IsWindows()) {
			Path.IsPathRooted(psi.FileName).ShouldBeTrue();
		}
		psi.FileName.ShouldBe(expectedExplorerPath);
		psi.Arguments.ShouldBe($"/select,\"{samplePath}\"");
		psi.UseShellExecute.ShouldBeFalse();
	}

	/// <summary>
	/// ファイルパスが null または空文字の場合に <see cref="ShellUtility.ShowInExplorer(string)"/> が
	/// 例外を投げずに処理を終えることを検証します。
	/// </summary>
	[Fact]
	public void ShowInExplorer_WhenFilePathIsNullOrEmpty_ShouldNotThrow() {
		Should.NotThrow(() => ShellUtility.ShowInExplorer(string.Empty));
		Should.NotThrow(() => ShellUtility.ShowInExplorer(null!));
	}

	/// <summary>
	/// <see cref="ShellUtility.NormalizeFolderPathForExplorer(string?)"/> が通常パスを維持し、
	/// ドライブ文字のみのパスへ区切り文字を補完し、無効な値を <c>null</c> にすることを検証します。
	/// </summary>
	[Fact]
	public void NormalizeFolderPathForExplorer_HandlesValidDriveAndInvalidPaths() {
		var normalPath = Path.Combine("media", "photos");
		ShellUtility.NormalizeFolderPathForExplorer(normalPath).ShouldBe(normalPath);

		ShellUtility.NormalizeFolderPathForExplorer("C:").ShouldBe($"C:{Path.DirectorySeparatorChar}");
		ShellUtility.NormalizeFolderPathForExplorer("d:").ShouldBe($"d:{Path.DirectorySeparatorChar}");

		ShellUtility.NormalizeFolderPathForExplorer(null).ShouldBeNull();
		ShellUtility.NormalizeFolderPathForExplorer(string.Empty).ShouldBeNull();
		ShellUtility.NormalizeFolderPathForExplorer("   ").ShouldBeNull();
		ShellUtility.NormalizeFolderPathForExplorer("\\").ShouldBeNull();
		ShellUtility.NormalizeFolderPathForExplorer("/").ShouldBeNull();
		ShellUtility.NormalizeFolderPathForExplorer("\\\\").ShouldBeNull();
	}

	/// <summary>
	/// <see cref="ShellUtility.OpenFolderInExplorer(string?)"/> が null・空・相対パス・存在しないパスに対して
	/// 例外を投げずに <c>false</c> を返すことを検証します。
	/// </summary>
	[Fact]
	public void OpenFolderInExplorer_WhenPathIsInvalidOrMissing_ReturnsFalseWithoutThrowing() {
		var nonExistentPath = Path.Combine(Path.GetTempPath(), $"MediaDeck_NonExistent_{Guid.NewGuid():N}");
		var relativePath = Path.Combine("relative", "dir");

		ShellUtility.OpenFolderInExplorer(null).ShouldBeFalse();
		ShellUtility.OpenFolderInExplorer(string.Empty).ShouldBeFalse();
		ShellUtility.OpenFolderInExplorer(relativePath).ShouldBeFalse();
		ShellUtility.OpenFolderInExplorer(nonExistentPath).ShouldBeFalse();
	}
}