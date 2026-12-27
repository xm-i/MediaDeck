using System.IO;
using System.Threading.Tasks;
using ImageMagick;
using Microsoft.Extensions.Logging;
using Windows.Graphics.Imaging;

namespace MediaDeck.Services;

/// <summary>
/// この PC で WebP の画像を表示できるかどうかを調べるクラスです。
/// </summary>
/// <remarks>
/// Windows は「WebP 画像拡張機能」で WebP を表示する。Windows 10 / 11 には入っているが、LTSC や Windows Server には入っておらず、
/// 入っている PC でも利用者が削除できる。
/// </remarks>
internal static class WebPDisplaySupport {
	/// <summary>
	/// 小さな WebP の画像を実際に読み込み、表示できるかどうかを調べます。
	/// </summary>
	/// <param name="logger">ロガー。</param>
	/// <returns>表示できる場合は true。</returns>
	public static async Task<bool> IsAvailableAsync(ILogger logger) {
		try {
			using var image = new MagickImage(MagickColors.White, 16, 16);
			using var stream = new MemoryStream(image.ToByteArray(MagickFormat.WebP));
			using var randomAccessStream = stream.AsRandomAccessStream();
			var decoder = await BitmapDecoder.CreateAsync(randomAccessStream);
			await decoder.GetPixelDataAsync();
			return true;
		} catch (Exception ex) {
			// 失敗の理由が何であっても WebP は使えないため、必ず表示できる JPEG にする
			logger.LogWarning(ex, "この PC では WebP を表示できないため、サムネイルを JPEG で作成します。");
			return false;
		}
	}
}