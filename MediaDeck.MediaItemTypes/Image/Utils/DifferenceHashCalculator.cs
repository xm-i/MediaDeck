using System.IO;
using ImageMagick;
using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.Image.Utils;

/// <summary>
/// 画像の dHash（difference hash）を計算するサービス。
/// </summary>
/// <remarks>
/// 画像を横 9 × 縦 8 のグレースケールに縮め、各行で左右に隣り合う画素の明るさを比べた 64 ビットを並べます。
/// 縮小・再圧縮・軽い色調補正では値がほとんど変わらないため、2 つのハッシュの違うビット数（ハミング距離）で似ているかを判断できます。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton, typeof(IPerceptualHashCalculator))]
public class DifferenceHashCalculator(ILogger<DifferenceHashCalculator> logger) : IPerceptualHashCalculator {
	private const int Width = 9;
	private const int Height = 8;

	/// <inheritdoc />
	public long? Calculate(string filePath) {
		try {
			// JPEG などは読み込み時に縮小してデコードし、大きな画像でも速く読む
			var settings = new MagickReadSettings { Width = 256, Height = 256 };
			using var image = new MagickImage(filePath, settings);
			return Calculate(image);
		} catch (Exception ex) when (ex is MagickException or IOException or UnauthorizedAccessException) {
			logger.LogDebug(ex, "知覚ハッシュを計算できませんでした: {FilePath}", filePath);
			return null;
		}
	}

	/// <summary>
	/// 読み込み済みの画像の dHash を計算します。画像は縮小・グレースケール化されます。
	/// </summary>
	/// <param name="image">画像</param>
	/// <returns>dHash</returns>
	public static long Calculate(MagickImage image) {
		ArgumentNullException.ThrowIfNull(image);
		image.AutoOrient();
		image.Grayscale();
		image.Resize(new MagickGeometry(Width, Height) { IgnoreAspectRatio = true });
		using var pixels = image.GetPixels();
		var values = pixels.ToArray() ?? [];
		var channels = (int)image.ChannelCount;
		ulong hash = 0;
		var bit = 0;
		for (var y = 0; y < Height; y++) {
			for (var x = 0; x < Width - 1; x++) {
				var left = values[((y * Width) + x) * channels];
				var right = values[((y * Width) + x + 1) * channels];
				if (left > right) {
					hash |= 1UL << bit;
				}
				bit++;
			}
		}
		return unchecked((long)hash);
	}
}