using System.Globalization;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// 「400MB」「1.5 GB」のような単位付きのファイルサイズ表記を扱うユーティリティ。
/// </summary>
/// <remarks>
/// 単位は表示（<see cref="StringUtility.LongToFileSize"/>）と同じく 1024 倍ごととする。
/// </remarks>
public static class FileSizeText {
	/// <summary>単位とバイト数の倍率。長い表記から順に照合する。</summary>
	private static readonly (string Unit, double Multiplier)[] Units = [
		("KIB", 1024d),
		("MIB", 1024d * 1024),
		("GIB", 1024d * 1024 * 1024),
		("TIB", 1024d * 1024 * 1024 * 1024),
		("KB", 1024d),
		("MB", 1024d * 1024),
		("GB", 1024d * 1024 * 1024),
		("TB", 1024d * 1024 * 1024 * 1024),
		("K", 1024d),
		("M", 1024d * 1024),
		("G", 1024d * 1024 * 1024),
		("T", 1024d * 1024 * 1024 * 1024),
		("B", 1d),
	];

	/// <summary>
	/// 単位付きのファイルサイズ表記をバイト数に変換します。単位が無い場合はバイトとみなします。
	/// </summary>
	/// <param name="text">入力文字列（例: <c>400MB</c>、<c>1.5 GB</c>、<c>512k</c>、<c>2048</c>）。</param>
	/// <param name="bytes">変換後のバイト数。</param>
	/// <returns>変換できた場合は <c>true</c>。</returns>
	public static bool TryParse(string? text, out long bytes) {
		bytes = 0;
		if (string.IsNullOrWhiteSpace(text)) {
			return false;
		}
		var trimmed = text.Trim().Replace(",", string.Empty, StringComparison.Ordinal);
		var multiplier = 1d;
		foreach (var (unit, value) in Units) {
			if (trimmed.EndsWith(unit, StringComparison.OrdinalIgnoreCase)) {
				multiplier = value;
				trimmed = trimmed[..^unit.Length].TrimEnd();
				break;
			}
		}
		if (!double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out var number)
			|| number < 0
			|| double.IsInfinity(number * multiplier)
			|| number * multiplier > long.MaxValue) {
			return false;
		}
		bytes = (long)Math.Round(number * multiplier);
		return true;
	}
}