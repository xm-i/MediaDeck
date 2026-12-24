using MediaDeck.Core.Services.Logging;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Logging;

/// <summary>
/// <see cref="UserInformationMasker"/> の単体テスト
/// </summary>
public sealed class UserInformationMaskerTests {
	/// <summary>
	/// ユーザープロファイルのパスが大文字小文字を区別せずに置き換えられ、別の場所の Users 配下のユーザー名も伏せられることを検証します。
	/// </summary>
	[Fact]
	public void Mask_ReplacesProfilePathAndOtherUsersFolders() {
		var text = @"C:\Users\Taro\Pictures\a.jpg と c:\users\taro\b.png と D:\Users\Hanako\c.mp4";

		var masked = UserInformationMasker.Mask(text, @"C:\Users\Taro\");

		masked.ShouldBe(@"%USERPROFILE%\Pictures\a.jpg と %USERPROFILE%\b.png と D:\Users\***\c.mp4");
	}

	/// <summary>
	/// プロファイルのパスが空や区切り文字だけの場合でも例外にならず、Users 配下だけが伏せられることを検証します。
	/// </summary>
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("/")]
	[InlineData(@"\")]
	public void Mask_WithEmptyProfilePath_MasksOnlyUsersFolders(string? profilePath) {
		var masked = UserInformationMasker.Mask("/Users/taro/a.jpg", profilePath);

		masked.ShouldBe("/Users/***/a.jpg");
	}

	/// <summary>
	/// 空文字列はそのまま返されることを検証します。
	/// </summary>
	[Fact]
	public void Mask_WithEmptyText_ReturnsAsIs() {
		UserInformationMasker.Mask(string.Empty, @"C:\Users\Taro").ShouldBe(string.Empty);
	}
}