using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="FileUriUtility"/> の単体テスト。
/// </summary>
public class FileUriUtilityTests {
	/// <summary>
	/// 日本語などの文字はそのまま残し、URI の区切りとして読まれる文字だけをエスケープすることを検証します。
	/// </summary>
	/// <param name="filePath">ファイルのパス。</param>
	/// <param name="expected">期待する URI。</param>
	[Theory]
	[InlineData(@"C:\thumbs\300\ab\cdef.webp", "file:///C:/thumbs/300/ab/cdef.webp")]
	[InlineData(@"D:\写真\縦長（１）.png", "file:///D:/写真/縦長（１）.png")]
	[InlineData(@"C:\Users\Zoë\😀 é.png", "file:///C:/Users/Zoë/😀%20é.png")]
	[InlineData(@"C:\images\photo #1 100%.jpg", "file:///C:/images/photo%20%231%20100%25.jpg")]
	[InlineData(@"C:\images\%E3%81%82.png", "file:///C:/images/%25E3%2581%2582.png")]
	[InlineData(@"\\server\共有\写真 1.jpg", "file://server/共有/写真%201.jpg")]
	public void ToFileUri_EscapesOnlyReservedCharacters(string filePath, string expected) {
		FileUriUtility.ToFileUri(filePath).ShouldBe(expected);
	}

	/// <summary>
	/// 作った URI から、元のファイルのパスに戻せることを検証します。
	/// </summary>
	/// <param name="filePath">ファイルのパス。</param>
	[Theory]
	[InlineData(@"D:\写真\縦長（１）.png")]
	[InlineData(@"C:\a b\#1 100% [x] {y} ^`&+;=@!'(),~.png")]
	[InlineData(@"C:\images\%E3%81%82.png")]
	[InlineData(@"\\server\共有\写真 1.jpg")]
	public void ToFileUri_CanBeConvertedBackToPath(string filePath) {
		new Uri(FileUriUtility.ToFileUri(filePath, 123)).LocalPath.ShouldBe(filePath);
	}

	/// <summary>
	/// 更新した時刻を渡すと、同じパスでも別の URI になることを検証します。
	/// </summary>
	[Fact]
	public void ToFileUri_WithRefreshTicks_AppendsQuery() {
		FileUriUtility.ToFileUri(@"C:\写真\a.webp", 123).ShouldBe("file:///C:/写真/a.webp?refresh=123");
	}
}