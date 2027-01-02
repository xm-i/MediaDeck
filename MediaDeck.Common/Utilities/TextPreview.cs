using System.Buffers;
using System.Globalization;
using System.Text;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// 長い文字列を、狭い欄に収まる長さに省略した表示。
/// </summary>
/// <param name="Text">表示する文字列。省略したときは、末尾に「…」が付く</param>
/// <param name="IsTruncated">一部を省略したかどうか</param>
public readonly record struct TextPreview(string Text, bool IsTruncated) {
	/// <summary>
	/// 省略したことを示す記号。
	/// </summary>
	private const string Ellipsis = "…";

	/// <summary>
	/// 改行とみなす文字。
	/// </summary>
	private static readonly SearchValues<char> LineBreaks = SearchValues.Create("\r\n\f\u0085\u2028\u2029");

	/// <summary>
	/// 文字数か行数の上限を超える文字列を省略して、表示用の文字列を作ります。末尾の空白と改行は表示しません。
	/// </summary>
	/// <param name="text">元の文字列</param>
	/// <param name="maxLength">表示する文字数の上限（「…」を含む）</param>
	/// <param name="maxLines">表示する行数の上限</param>
	/// <returns>表示用の文字列と、省略したかどうか</returns>
	public static TextPreview Create(string text, int maxLength, int maxLines) {
		ArgumentNullException.ThrowIfNull(text);
		ArgumentOutOfRangeException.ThrowIfLessThan(maxLength, Ellipsis.Length);
		ArgumentOutOfRangeException.ThrowIfLessThan(maxLines, 1);

		var visible = text.AsSpan().TrimEnd();
		// 行数は、文字数の上限に収まる範囲だけで数える。数 MB ある値でも、先頭だけを見れば済む
		var head = visible.Length <= maxLength ? visible : visible[..FindBoundary(visible, maxLength - Ellipsis.Length)];
		var shown = head[..FindEndOfLines(head, maxLines)];
		return shown.Length == visible.Length
			? new(visible.Length == text.Length ? text : visible.ToString(), false)
			: new(string.Concat(shown.TrimEnd(), Ellipsis), true);
	}

	/// <summary>
	/// 文字列の先頭を、絵文字や濁点の付いた文字などの途中で切らずに、指定した文字数以下で取り出します。
	/// </summary>
	/// <param name="text">元の文字列</param>
	/// <param name="maxLength">取り出す文字数の上限</param>
	/// <returns>上限に収まる場合は元の文字列、収まらない場合はその先頭</returns>
	public static string TakeStart(string text, int maxLength) {
		ArgumentNullException.ThrowIfNull(text);
		ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
		return text.Length <= maxLength ? text : text[..FindBoundary(text, maxLength)];
	}

	/// <summary>
	/// 長すぎる行を、指定した文字数ごとに改行します。絵文字や濁点の付いた文字などの途中では改行しません。
	/// </summary>
	/// <param name="text">元の文字列</param>
	/// <param name="maxLineLength">1 行の文字数の上限</param>
	/// <returns>長すぎる行がない場合は元の文字列、ある場合は改行を足した文字列</returns>
	public static string BreakLongLines(string text, int maxLineLength) {
		ArgumentNullException.ThrowIfNull(text);
		ArgumentOutOfRangeException.ThrowIfLessThan(maxLineLength, 1);

		var builder = new StringBuilder();
		var written = 0;
		var start = 0;
		while (start < text.Length) {
			var length = text.AsSpan(start).IndexOfAny(LineBreaks);
			var end = length < 0 ? text.Length : start + length;
			while (end - start > maxLineLength) {
				var boundary = FindBoundary(text.AsSpan(start, end - start), maxLineLength);
				// 1 文字だけで上限を超える場合は、その文字までを 1 行にする
				start += boundary > 0 ? boundary : StringInfo.GetNextTextElementLength(text, start);
				if (start < end) {
					builder.Append(text, written, start - written).Append('\n');
					written = start;
				}
			}
			start = end + 1;
		}
		return written == 0 ? text : builder.Append(text, written, text.Length - written).ToString();
	}

	/// <summary>
	/// 上限以下で、文字の途中にならない、いちばん後ろの位置を探します。
	/// </summary>
	/// <param name="text">上限より長い文字列</param>
	/// <param name="maxLength">文字数の上限</param>
	/// <returns>切ってよい位置</returns>
	private static int FindBoundary(ReadOnlySpan<char> text, int maxLength) {
		var boundary = 0;
		while (boundary < text.Length) {
			var next = boundary + StringInfo.GetNextTextElementLength(text[boundary..]);
			if (next > maxLength) {
				break;
			}
			boundary = next;
		}
		return boundary;
	}

	/// <summary>
	/// 指定した行数までの終わりの位置（改行は含まない）を探します。
	/// </summary>
	/// <param name="text">文字列</param>
	/// <param name="maxLines">行数の上限</param>
	/// <returns>行数が上限に収まる場合は文字列の長さ、収まらない場合は上限の行の終わりの位置</returns>
	private static int FindEndOfLines(ReadOnlySpan<char> text, int maxLines) {
		var start = 0;
		for (var line = 1; ; line++) {
			var length = text[start..].IndexOfAny(LineBreaks);
			if (length < 0) {
				return text.Length;
			}
			var end = start + length;
			if (line == maxLines) {
				return end;
			}
			start = end + (text[end..].StartsWith("\r\n", StringComparison.Ordinal) ? 2 : 1);
		}
	}
}