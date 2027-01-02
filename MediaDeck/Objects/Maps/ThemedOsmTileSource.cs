using System.IO;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MapControl;
using MediaDeck.Core.Models.Maps;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace MediaDeck.Objects.Maps;

/// <summary>
/// OpenStreetMap のタイル画像をそのまま、または指定された色調（ダーク／淡色）に変換して返すタイルソース。
/// </summary>
/// <remarks>
/// <see cref="TilePyramidLayer.SourceName"/> は色調変換の有無にかかわらず <c>OpenStreetMap</c> とするため、
/// ディスクキャッシュを共有でき、スタイル切り替え時に再ダウンロードが発生しません。
/// </remarks>
public sealed class ThemedOsmTileSource : UriTileSource {
	/// <summary>
	/// 適用する色調変換の種類を取得します。
	/// </summary>
	public MapTileColorTransformMode ColorTransform {
		get;
	}

	/// <summary>
	/// <see cref="ThemedOsmTileSource"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="colorTransform">適用する色調変換の種類。</param>
	public ThemedOsmTileSource(MapTileColorTransformMode colorTransform) {
		this.UriTemplate = MapTileStyleCatalog.OsmUriTemplate;
		this.ColorTransform = colorTransform;
	}

	/// <inheritdoc />
	public override async Task<ImageSource> LoadImageAsync(byte[] buffer) {
		if (this.ColorTransform == MapTileColorTransformMode.None || buffer is null || buffer.Length == 0) {
			return await base.LoadImageAsync(buffer);
		}

		try {
			var transform = this.ColorTransform;
			var (pixels, width, height) = await Task.Run(() => DecodeAndTransformAsync(buffer, transform));
			var bitmap = new WriteableBitmap(width, height);
			using (var stream = bitmap.PixelBuffer.AsStream()) {
				stream.Write(pixels, 0, pixels.Length);
			}
			bitmap.Invalidate();
			return bitmap;
		} catch (Exception ex) {
			Ioc.Default.GetService<ILogger<ThemedOsmTileSource>>()?.LogWarning(ex, "地図タイルの色調変換に失敗したため、元画像を表示します。Transform={Transform}", this.ColorTransform);
			return await base.LoadImageAsync(buffer);
		}
	}

	/// <summary>
	/// タイル画像のバイト列を BGRA8（Premultiplied Alpha）へデコードし、指定された色調へ変換します。
	/// </summary>
	/// <param name="buffer">PNG などのタイル画像データ。</param>
	/// <param name="colorTransform">適用する色調変換の種類。</param>
	/// <returns>変換後のピクセル配列と画像サイズ。</returns>
	private static async Task<(byte[] Pixels, int Width, int Height)> DecodeAndTransformAsync(byte[] buffer, MapTileColorTransformMode colorTransform) {
		using var memoryStream = new InMemoryRandomAccessStream();
		await memoryStream.WriteAsync(buffer.AsBuffer());
		memoryStream.Seek(0);

		var decoder = await BitmapDecoder.CreateAsync(memoryStream);
		var pixelData = await decoder.GetPixelDataAsync(
			BitmapPixelFormat.Bgra8,
			BitmapAlphaMode.Premultiplied,
			new BitmapTransform(),
			ExifOrientationMode.IgnoreExifOrientation,
			ColorManagementMode.DoNotColorManage);

		var pixels = pixelData.DetachPixelData();
		switch (colorTransform) {
			case MapTileColorTransformMode.Dark:
				MapTileDarkThemeTransform.ApplyBgra8(pixels);
				break;
			case MapTileColorTransformMode.Muted:
				MapTileDarkThemeTransform.ApplyMutedBgra8(pixels);
				break;
		}
		return (pixels, (int)decoder.PixelWidth, (int)decoder.PixelHeight);
	}
}