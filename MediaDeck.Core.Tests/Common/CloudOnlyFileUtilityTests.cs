using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="CloudOnlyFileUtility"/> の単体テスト。
/// </summary>
public sealed class CloudOnlyFileUtilityTests {
	/// <summary>
	/// 中身を読むとダウンロードが始まる属性のあるファイルだけを、クラウドにしかないと判定することを検証します。
	/// </summary>
	/// <param name="attributes">ファイルの属性。</param>
	/// <param name="expected">期待される判定。</param>
	[Theory]
	// OneDrive の「オンラインのみ」
	[InlineData(0x00400000 | (int)(FileAttributes.Archive | FileAttributes.Offline | FileAttributes.SparseFile | FileAttributes.ReparsePoint), true)]
	// 開いただけでダウンロードされるもの
	[InlineData(0x00040000, true)]
	// OneDrive の「このデバイスで利用可能」
	[InlineData((int)(FileAttributes.Archive | FileAttributes.ReparsePoint), false)]
	// OneDrive の「常にこのデバイスに保持する」
	[InlineData(0x00080000 | (int)FileAttributes.Archive, false)]
	// クラウド以外のしくみでも付く属性
	[InlineData((int)FileAttributes.Offline, false)]
	[InlineData((int)FileAttributes.Normal, false)]
	// 中の一覧をまだ読んでいないフォルダー
	[InlineData(0x00400000 | (int)FileAttributes.Directory, false)]
	public void IsCloudOnly_UsesRecallAttributes(int attributes, bool expected) {
		CloudOnlyFileUtility.IsCloudOnly((FileAttributes)attributes).ShouldBe(expected);
	}

	/// <summary>
	/// PC にあるファイルと、ないファイル、フォルダーを、クラウドにしかないとは判定しないことを検証します。
	/// </summary>
	[Fact]
	public void IsCloudOnly_ForLocalOrMissingPath_ReturnsFalse() {
		var directory = Directory.CreateTempSubdirectory("MediaDeck_CloudOnly_").FullName;
		try {
			var file = Path.Combine(directory, "local.jpg");
			File.WriteAllText(file, "local");

			CloudOnlyFileUtility.IsCloudOnly(file).ShouldBeFalse();
			CloudOnlyFileUtility.IsCloudOnly(Path.Combine(directory, "missing.jpg")).ShouldBeFalse();
			CloudOnlyFileUtility.IsCloudOnly(directory).ShouldBeFalse();
			CloudOnlyFileUtility.IsCloudOnly(string.Empty).ShouldBeFalse();
		} finally {
			TestFiles.DeleteDirectory(directory);
		}
	}

	/// <summary>
	/// ダウンロードは、中身の変わらないままファイルを最後まで読み、なくなったファイルでは例外になることを検証します。
	/// </summary>
	[Fact]
	public async Task DownloadAsync_ReadsWholeFile() {
		var directory = Directory.CreateTempSubdirectory("MediaDeck_CloudOnly_").FullName;
		try {
			var file = Path.Combine(directory, "large.bin");
			var content = new byte[(1024 * 1024) + 1];
			await File.WriteAllBytesAsync(file, content);

			await CloudOnlyFileUtility.DownloadAsync(file);

			(await File.ReadAllBytesAsync(file)).ShouldBe(content);
			await Should.ThrowAsync<FileNotFoundException>(() => CloudOnlyFileUtility.DownloadAsync(Path.Combine(directory, "missing.bin")));
		} finally {
			TestFiles.DeleteDirectory(directory);
		}
	}
}