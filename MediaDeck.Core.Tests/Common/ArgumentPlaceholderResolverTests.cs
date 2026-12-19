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
	/// 開始位置がない場合や負の値の場合は 0 に、1 ミリ秒未満は丸めて、24 時間を超える時刻は時の桁で表すことを検証します。
	/// </summary>
	/// <param name="ticks">開始位置（Ticks）。null は開始位置なし。</param>
	/// <param name="expected">期待する起動引数。</param>
	[Theory]
	[InlineData(null, "0 0 00:00:00.000")]
	[InlineData(-10_000_000L, "0 0 00:00:00.000")]
	[InlineData(12_345_678L, "1.235 1235 00:00:01.235")]
	[InlineData(900_000_000_000L, "90000 90000000 25:00:00.000")]
	public void Resolve_StartTimeEdgeCases_FormatsAsExpected(long? ticks, string expected) {
		TimeSpan? startTime = ticks is { } t ? TimeSpan.FromTicks(t) : null;

		ArgumentPlaceholderResolver.Resolve("{seconds} {ms} {time}", _filePath, startTime).ShouldBe(expected);
	}

	/// <summary>
	/// 開始位置を指定しない既存の呼び出しでは、時刻のプレースホルダーが 0 になることを検証します。
	/// </summary>
	[Fact]
	public void Resolve_WithoutStartTime_UsesZeroForStartTimePlaceholders() {
		ArgumentPlaceholderResolver.Resolve("--start={seconds} {path}", _filePath).ShouldBe($"--start=0 \"{_filePath}\"");
	}

	/// <summary>
	/// 開始位置のプレースホルダーを含むテンプレートだけを判定できることを検証します。
	/// </summary>
	/// <param name="template">起動引数のテンプレート。</param>
	/// <param name="expected">期待する判定結果。</param>
	[Theory]
	[InlineData("--start={seconds} {path}", true)]
	[InlineData("{path} /start {ms}", true)]
	[InlineData("{path} /seek={time}", true)]
	[InlineData("{path} --fullscreen", false)]
	[InlineData("{seconds", false)]
	[InlineData("", false)]
	[InlineData(null, false)]
	public void ContainsStartTimePlaceholder_DetectsOnlyStartTimePlaceholders(string? template, bool expected) {
		ArgumentPlaceholderResolver.ContainsStartTimePlaceholder(template).ShouldBe(expected);
	}
}