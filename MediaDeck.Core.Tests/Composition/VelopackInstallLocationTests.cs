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
}