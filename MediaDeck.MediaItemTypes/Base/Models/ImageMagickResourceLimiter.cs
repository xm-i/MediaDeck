using ImageMagick;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// ImageMagick (Magick.NET) のプロセス全体のリソース上限を設定するクラス。
/// </summary>
/// <remarks>
/// 既定値のままだと、極端に大きい画像（デコンプレッションボムなど）1 枚で
/// メモリの半分と無制限のディスクキャッシュを使い切るおそれがある。
/// 上限を超えた画像は読み込み時に例外となり、呼び出し側でサムネイル生成の失敗として扱われる。
/// </remarks>
public static class ImageMagickResourceLimiter {
	/// <summary>
	/// 許容する画像の幅・高さの上限（ピクセル）。JPEG 形式の上限と同じ値。
	/// </summary>
	public const uint MaxImageDimension = 65535;

	/// <summary>
	/// ピクセルキャッシュに使うメモリの上限（搭載メモリに対する割合）。
	/// 超えた分はディスクキャッシュに逃がされる。
	/// </summary>
	public const double MemoryLimitPercentage = 25;

	/// <summary>
	/// ディスク上のピクセルキャッシュの上限（バイト）。超えると読み込みが失敗する。
	/// </summary>
	public const ulong DiskLimitBytes = 4UL * 1024 * 1024 * 1024;

	/// <summary>
	/// リソース上限を適用します。何度呼び出しても同じ結果になります。
	/// </summary>
	public static void Apply() {
		ResourceLimits.Width = MaxImageDimension;
		ResourceLimits.Height = MaxImageDimension;
		ResourceLimits.LimitMemory(new Percentage(MemoryLimitPercentage));
		ResourceLimits.Disk = DiskLimitBytes;
	}
}