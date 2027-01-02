namespace MediaDeck.Core.Models.Maps;

/// <summary>
/// 地図タイル画像（BGRA8）をダークテーマ調または淡色（モノクロ調）へ変換するヘルパー。
/// </summary>
public static class MapTileDarkThemeTransform {
	/// <summary>
	/// 反転後の彩度維持係数。
	/// </summary>
	private const float SaturationFactor = 0.72f;

	/// <summary>
	/// 暗色トーンカーブの黒浮かせ量。
	/// </summary>
	private const float BlackFloor = 0.07f;

	/// <summary>
	/// 暗色トーンカーブの振幅。
	/// </summary>
	private const float ValueRange = 0.83f;

	/// <summary>
	/// 暗色トーンカーブのガンマ補正値。
	/// </summary>
	private const float Gamma = 1.08f;

	/// <summary>
	/// 淡色変換時の彩度維持係数。
	/// </summary>
	private const float MutedSaturationFactor = 0.14f;

	/// <summary>
	/// 淡色変換時の黒浮かせ量。
	/// </summary>
	private const float MutedFloor = 0.18f;

	/// <summary>
	/// 淡色変換時の階調振幅。
	/// </summary>
	private const float MutedRange = 0.78f;

	/// <summary>
	/// BGRA8（Premultiplied Alpha）形式のピクセル配列をダークテーマ調にインプレース変換します。
	/// </summary>
	/// <remarks>
	/// 色相を保ったまま HSL 輝度反転（L' = 1 - L）と等価な変換を行い、彩度を抑えて
	/// 陸地をダーク UI に近い暗色、海を深い青緑、文字を落ち着いた明色へ調整します。
	/// </remarks>
	/// <param name="pixels">BGRA8 形式のピクセルデータ。4 バイト未満の端数は無視します。</param>
	public static void ApplyBgra8(Span<byte> pixels) {
		var length = pixels.Length - (pixels.Length % 4);
		for (var i = 0; i < length; i += 4) {
			var aByte = pixels[i + 3];
			if (aByte == 0) {
				continue;
			}

			float b;
			float g;
			float r;
			var a = aByte / 255f;
			if (aByte == 255) {
				b = pixels[i] / 255f;
				g = pixels[i + 1] / 255f;
				r = pixels[i + 2] / 255f;
			} else {
				// Premultiplied Alpha をストレート RGB へ戻してから変換する
				var invA = 1f / a;
				b = Math.Clamp(pixels[i] / 255f * invA, 0f, 1f);
				g = Math.Clamp(pixels[i + 1] / 255f * invA, 0f, 1f);
				r = Math.Clamp(pixels[i + 2] / 255f * invA, 0f, 1f);
			}

			// 色相を維持したまま HSL の輝度のみ反転（L' = 1 - L と等価）
			var min = MathF.Min(r, MathF.Min(g, b));
			var max = MathF.Max(r, MathF.Max(g, b));
			var delta = 1f - min - max;
			var r1 = r + delta;
			var g1 = g + delta;
			var b1 = b + delta;

			// 彩度を抑制して地図情報が主張しすぎないようにする
			var gray = (0.299f * r1) + (0.587f * g1) + (0.114f * b1);
			var r2 = gray + ((r1 - gray) * SaturationFactor);
			var g2 = gray + ((g1 - gray) * SaturationFactor);
			var b2 = gray + ((b1 - gray) * SaturationFactor);

			// ダーク UI に馴染むようにわずかに寒色寄りへトーンカーブを適用
			var r3 = (BlackFloor + (MathF.Pow(Math.Clamp(r2, 0f, 1f), Gamma) * ValueRange)) * 0.96f;
			var g3 = (BlackFloor + (MathF.Pow(Math.Clamp(g2, 0f, 1f), Gamma) * ValueRange)) * 0.98f;
			var b3 = (BlackFloor + (MathF.Pow(Math.Clamp(b2, 0f, 1f), Gamma) * ValueRange)) * 1.02f;

			if (aByte < 255) {
				r3 *= a;
				g3 *= a;
				b3 *= a;
			}

			pixels[i] = ToByte(b3);
			pixels[i + 1] = ToByte(g3);
			pixels[i + 2] = ToByte(r3);
		}
	}

	/// <summary>
	/// BGRA8（Premultiplied Alpha）形式のピクセル配列を彩度を抑えた淡色（モノクロ調）にインプレース変換します。
	/// </summary>
	/// <param name="pixels">BGRA8 形式のピクセルデータ。4 バイト未満の端数は無視します。</param>
	public static void ApplyMutedBgra8(Span<byte> pixels) {
		var length = pixels.Length - (pixels.Length % 4);
		for (var i = 0; i < length; i += 4) {
			var aByte = pixels[i + 3];
			if (aByte == 0) {
				continue;
			}

			float b;
			float g;
			float r;
			var a = aByte / 255f;
			if (aByte == 255) {
				b = pixels[i] / 255f;
				g = pixels[i + 1] / 255f;
				r = pixels[i + 2] / 255f;
			} else {
				// Premultiplied Alpha をストレート RGB へ戻してから変換する
				var invA = 1f / a;
				b = Math.Clamp(pixels[i] / 255f * invA, 0f, 1f);
				g = Math.Clamp(pixels[i + 1] / 255f * invA, 0f, 1f);
				r = Math.Clamp(pixels[i + 2] / 255f * invA, 0f, 1f);
			}

			// 彩度を大きく抑え、写真のサムネイルピンが目立つ落ち着いた色調にする
			var gray = (0.299f * r) + (0.587f * g) + (0.114f * b);
			var r1 = gray + ((r - gray) * MutedSaturationFactor);
			var g1 = gray + ((g - gray) * MutedSaturationFactor);
			var b1 = gray + ((b - gray) * MutedSaturationFactor);

			// 強い黒を和らげてコントラストを抑える
			var r2 = MutedFloor + (Math.Clamp(r1, 0f, 1f) * MutedRange);
			var g2 = MutedFloor + (Math.Clamp(g1, 0f, 1f) * MutedRange);
			var b2 = MutedFloor + (Math.Clamp(b1, 0f, 1f) * MutedRange);

			if (aByte < 255) {
				r2 *= a;
				g2 *= a;
				b2 *= a;
			}

			pixels[i] = ToByte(b2);
			pixels[i + 1] = ToByte(g2);
			pixels[i + 2] = ToByte(r2);
		}
	}

	/// <summary>
	/// 0〜1 の浮動小数点チャネル値を 0〜255 のバイト値へ丸めてクランプします。
	/// </summary>
	/// <param name="value">チャネル値。</param>
	/// <returns>変換後のバイト値。</returns>
	private static byte ToByte(float value) {
		return (byte)Math.Clamp(MathF.Round(value * 255f), 0f, 255f);
	}
}