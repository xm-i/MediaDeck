using ImageMagick;
using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="RawImageFile"/> と <see cref="ImageFileReader"/> の単体テスト。
/// </summary>
public sealed class RawImageFileTests : IDisposable {
	private const int RawWidth = 240;
	private const int RawHeight = 160;
	private const int PreviewWidth = 120;
	private const int PreviewHeight = 80;

	/// <summary>
	/// 圧縮方式の JPEG XL を表す値。DNG 1.7 で追加されたもので、ImageMagick の RAW 読み込みは、サイズは読めても現像できない。
	/// </summary>
	private const ushort JpegXlCompression = 52546;

	private readonly string _tempDir;

	/// <summary>
	/// テスト用の一時ディレクトリを初期化します。
	/// </summary>
	public RawImageFileTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_RawTests_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._tempDir);
	}

	/// <summary>
	/// テストで使用した一時ディレクトリを削除します。
	/// </summary>
	public void Dispose() {
		if (Directory.Exists(this._tempDir)) {
			TestFiles.DeleteDirectory(this._tempDir);
		}
	}

	/// <summary>
	/// 先頭の縮小画像やプレビューではなく、RAW 本体のサイズを、表示したときの向きで取得することを検証します。
	/// </summary>
	/// <param name="orientation">EXIF の画像方向</param>
	/// <param name="expectedWidth">取得される幅</param>
	/// <param name="expectedHeight">取得される高さ</param>
	[Theory]
	[InlineData(1, RawWidth, RawHeight)]
	[InlineData(3, RawWidth, RawHeight)]
	[InlineData(6, RawHeight, RawWidth)]
	[InlineData(8, RawHeight, RawWidth)]
	public void TryOpen_ReturnsDisplaySizeOfRawImage(ushort orientation, int expectedWidth, int expectedHeight) {
		var path = this.CreateDng("photo.dng", orientation);

		var raw = RawImageFile.TryOpen(path).ShouldNotBeNull();

		raw.Width.ShouldBe(expectedWidth);
		raw.Height.ShouldBe(expectedHeight);
	}

	/// <summary>
	/// アーカイブ内の RAW のように、メモリー上の内容からも、表示したときのサイズを取得することを検証します。
	/// </summary>
	[Fact]
	public void TryReadSize_ReturnsDisplaySizeOfRawImage() {
		var content = File.ReadAllBytes(this.CreateDng("photo.dng", orientation: 6));

		RawImageFile.TryReadSize(content, "photo.dng").ShouldBe((RawHeight, RawWidth));
	}

	/// <summary>
	/// RAW の拡張子ではない場合と、中身が RAW ではない場合は、サイズを返さないことを検証します。
	/// </summary>
	[Fact]
	public void TryReadSize_NotRaw_ReturnsNull() {
		var content = File.ReadAllBytes(this.CreateDng("photo.dng"));

		RawImageFile.TryReadSize(content, "photo.tif").ShouldBeNull();
		RawImageFile.TryReadSize("broken"u8.ToArray(), "photo.dng").ShouldBeNull();
	}

	/// <summary>
	/// 必要な大きさがプレビュー以下なら埋め込みプレビューを、それより大きければ現像した画像を使うことを検証します。
	/// </summary>
	/// <param name="requiredLongSide">必要な長辺の大きさ</param>
	/// <param name="usesPreview">プレビューが使われるか</param>
	[Theory]
	[InlineData(PreviewWidth, true)]
	[InlineData(PreviewWidth + 1, true)]
	[InlineData(PreviewWidth * 2, false)]
	[InlineData(10000, false)]
	public void CreateImage_UsesPreviewOnlyWhenLargeEnough(uint requiredLongSide, bool usesPreview) {
		var raw = RawImageFile.TryOpen(this.CreateDng("photo.dng")).ShouldNotBeNull();

		using var image = raw.CreateImage(requiredLongSide);

		image.Width.ShouldBe((uint)(usesPreview ? PreviewWidth : RawWidth));
		image.Height.ShouldBe((uint)(usesPreview ? PreviewHeight : RawHeight));
		IsRed(image).ShouldBe(usesPreview);
	}

	/// <summary>
	/// 縦向きの RAW で、プレビューにも RAW 本体の向きが反映され、現像した画像と同じ向きになることを検証します。
	/// </summary>
	/// <param name="requiredLongSide">必要な長辺の大きさ（プレビューを使う場合と、現像する場合）</param>
	[Theory]
	[InlineData(PreviewWidth)]
	[InlineData(RawWidth)]
	public void CreateImage_WithRotatedRaw_ReturnsImageThatCanBeOriented(uint requiredLongSide) {
		var raw = RawImageFile.TryOpen(this.CreateDng("photo.dng", orientation: 6)).ShouldNotBeNull();

		using var image = raw.CreateImage(requiredLongSide);
		image.AutoOrient();

		image.Height.ShouldBeGreaterThan(image.Width);
	}

	/// <summary>
	/// カメラがあらかじめ回転して記録したプレビューを、二重に回転しないことを検証します。
	/// </summary>
	[Fact]
	public void CreateImage_WithAlreadyRotatedPreview_DoesNotRotateTwice() {
		var path = Path.Combine(this._tempDir, "rotated.dng");
		TiffTestFile.WriteDng(path, RawWidth, RawHeight, orientation: 6, (CreateRedJpeg(PreviewHeight, PreviewWidth), PreviewHeight, PreviewWidth));
		var raw = RawImageFile.TryOpen(path).ShouldNotBeNull();

		using var image = raw.CreateImage(PreviewWidth);
		image.AutoOrient();

		IsRed(image).ShouldBeTrue();
		image.Width.ShouldBe((uint)PreviewHeight);
		image.Height.ShouldBe((uint)PreviewWidth);
	}

	/// <summary>
	/// プレビューが無い場合は、小さな画像が必要なときも現像した画像を使うことを検証します。
	/// </summary>
	[Fact]
	public void CreateImage_WithoutPreview_DevelopsRawImage() {
		var path = Path.Combine(this._tempDir, "no_preview.dng");
		TiffTestFile.WriteDng(path, RawWidth, RawHeight);
		var raw = RawImageFile.TryOpen(path).ShouldNotBeNull();

		using var image = raw.CreateImage(100);

		image.Width.ShouldBe((uint)RawWidth);
		image.Height.ShouldBe((uint)RawHeight);
	}

	/// <summary>
	/// サイズは読めても現像できない RAW（JPEG XL で圧縮された DNG など）では、必要な大きさより小さくてもプレビューを使うことを検証します。
	/// </summary>
	[Fact]
	public void CreateImage_WhenRawCannotBeDeveloped_FallsBackToPreview() {
		var path = Path.Combine(this._tempDir, "unsupported.dng");
		TiffTestFile.WriteDng(path, RawWidth, RawHeight, preview: (CreateRedJpeg(PreviewWidth, PreviewHeight), PreviewWidth, PreviewHeight), compression: JpegXlCompression);
		var raw = RawImageFile.TryOpen(path).ShouldNotBeNull();

		using var image = raw.CreateImage(RawWidth);

		raw.Width.ShouldBe(RawWidth);
		image.Width.ShouldBe((uint)PreviewWidth);
		IsRed(image).ShouldBeTrue();
	}

	/// <summary>
	/// RAW の拡張子ではないファイルと、RAW の拡張子でも中身が RAW ではないファイルは、RAW として開かないことを検証します。
	/// </summary>
	/// <param name="fileName">ファイル名</param>
	[Theory]
	[InlineData("photo.jpg")]
	[InlineData("photo.dng")]
	[InlineData("photo.NEF")]
	public void TryOpen_WhenContentIsNotRaw_ReturnsNull(string fileName) {
		var path = Path.Combine(this._tempDir, fileName);
		File.WriteAllBytes(path, CreateRedJpeg(30, 20));

		RawImageFile.TryOpen(path).ShouldBeNull();
	}

	/// <summary>
	/// 存在しないファイルを開こうとしても、例外にならないことを検証します。
	/// </summary>
	[Fact]
	public void TryOpen_WhenFileDoesNotExist_ReturnsNull() {
		RawImageFile.TryOpen(Path.Combine(this._tempDir, "missing.dng")).ShouldBeNull();
	}

	/// <summary>
	/// ImageMagick のファイル名の書式に使われる記号を含むファイル名でも、RAW を開けることを検証します。
	/// </summary>
	/// <param name="fileName">ファイル名</param>
	[Theory]
	[InlineData("写真 #1.dng")]
	[InlineData("a%d_%03d.dng")]
	[InlineData("b[0].dng")]
	[InlineData("@list.dng")]
	public void TryOpen_WithSpecialCharactersInFileName_OpensFile(string fileName) {
		var raw = RawImageFile.TryOpen(this.CreateDng(fileName)).ShouldNotBeNull();

		raw.Width.ShouldBe(RawWidth);
	}

	/// <summary>
	/// 中身が JPEG の <c>.dng</c>（一部のスマートフォンが作る）と通常の画像は、中身から形式を判定して読み込むことを検証します。
	/// </summary>
	/// <param name="fileName">ファイル名</param>
	[Theory]
	[InlineData("photo.jpg")]
	[InlineData("photo.dng")]
	public void ImageFileReader_WhenContentIsNotRaw_ReadsImageByContent(string fileName) {
		var path = Path.Combine(this._tempDir, fileName);
		File.WriteAllBytes(path, CreateRedJpeg(30, 20));

		using var image = ImageFileReader.Open(path, 10);

		image.Width.ShouldBe(30u);
		image.Height.ShouldBe(20u);
	}

	/// <summary>
	/// RAW ファイルから大きいサムネイルを作るときも、向きが直り、プレビューで足りない場合は現像されることを検証します。
	/// </summary>
	/// <param name="maxSize">長辺の上限</param>
	/// <param name="expectedWidth">作成される幅</param>
	/// <param name="expectedHeight">作成される高さ</param>
	[Theory]
	[InlineData(60, 40, 60)]
	[InlineData(210, 140, 210)]
	public void CreateThumbnailsFromFile_WithRaw_CreatesOrientedThumbnail(uint maxSize, int expectedWidth, int expectedHeight) {
		var bytes = ThumbnailImageUtility.CreateThumbnailsFromFile(this.CreateDng("photo.dng", orientation: 6), 30, maxSize).Large.ShouldNotBeNull();

		var info = new MagickImageInfo(bytes);
		info.Width.ShouldBe((uint)expectedWidth);
		info.Height.ShouldBe((uint)expectedHeight);
	}

	private string CreateDng(string fileName, ushort orientation = 1) {
		var path = Path.Combine(this._tempDir, fileName);
		TiffTestFile.WriteDng(path, RawWidth, RawHeight, orientation, (CreateRedJpeg(PreviewWidth, PreviewHeight), PreviewWidth, PreviewHeight));
		return path;
	}

	private static byte[] CreateRedJpeg(int width, int height) {
		using var image = new MagickImage(MagickColors.Red, (uint)width, (uint)height);
		image.Format = MagickFormat.Jpeg;
		return image.ToByteArray();
	}

	/// <summary>
	/// 中央の色が赤（プレビューの色）かどうかを判定します。
	/// </summary>
	private static bool IsRed(MagickImage image) {
		using var pixels = image.GetPixels();
		var color = pixels.GetPixel((int)image.Width / 2, (int)image.Height / 2).ToColor().ShouldNotBeNull();
		return color.R > Quantum.Max * 0.8 && color.G < Quantum.Max * 0.2 && color.B < Quantum.Max * 0.2;
	}
}