using ImageMagick;
using MediaDeck.Core.Services.DuplicateFileDetector;
using MediaDeck.MediaItemTypes.Image.Utils;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="DifferenceHashCalculator"/> のユニットテスト。
/// </summary>
public sealed class DifferenceHashCalculatorTests : IDisposable {
	private readonly string _directory = Path.Combine(Path.GetTempPath(), $"dhash-{Guid.NewGuid():N}");

	public DifferenceHashCalculatorTests() {
		Directory.CreateDirectory(this._directory);
	}

	public void Dispose() {
		Directory.Delete(this._directory, true);
	}

	/// <summary>
	/// 縮小・再圧縮した画像は元の画像と近い値になり、別の画像とは離れた値になることを検証します。
	/// </summary>
	[Fact]
	public void Calculate_ResizedCopyIsCloseAndDifferentImageIsFar() {
		// 左が明るく右が暗い横方向のグラデーション
		var original = this.CreateImage("original.png", 400, 300, 90);
		var resized = Path.Combine(this._directory, "resized.jpg");
		using (var image = new MagickImage(original)) {
			image.Resize(200, 150);
			image.Quality = 60;
			image.Write(resized);
		}
		// 左が暗く右が明るい（明るさの関係が逆）
		var different = this.CreateImage("different.png", 400, 300, 270);
		var sut = new DifferenceHashCalculator(NullLogger<DifferenceHashCalculator>.Instance);

		var originalHash = sut.Calculate(original);
		var resizedHash = sut.Calculate(resized);
		var differentHash = sut.Calculate(different);

		originalHash.ShouldNotBeNull();
		resizedHash.ShouldNotBeNull();
		differentHash.ShouldNotBeNull();
		SimilarImageGrouper.Distance(originalHash.Value, resizedHash.Value).ShouldBeLessThanOrEqualTo(6);
		SimilarImageGrouper.Distance(originalHash.Value, differentHash.Value).ShouldBeGreaterThan(16);
	}

	/// <summary>
	/// 画像として読めないファイルは null を返すことを検証します。
	/// </summary>
	[Fact]
	public void Calculate_InvalidFile_ReturnsNull() {
		var path = Path.Combine(this._directory, "broken.jpg");
		File.WriteAllText(path, "not an image");

		new DifferenceHashCalculator(NullLogger<DifferenceHashCalculator>.Instance).Calculate(path).ShouldBeNull();
	}

	/// <summary>
	/// 縦方向のグラデーション（上が黒、下が白）を回転させた画像を作ります。
	/// </summary>
	private string CreateImage(string name, uint width, uint height, double degrees) {
		var path = Path.Combine(this._directory, name);
		using var image = new MagickImage("gradient:black-white", new MagickReadSettings { Width = height, Height = width });
		image.Rotate(degrees);
		image.Write(path);
		return path;
	}
}