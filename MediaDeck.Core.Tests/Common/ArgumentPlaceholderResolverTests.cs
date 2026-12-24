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

	/// <summary>
	/// 開始位置のプレースホルダーが、言語設定によらない書式の秒数・ミリ秒数・時刻に置き換えられることを検証します。
	/// </summary>
	[Fact]
	public void Resolve_StartTimePlaceholders_ReplacesWithInvariantFormats() {
		var previous = System.Globalization.CultureInfo.CurrentCulture;
		try {
			// 小数点がカンマの言語でも秒数はドットになること
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
			var result = ArgumentPlaceholderResolver.Resolve("--start={seconds} --ms {ms} --time {time} {path}", _filePath, TimeSpan.FromMilliseconds(3_723_500));

			result.ShouldBe($"--start=3723.5 --ms 3723500 --time 01:02:03.500 \"{_filePath}\"");
		} finally {
			System.Globalization.CultureInfo.CurrentCulture = previous;
		}
	}

	/// <summary>
	/// 開始位置が負の値の場合は 0 に、1 ミリ秒未満は丸めて、24 時間を超える時刻は時の桁で表すことを検証します。
	/// </summary>
	/// <param name="ticks">開始位置（Ticks）。</param>
	/// <param name="expected">期待する起動引数。</param>
	[Theory]
	[InlineData(0L, "0 0 00:00:00.000")]
	[InlineData(-10_000_000L, "0 0 00:00:00.000")]
	[InlineData(12_345_678L, "1.235 1235 00:00:01.235")]
	[InlineData(900_000_000_000L, "90000 90000000 25:00:00.000")]
	public void Resolve_StartTimeEdgeCases_FormatsAsExpected(long ticks, string expected) {
		ArgumentPlaceholderResolver.Resolve("{seconds} {ms} {time}", _filePath, TimeSpan.FromTicks(ticks)).ShouldBe(expected);
	}

	/// <summary>
	/// 開始位置を指定しない呼び出しでは、開始位置のプレースホルダーを置き換えずに残し、それ以外は置き換えることを検証します。
	/// </summary>
	[Fact]
	public void Resolve_WithoutStartTime_LeavesStartTimePlaceholders() {
		ArgumentPlaceholderResolver.Resolve("--start={seconds} {ms} \"{time}\" {path}", _filePath)
			.ShouldBe($"--start={{seconds}} {{ms}} \"{{time}}\" \"{_filePath}\"");
	}

	/// <summary>
	/// 開始ページを指定すると <c>{page}</c> がページ番号に置き換わり、開始位置に含まれない時刻のプレースホルダーは残ることを検証します。
	/// </summary>
	[Fact]
	public void Resolve_PagePlaceholder_ReplacesOnlyPage() {
		ArgumentPlaceholderResolver.Resolve("-page {page} --start={seconds} {path}", _filePath, StartPosition.FromPage(12))
			.ShouldBe($"-page 12 --start={{seconds}} \"{_filePath}\"");
	}

	/// <summary>
	/// 1 より小さいページ番号は 1 ページ目にすることを検証します。
	/// </summary>
	/// <param name="page">指定するページ番号。</param>
	[Theory]
	[InlineData(0)]
	[InlineData(-3)]
	public void Resolve_PageBelowOne_UsesFirstPage(int page) {
		ArgumentPlaceholderResolver.Resolve("{page}", _filePath, StartPosition.FromPage(page)).ShouldBe("1");
	}

	/// <summary>
	/// 開始位置を指定しない呼び出しや、再生位置だけを指定した呼び出しでは、<c>{page}</c> を置き換えずに残すことを検証します。
	/// </summary>
	[Fact]
	public void Resolve_WithoutPage_LeavesPagePlaceholder() {
		ArgumentPlaceholderResolver.Resolve("-page {page} {path}", _filePath).ShouldBe($"-page {{page}} \"{_filePath}\"");
		ArgumentPlaceholderResolver.Resolve("-page {page} {seconds} {path}", _filePath, TimeSpan.FromSeconds(5))
			.ShouldBe($"-page {{page}} 5 \"{_filePath}\"");
	}

	/// <summary>
	/// 起動引数が空でなく <c>{path}</c> を含まない場合だけ、<c>{path}</c> が足りないと判定することを検証します。
	/// 空の場合はフルパスだけを渡すため足りないとはみなさず、置き換えと同じく大文字小文字を区別します。
	/// </summary>
	/// <param name="template">起動引数のテンプレート。</param>
	/// <param name="expected">期待する判定結果。</param>
	[Theory]
	[InlineData(null, false)]
	[InlineData("", false)]
	[InlineData("   ", false)]
	[InlineData("--fullscreen {path}", false)]
	[InlineData("\"{path}\" --loop", false)]
	[InlineData("--start={seconds} {path}", false)]
	[InlineData("--fullscreen", true)]
	[InlineData("{dir} {name}", true)]
	[InlineData("--start={seconds}", true)]
	[InlineData("{PATH}", true)]
	public void IsMissingPathPlaceholder_DetectsArgsWithoutPath(string? template, bool expected) {
		ArgumentPlaceholderResolver.IsMissingPathPlaceholder(template).ShouldBe(expected);
	}
}