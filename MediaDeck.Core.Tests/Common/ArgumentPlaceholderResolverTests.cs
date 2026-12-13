using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="ArgumentPlaceholderResolver"/> の単体テスト。
/// </summary>
public class ArgumentPlaceholderResolverTests {
	private static readonly string _directory = Path.Combine(Path.GetTempPath(), "media dir");
	private static readonly string _filePath = Path.Combine(_directory, "my photo.jpg");

	/// <summary>
	/// テンプレートが空の場合は、引用符で囲んだフルパスだけを返すことを検証します。
	/// </summary>
	[Fact]
	public void Resolve_EmptyTemplate_ReturnsQuotedPath() {
		ArgumentPlaceholderResolver.Resolve(string.Empty, _filePath).ShouldBe($"\"{_filePath}\"");
	}

	/// <summary>
	/// 各プレースホルダーが置き換えられ、空白を含む値が引用符で囲まれることを検証します。
	/// </summary>
	[Fact]
	public void Resolve_AllPlaceholders_ReplacesAndQuotesValuesWithSpaces() {
		var result = ArgumentPlaceholderResolver.Resolve("--fullscreen {path} --dir {dir} --name {name} --title {namenoext} --ext {ext}", _filePath);

		result.ShouldBe($"--fullscreen \"{_filePath}\" --dir \"{_directory}\" --name \"my photo.jpg\" --title \"my photo\" --ext .jpg");
	}

	/// <summary>
	/// テンプレート側で引用符に囲まれたプレースホルダーには、引用符を二重に付けないことを検証します。
	/// </summary>
	[Fact]
	public void Resolve_PlaceholderAlreadyQuotedInTemplate_DoesNotDoubleQuote() {
		ArgumentPlaceholderResolver.Resolve("\"{path}\" \"{name}\"", _filePath).ShouldBe($"\"{_filePath}\" \"my photo.jpg\"");
	}

	/// <summary>
	/// ファイル名にプレースホルダーと同じ文字列が含まれていても、再度置き換えられないことを検証します。
	/// </summary>
	[Fact]
	public void Resolve_FileNameContainsPlaceholderText_IsNotReplacedAgain() {
		var filePath = Path.Combine(_directory, "{dir}.png");

		ArgumentPlaceholderResolver.Resolve("{name}", filePath).ShouldBe("{dir}.png");
	}

	/// <summary>
	/// 引用符で囲むとき、末尾のバックスラッシュ（ドライブ直下のディレクトリなど）が閉じ引用符をエスケープしないように二重化されることを検証します。
	/// </summary>
	[Theory]
	[InlineData(@"C:\", @"""C:\\""")]
	[InlineData(@"C:\media", @"""C:\media""")]
	[InlineData(@"a\""b", @"""a\\\""b""")]
	public void Quote_EscapesTrailingBackslashesAndQuotes(string value, string expected) {
		ArgumentPlaceholderResolver.Quote(value).ShouldBe(expected);
	}
}