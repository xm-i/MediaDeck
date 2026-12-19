using QRCoder;

namespace MediaDeck.WebViewer.Qr;

/// <summary>
/// 接続先 URL を表す QR コードの画像を生成するヘルパー
/// </summary>
internal static class QrCodeImageGenerator {
	/// <summary>
	/// 1 モジュール（QR コードの 1 マス）あたりのピクセル数
	/// </summary>
	private const int PixelsPerModule = 8;

	/// <summary>
	/// 文字列を表す QR コードの PNG 画像を生成します。
	/// </summary>
	/// <param name="text">埋め込む文字列</param>
	/// <returns>PNG 画像のバイト列</returns>
	public static byte[] CreatePng(string text) {
		using var generator = new QRCodeGenerator();
		// 画面に表示したものを読み取るだけなので、汚れへの耐性より読み取りやすさ（モジュールの大きさ）を優先して M にする
		using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
		return new PngByteQRCode(data).GetGraphic(PixelsPerModule);
	}
}