using MediaDeck.Core.Models.Maps;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Maps;

/// <summary>
/// <see cref="MapTileDarkThemeTransform"/> のテスト。
/// </summary>
public class MapTileDarkThemeTransformTests {
	/// <summary>
	/// 明るい陸地色が暗い背景色へ変換されることを検証します。
	/// </summary>
	[Fact]
	public void ApplyBgra8_LightLandBecomesDark() {
		// #F2EFE9 (B=0xE9, G=0xEF, R=0xF2, A=0xFF)
		byte[] pixels = [0xE9, 0xEF, 0xF2, 0xFF];

		MapTileDarkThemeTransform.ApplyBgra8(pixels);

		var luminance = (0.299 * pixels[2]) + (0.587 * pixels[1]) + (0.114 * pixels[0]);
		luminance.ShouldBeLessThan(60);
		pixels[3].ShouldBe((byte)255);
	}

	/// <summary>
	/// 暗い文字色が明るい文字色へ変換されることを検証します。
	/// </summary>
	[Fact]
	public void ApplyBgra8_DarkTextBecomesLight() {
		// #1A1A1A
		byte[] pixels = [0x1A, 0x1A, 0x1A, 0xFF];

		MapTileDarkThemeTransform.ApplyBgra8(pixels);

		var luminance = (0.299 * pixels[2]) + (0.587 * pixels[1]) + (0.114 * pixels[0]);
		luminance.ShouldBeGreaterThan(180);
		pixels[3].ShouldBe((byte)255);
	}

	/// <summary>
	/// 海の水色が青みを保った暗色へ変換されることを検証します。
	/// </summary>
	[Fact]
	public void ApplyBgra8_WaterPreservesBlueHue() {
		// #AAD3DF (B=0xDF, G=0xD3, R=0xAA, A=0xFF)
		byte[] pixels = [0xDF, 0xD3, 0xAA, 0xFF];

		MapTileDarkThemeTransform.ApplyBgra8(pixels);

		var luminance = (0.299 * pixels[2]) + (0.587 * pixels[1]) + (0.114 * pixels[0]);
		luminance.ShouldBeLessThan(120);
		pixels[0].ShouldBeGreaterThan(pixels[2]);
	}

	/// <summary>
	/// 森林の緑色が緑みを保った暗色へ変換されることを検証します。
	/// </summary>
	[Fact]
	public void ApplyBgra8_ForestPreservesGreenHue() {
		// #ADD19E (B=0x9E, G=0xD1, R=0xAD, A=0xFF)
		byte[] pixels = [0x9E, 0xD1, 0xAD, 0xFF];

		MapTileDarkThemeTransform.ApplyBgra8(pixels);

		var luminance = (0.299 * pixels[2]) + (0.587 * pixels[1]) + (0.114 * pixels[0]);
		luminance.ShouldBeLessThan(120);
		pixels[1].ShouldBeGreaterThan(pixels[2]);
		pixels[1].ShouldBeGreaterThan(pixels[0]);
	}

	/// <summary>
	/// 透明ピクセルが変更されないことを検証します。
	/// </summary>
	[Fact]
	public void ApplyBgra8_TransparentPixelRemainsUnchanged() {
		byte[] pixels = [10, 20, 30, 0];

		MapTileDarkThemeTransform.ApplyBgra8(pixels);

		pixels.ShouldBe([10, 20, 30, 0]);
	}

	/// <summary>
	/// 空配列や 4 の倍数でない端数バイト列でも例外を出さないことを検証します。
	/// </summary>
	[Fact]
	public void ApplyBgra8_EmptyOrUnalignedLengthDoesNotThrow() {
		byte[] empty = [];
		MapTileDarkThemeTransform.ApplyBgra8(empty);
		empty.ShouldBeEmpty();

		byte[] unaligned = [0x1A, 0x1A, 0x1A, 0xFF, 1, 2, 3];
		MapTileDarkThemeTransform.ApplyBgra8(unaligned);
		unaligned[4].ShouldBe((byte)1);
		unaligned[5].ShouldBe((byte)2);
		unaligned[6].ShouldBe((byte)3);
	}

	/// <summary>
	/// 淡色変換で高彩度色の RGB チャネル差が大きく縮小することを検証します。
	/// </summary>
	[Theory]
	[InlineData(0xA2, 0x92, 0xE8)] // 道路ピンク #E892A2
	[InlineData(0xDF, 0xD3, 0xAA)] // 海 #AAD3DF
	[InlineData(0x9E, 0xD1, 0xAD)] // 森 #ADD19E
	public void ApplyMutedBgra8_ReducesSaturationSignificantly(byte b, byte g, byte r) {
		var originalSpread = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
		byte[] pixels = [b, g, r, 0xFF];

		MapTileDarkThemeTransform.ApplyMutedBgra8(pixels);

		var transformedSpread = Math.Max(pixels[2], Math.Max(pixels[1], pixels[0])) - Math.Min(pixels[2], Math.Min(pixels[1], pixels[0]));
		transformedSpread.ShouldBeLessThan(originalSpread / 4);
		pixels[3].ShouldBe((byte)255);
	}

	/// <summary>
	/// 淡色変換後も暗い文字と明るい陸地の明暗関係が保たれ、強い黒が和らぐことを検証します。
	/// </summary>
	[Fact]
	public void ApplyMutedBgra8_PreservesLightDarkOrderAndSoftensBlack() {
		// #1A1A1A（文字）と #F2EFE9（陸地）
		byte[] pixels = [0x1A, 0x1A, 0x1A, 0xFF, 0xE9, 0xEF, 0xF2, 0xFF];

		MapTileDarkThemeTransform.ApplyMutedBgra8(pixels);

		var textLuminance = (0.299 * pixels[2]) + (0.587 * pixels[1]) + (0.114 * pixels[0]);
		var landLuminance = (0.299 * pixels[6]) + (0.587 * pixels[5]) + (0.114 * pixels[4]);
		textLuminance.ShouldBeGreaterThan(55);
		textLuminance.ShouldBeLessThan(landLuminance);
	}

	/// <summary>
	/// 淡色変換で透明ピクセルが不変で、半透明（Premultiplied Alpha）のアルファ値が維持され、空配列や端数バイト列で例外を出さないことを検証します。
	/// </summary>
	[Fact]
	public void ApplyMutedBgra8_HandlesTransparencyAndUnalignedLengths() {
		byte[] transparent = [10, 20, 30, 0];
		MapTileDarkThemeTransform.ApplyMutedBgra8(transparent);
		transparent.ShouldBe([10, 20, 30, 0]);

		// Alpha=128（約 0.5）の Premultiplied RGB
		byte[] translucent = [64, 32, 120, 128];
		MapTileDarkThemeTransform.ApplyMutedBgra8(translucent);
		translucent[3].ShouldBe((byte)128);
		translucent[0].ShouldBeLessThanOrEqualTo((byte)128);
		translucent[1].ShouldBeLessThanOrEqualTo((byte)128);
		translucent[2].ShouldBeLessThanOrEqualTo((byte)128);

		byte[] empty = [];
		MapTileDarkThemeTransform.ApplyMutedBgra8(empty);
		empty.ShouldBeEmpty();

		byte[] unaligned = [0x1A, 0x1A, 0x1A, 0xFF, 1, 2, 3];
		MapTileDarkThemeTransform.ApplyMutedBgra8(unaligned);
		unaligned[4].ShouldBe((byte)1);
		unaligned[5].ShouldBe((byte)2);
		unaligned[6].ShouldBe((byte)3);
	}
}