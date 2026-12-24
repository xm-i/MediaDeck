using System.Collections.Generic;
using System.Globalization;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// アーカイブ内のエントリ名をパス階層・ベース名・拡張子ごとに自然順で比較する <see cref="IComparer{T}"/> です。
/// </summary>
public sealed class ArchiveEntryNameComparer : IComparer<string> {
	private const CompareOptions NaturalCompareOptions =
		CompareOptions.NumericOrdering | CompareOptions.IgnoreCase | CompareOptions.StringSort;

	/// <summary>
	/// <see cref="ArchiveEntryNameComparer"/> のシングルトンインスタンスを取得します。
	/// </summary>
	public static ArchiveEntryNameComparer Instance {
		get;
	} = new();

	private ArchiveEntryNameComparer() {
	}

	/// <inheritdoc />
	public int Compare(string? x, string? y) {
		if (ReferenceEquals(x, y)) {
			return 0;
		}
		if (x is null) {
			return -1;
		}
		if (y is null) {
			return 1;
		}

		var xSpan = x.AsSpan();
		var ySpan = y.AsSpan();
		var xOffset = 0;
		var yOffset = 0;

		while (true) {
			var hasX = TryGetNextSegment(xSpan, ref xOffset, out var xSegment, out var xIsFile);
			var hasY = TryGetNextSegment(ySpan, ref yOffset, out var ySegment, out var yIsFile);
			if (!hasX && !hasY) {
				return string.CompareOrdinal(x, y);
			}
			if (hasX != hasY) {
				return hasX ? 1 : -1;
			}

			var result = CompareSegment(xSegment, xIsFile, ySegment, yIsFile);
			if (result != 0) {
				return result;
			}
		}
	}

	/// <summary>
	/// パスから次のセグメントを切り出します。区切り文字は <c>/</c> と <c>\</c> の両方を扱います。
	/// </summary>
	/// <param name="path">対象のパス。</param>
	/// <param name="offset">現在の読み取り開始位置。</param>
	/// <param name="segment">切り出されたセグメント。</param>
	/// <param name="isFileSegment">末尾のファイル名セグメントである場合は true。</param>
	/// <returns>セグメントを取得できた場合は true。末尾に到達している場合は false。</returns>
	private static bool TryGetNextSegment(ReadOnlySpan<char> path, ref int offset, out ReadOnlySpan<char> segment, out bool isFileSegment) {
		if (offset >= path.Length) {
			segment = [];
			isFileSegment = false;
			return false;
		}

		var remaining = path[offset..];
		var separatorIndex = remaining.IndexOfAny('/', '\\');
		if (separatorIndex < 0) {
			segment = remaining;
			offset = path.Length;
			isFileSegment = true;
			return true;
		}

		segment = remaining[..separatorIndex];
		offset += separatorIndex + 1;
		isFileSegment = false;
		return true;
	}

	/// <summary>
	/// 1 つのパスセグメントを自然順で比較します。ファイル名セグメントはベース名と拡張子に分けて比較します。
	/// </summary>
	/// <param name="xSegment">左辺のセグメント。</param>
	/// <param name="xIsFile">左辺がファイル名セグメントかどうか。</param>
	/// <param name="ySegment">右辺のセグメント。</param>
	/// <param name="yIsFile">右辺がファイル名セグメントかどうか。</param>
	/// <returns>比較結果。</returns>
	private static int CompareSegment(ReadOnlySpan<char> xSegment, bool xIsFile, ReadOnlySpan<char> ySegment, bool yIsFile) {
		SplitFileName(xSegment, xIsFile, out var xStem, out var xExtension);
		SplitFileName(ySegment, yIsFile, out var yStem, out var yExtension);

		var stemResult = CompareNaturalTotal(xStem, yStem);
		if (stemResult != 0) {
			return stemResult;
		}
		return CompareNaturalTotal(xExtension, yExtension);
	}

	/// <summary>
	/// ファイル名セグメントをベース名と拡張子に分割します。
	/// </summary>
	/// <param name="segment">対象のセグメント。</param>
	/// <param name="isFileSegment">ファイル名セグメントかどうか。</param>
	/// <param name="stem">ベース名。</param>
	/// <param name="extension">拡張子（ドットを含む）。分割対象外の場合は空。</param>
	private static void SplitFileName(ReadOnlySpan<char> segment, bool isFileSegment, out ReadOnlySpan<char> stem, out ReadOnlySpan<char> extension) {
		if (isFileSegment) {
			var dotIndex = segment.LastIndexOf('.');
			if (dotIndex > 0) {
				stem = segment[..dotIndex];
				extension = segment[dotIndex..];
				return;
			}
		}

		stem = segment;
		extension = [];
	}

	/// <summary>
	/// 文字列を数値順・大文字小文字無視で比較し、同値の場合は Ordinal で決定的な全順序を与えます。
	/// </summary>
	/// <param name="x">左辺。</param>
	/// <param name="y">右辺。</param>
	/// <returns>比較結果。</returns>
	private static int CompareNaturalTotal(ReadOnlySpan<char> x, ReadOnlySpan<char> y) {
		var result = CultureInfo.InvariantCulture.CompareInfo.Compare(x, y, NaturalCompareOptions);
		if (result != 0) {
			return result;
		}

		result = x.CompareTo(y, StringComparison.OrdinalIgnoreCase);
		if (result != 0) {
			return result;
		}

		return x.CompareTo(y, StringComparison.Ordinal);
	}
}