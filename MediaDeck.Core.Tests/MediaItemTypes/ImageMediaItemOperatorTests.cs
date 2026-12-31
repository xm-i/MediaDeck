using System.Buffers.Binary;
using System.IO.Compression;
using ImageMagick;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Image.Models;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ImageMediaItemOperator"/> の単体テスト。
/// </summary>
public sealed class ImageMediaItemOperatorTests : IDisposable {
	private readonly string _tempDir;
	private readonly SqliteConnection _connection;
	private readonly DbContextOptions<MediaDeckDbContext> _dbOptions;
	private readonly ServiceProvider _serviceProvider;
	private readonly ImageMediaItemOperator _sut;

	/// <summary>
	/// テスト用の一時ディレクトリ・インメモリSQLite・モック依存関係を初期化します。
	/// </summary>
	public ImageMediaItemOperatorTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_ImageTests_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._tempDir);

		this._connection = new SqliteConnection("DataSource=:memory:");
		this._connection.Open();
		this._dbOptions = new DbContextOptionsBuilder<MediaDeckDbContext>()
			.UseSqlite(this._connection)
			.Options;
		using (var db = new MediaDeckDbContext(this._dbOptions)) {
			db.Database.EnsureCreated();
		}

		var services = new ServiceCollection();
		services.AddSingleton<PathConfigModel>();
		services.AddSingleton<ExecutionConfigModel>();
		services.AddTransient<ExtensionObjectModel>();
		services.AddSingleton<ScanConfigModel>();
		services.AddSingleton<ThumbnailConfigModel>();
		services.AddSingleton<SearchConfigModel>();
		services.AddSingleton<EnvironmentConfigModel>();
		services.AddSingleton<UiConfigModel>();
		services.AddSingleton<WebViewerConfigModel>();
		services.AddSingleton<DisplayItemsConfigModel>();
		services.AddSingleton<FolderManagerConfigModel>();
		services.AddSingleton<SearchDefinitionsConfigModel>();
		services.AddSingleton<LanguageConfigModel>();
		services.AddSingleton<IStringProvider, StubStringProvider>();
		services.AddSingleton<ConfigModel>();
		services.AddTransient<SortObject>(sp => new SortObject(sp));
		services.AddTransient<SortItemObject>();
		this._serviceProvider = services.BuildServiceProvider();

		var config = this._serviceProvider.GetRequiredService<ConfigModel>();

		var filePathService = new Mock<IFilePathService>();
		filePathService
			.Setup(x => x.GetThumbnailRelativeFilePath(It.IsAny<byte[]>()))
			.Returns(() => $"{Guid.NewGuid():N}.jpg");
		filePathService
			.Setup(x => x.GetThumbnailAbsoluteFilePath(It.IsAny<string>()))
			.Returns<string>(rel => Path.Combine(this._tempDir, "thumbs", rel));

		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory
			.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => Task.FromResult(new MediaDeckDbContext(this._dbOptions)));

		var hashService = new Mock<IFileHashUpdaterService>();

		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<MediaItem?>>>(), It.IsAny<CancellationToken>()))
			.Returns((Func<CancellationToken, Task<MediaItem?>> op, CancellationToken ct) => op(ct));

		var logger = new Mock<ILogger<ImageMediaItemOperator>>();

		this._sut = new ImageMediaItemOperator(
			filePathService.Object,
			config,
			dbFactory.Object,
			hashService.Object,
			coordinator.Object,
			logger.Object);
	}

	/// <summary>
	/// テストで使用したリソースを解放します。
	/// </summary>
	public void Dispose() {
		this._serviceProvider.Dispose();
		this._connection.Dispose();
		if (Directory.Exists(this._tempDir)) {
			TestFiles.DeleteDirectory(this._tempDir);
		}
	}

	private string CreateJpegWithGps(string fileName) {
		var path = Path.Combine(this._tempDir, fileName);
		using var image = new MagickImage(MagickColors.Blue, 1, 1) { Format = MagickFormat.Jpg };
		var profile = new ExifProfile();
		profile.SetValue(ExifTag.GPSLatitudeRef, "N");
		profile.SetValue(ExifTag.GPSLatitude, [new Rational(35, 1), new Rational(40, 1), new Rational(52, 1)]);
		profile.SetValue(ExifTag.GPSLongitudeRef, "E");
		profile.SetValue(ExifTag.GPSLongitude, [new Rational(139, 1), new Rational(46, 1), new Rational(0, 1)]);
		image.SetProfile(profile);
		image.Write(path);
		return path;
	}

	/// <summary>
	/// EXIF の画像方向で横倒しになっている写真が、表示したときの幅と高さで登録されることを検証します（#382）。
	/// </summary>
	/// <param name="format">画像の形式</param>
	/// <param name="orientation">EXIF の画像方向</param>
	/// <param name="expectedWidth">登録される幅</param>
	/// <param name="expectedHeight">登録される高さ</param>
	[Theory]
	[InlineData(MagickFormat.Jpeg, 1, 4, 2)]
	[InlineData(MagickFormat.Jpeg, 3, 4, 2)]
	[InlineData(MagickFormat.Jpeg, 5, 2, 4)]
	[InlineData(MagickFormat.Jpeg, 6, 2, 4)]
	[InlineData(MagickFormat.Jpeg, 8, 2, 4)]
	[InlineData(MagickFormat.Png, 1, 4, 2)]
	[InlineData(MagickFormat.Png, 6, 2, 4)]
	[InlineData(MagickFormat.WebP, 1, 4, 2)]
	[InlineData(MagickFormat.WebP, 6, 2, 4)]
	public async Task RegisterMediaItemAsync_WithExifOrientation_StoresDisplaySize(MagickFormat format, ushort orientation, int expectedWidth, int expectedHeight) {
		var path = Path.Combine(this._tempDir, $"photo.{format}");
		using (var image = new MagickImage(MagickColors.Blue, 4, 2) { Format = format }) {
			// 書き出しのときに画像の向きで EXIF が上書きされるため、両方に設定する
			var profile = new ExifProfile();
			profile.SetValue(ExifTag.Orientation, orientation);
			image.SetProfile(profile);
			image.Orientation = (Orientation)orientation;
			image.Write(path);
		}

		var item = (await this._sut.RegisterMediaItemAsync(path)).ShouldNotBeNull();

		item.Width.ShouldBe(expectedWidth);
		item.Height.ShouldBe(expectedHeight);
	}

	/// <summary>
	/// 中身から形式を判定できないアイコンと TGA も、サムネイルが作られ、大きさが登録されることを検証します。
	/// 大きさの違う画像が入っているアイコンは、最も大きいものを使います。
	/// </summary>
	/// <param name="fileName">ファイル名</param>
	/// <param name="sizes">入れる画像の一辺の長さ</param>
	/// <param name="expectedSize">登録される幅と高さ</param>
	[Theory]
	[InlineData("icon.ico", new[] { 16, 256, 48 }, 256)]
	[InlineData("ICON.ICO", new[] { 32, 16 }, 32)]
	[InlineData("texture.tga", new[] { 64 }, 64)]
	public async Task RegisterMediaItemAsync_WithoutFormatSignature_UsesExtension(string fileName, int[] sizes, int expectedSize) {
		var path = Path.Combine(this._tempDir, fileName);
		using (var images = new MagickImageCollection()) {
			foreach (var size in sizes) {
				images.Add(new MagickImage(size == expectedSize ? MagickColors.Blue : MagickColors.Red, (uint)size, (uint)size));
			}
			images.Write(path);
		}

		var item = (await this._sut.RegisterMediaItemAsync(path)).ShouldNotBeNull();

		(item.Width, item.Height).ShouldBe((expectedSize, expectedSize));
		using var thumbnail = new MagickImage(Path.Combine(this._tempDir, "thumbs", item.ThumbnailFileName.ShouldNotBeNull()));
		using var pixels = thumbnail.GetPixels();
		pixels.GetPixel(5, 5).ToColor().ShouldNotBeNull().FuzzyEquals(MagickColors.Blue, new Percentage(5)).ShouldBeTrue();
	}

	/// <summary>
	/// 拡張子を .ico に変えただけの PNG も、中身から形式を判定して読み込まれることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_PngNamedAsIcon_ReadsByContent() {
		var path = Path.Combine(this._tempDir, "renamed.ico");
		using (var image = new MagickImage(MagickColors.Blue, 40, 20) { Format = MagickFormat.Png }) {
			File.WriteAllBytes(path, image.ToByteArray());
		}

		var item = (await this._sut.RegisterMediaItemAsync(path)).ShouldNotBeNull();

		(item.Width, item.Height).ShouldBe((40, 20));
		item.ThumbnailFileName.ShouldNotBeNull();
	}

	/// <summary>
	/// 同一 GPS 座標を持つ複数画像を登録した際、Positions レコードが重複追加されず既存レコードが再利用されることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WithSameGpsCoordinates_ShouldReuseExistingPosition() {
		var img1Path = this.CreateJpegWithGps("img1.jpg");
		var img2Path = this.CreateJpegWithGps("img2.jpg");

		var item1 = await this._sut.RegisterMediaItemAsync(img1Path);
		item1.ShouldNotBeNull();
		item1.MediaType.ShouldBe(MediaType.Image);
		item1.Latitude.ShouldNotBeNull();
		item1.Longitude.ShouldNotBeNull();

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.Positions.CountAsync()).ShouldBe(1);
		}

		var item2 = await this._sut.RegisterMediaItemAsync(img2Path);
		item2.ShouldNotBeNull();

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			(await db.MediaItems.CountAsync()).ShouldBe(2);
			(await db.Positions.CountAsync()).ShouldBe(1);
		}
	}

	/// <summary>
	/// 画像登録時に逆ジオコーディング結果が <c>Positions</c> および <c>PositionAddresses</c>（昇順）に保存され、
	/// 同一座標 2 枚目の登録では逆ジオコーディングが再実行されないこと、および検索条件でヒットすることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_SavesGeocodingResult_AndSkipsSecondLookupForSameCoordinate() {
		var geocodingService = new Mock<IReverseGeocodingService>();
		geocodingService
			.Setup(x => x.ReverseGeocodeAsync(It.IsAny<double>(), It.IsAny<double>(), null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new ReverseGeocodingResult(
				"日本 東京 千代田区",
				[
					new ReverseGeocodingAddress("country", "日本"),
					new ReverseGeocodingAddress("region", "東京"),
					new ReverseGeocodingAddress("locality", "千代田区"),
				],
				IsFallback: false));

		var sut = this.CreateOperator(this.CreateFilePathServiceMock().Object, CreatePassThroughCoordinator(), geocodingService.Object);
		var img1Path = this.CreateJpegWithGps("geo1.jpg");
		var img2Path = this.CreateJpegWithGps("geo2.jpg");

		(await sut.RegisterMediaItemAsync(img1Path)).ShouldNotBeNull();
		(await sut.RegisterMediaItemAsync(img2Path)).ShouldNotBeNull();

		geocodingService.Verify(
			x => x.ReverseGeocodeAsync(It.IsAny<double>(), It.IsAny<double>(), null, It.IsAny<CancellationToken>()),
			Times.Once);

		await using var db = new MediaDeckDbContext(this._dbOptions);
		var position = await db.Positions.Include(p => p.Addresses).SingleAsync();
		position.IsAcquired.ShouldBeTrue();
		position.DisplayName.ShouldBe("日本 東京 千代田区");
		position.Addresses.OrderBy(a => a.SequenceNumber).Select(a => (a.SequenceNumber, a.Type, a.Name)).ShouldBe([
			(0, "country", "日本"),
			(1, "region", "東京"),
			(2, "locality", "千代田区"),
		]);

		var wordCondition = new MediaDeck.Core.Models.Files.SearchConditions.WordSearchCondition { Word = "千代田区" };
		(await db.MediaItems.Where(wordCondition.WherePredicate!).CountAsync()).ShouldBe(2);

		var root = new MediaDeck.Core.Models.Maps.Address([position]);
		var localityNode = root.Children.Single().Children.Single().Children.Single();
		var addressCondition = new MediaDeck.Core.Models.Files.SearchConditions.AddressSearchCondition { Address = localityNode };
		(await db.MediaItems.Where(addressCondition.WherePredicate!).CountAsync()).ShouldBe(2);
	}

	/// <summary>
	/// 初回 <c>geocoding.db</c> 未配置（<see langword="null"/>）で未取得として保存された座標に対し、
	/// 2 枚目の登録時に結果が補完されること、および該当なし（空結果）は取得済みとして保存されることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_BackfillsUnacquiredPosition_AndMarksNoHitAsAcquired() {
		var geocodingService = new Mock<IReverseGeocodingService>();
		geocodingService
			.SetupSequence(x => x.ReverseGeocodeAsync(It.IsAny<double>(), It.IsAny<double>(), null, It.IsAny<CancellationToken>()))
			.ReturnsAsync((ReverseGeocodingResult?)null)
			.ReturnsAsync(new ReverseGeocodingResult(null, [], IsFallback: false));

		var sut = this.CreateOperator(this.CreateFilePathServiceMock().Object, CreatePassThroughCoordinator(), geocodingService.Object);
		var img1Path = this.CreateJpegWithGps("backfill1.jpg");
		var img2Path = this.CreateJpegWithGps("backfill2.jpg");

		(await sut.RegisterMediaItemAsync(img1Path)).ShouldNotBeNull();
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var position = await db.Positions.SingleAsync();
			position.IsAcquired.ShouldBeFalse();
			position.DisplayName.ShouldBeNull();
		}

		(await sut.RegisterMediaItemAsync(img2Path)).ShouldNotBeNull();
		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var position = await db.Positions.Include(p => p.Addresses).SingleAsync();
			position.IsAcquired.ShouldBeTrue();
			position.DisplayName.ShouldBeNull();
			position.Addresses.ShouldBeEmpty();
		}

		geocodingService.Verify(
			x => x.ReverseGeocodeAsync(It.IsAny<double>(), It.IsAny<double>(), null, It.IsAny<CancellationToken>()),
			Times.Exactly(2));
	}

	/// <summary>
	/// <c>CreateLargeThumbnail = true</c> の場合でも画像アイテムは大きいサムネイルを作成せず <c>LargeThumbnailSize</c> が <c>null</c> であることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_EvenWhenCreateLargeThumbnailEnabled_ShouldNotSetLargeThumbnailSize() {
		var config = this._serviceProvider.GetRequiredService<ConfigModel>();
		config.ThumbnailConfig.CreateLargeThumbnail.Value = true;
		var imgPath = this.CreateJpegWithGps("no_large_for_image.jpg");

		var item = await this._sut.RegisterMediaItemAsync(imgPath);

		item.ShouldNotBeNull();
		item.LargeThumbnailSize.ShouldBeNull();
	}

	/// <summary>
	/// 登録処理がファイル全体をメモリへ複製せずにサムネイル・メタデータを取得し、終了後にファイルのハンドルを解放していることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_ShouldCreateThumbnailAndMetadataAndReleaseFile() {
		var path = Path.Combine(this._tempDir, "plain.png");
		using (var image = new MagickImage(MagickColors.Orange, 300, 200)) {
			image.Write(path, MagickFormat.Png);
		}

		var item = await this._sut.RegisterMediaItemAsync(path);

		item.ShouldNotBeNull();
		item.ThumbnailFileName.ShouldNotBeNull();
		File.Exists(Path.Combine(this._tempDir, "thumbs", item.ThumbnailFileName)).ShouldBeTrue();
		item.Width.ShouldBe(300);
		item.Height.ShouldBe(200);

		// ハンドルが残っていれば削除に失敗する
		TestFiles.Delete(path);
		File.Exists(path).ShouldBeFalse();
	}

	/// <summary>
	/// リソース上限を適用すると、幅が上限を超える画像のサムネイル生成が例外で打ち切られることを検証します。
	/// 登録処理ではこの例外を捕捉し、サムネイルなしで登録を続ける。
	/// </summary>
	[Fact]
	public void CreateThumbnail_WhenImageExceedsResourceLimit_ShouldThrow() {
		ImageMagickResourceLimiter.Apply();
		using var stream = new MemoryStream(CreateBlackPng(ImageMagickResourceLimiter.MaxImageDimension + 1, 1));

		Should.Throw<MagickException>(() => this._sut.CreateThumbnail(stream, 100, 100));
	}

	/// <summary>
	/// リソース上限を適用しても、上限以内の画像はサムネイルを生成できることを検証します。
	/// </summary>
	[Fact]
	public void CreateThumbnail_WhenImageWithinResourceLimit_ShouldSucceed() {
		ImageMagickResourceLimiter.Apply();
		using var stream = new MemoryStream(CreateBlackPng(2000, 1));

		var bytes = this._sut.CreateThumbnail(stream, 100, 100);

		bytes.ShouldNotBeEmpty();
	}

	/// <summary>
	/// メタデータの解析に対応していない形式（JPEG 2000）でも、サイズを ImageMagick で取得して登録できることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WhenMetadataUnsupported_ShouldRegisterWithImageSize() {
		var path = Path.Combine(this._tempDir, "unsupported.jp2");
		using (var image = new MagickImage(MagickColors.Purple, 50, 40)) {
			image.Write(path, MagickFormat.Jp2);
		}

		var item = await this._sut.RegisterMediaItemAsync(path);

		item.ShouldNotBeNull();
		item.Width.ShouldBe(50);
		item.Height.ShouldBe(40);
		item.Metadata.ShouldBeNull();
		item.Latitude.ShouldBeNull();
	}

	/// <summary>
	/// TIFF の撮影情報・位置情報と、表示したときの幅と高さが登録されることを検証します。
	/// </summary>
	/// <param name="orientation">EXIF の画像方向</param>
	/// <param name="expectedWidth">登録される幅</param>
	/// <param name="expectedHeight">登録される高さ</param>
	[Theory]
	[InlineData(1, 50, 40)]
	[InlineData(6, 40, 50)]
	public async Task RegisterMediaItemAsync_WithTiff_StoresCaptureInfoAndDisplaySize(ushort orientation, int expectedWidth, int expectedHeight) {
		var path = Path.Combine(this._tempDir, "scan.tif");
		TiffTestFile.WriteTiff(path, 50, 40, orientation);

		var item = (await this._sut.RegisterMediaItemAsync(path)).ShouldNotBeNull();

		item.Width.ShouldBe(expectedWidth);
		item.Height.ShouldBe(expectedHeight);
		ShouldHaveTestCaptureInfo(item);
	}

	/// <summary>
	/// 複数の画像が入った TIFF では、最初の画像のサイズが登録されることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WithMultiPageTiff_StoresSizeOfFirstPage() {
		var path = Path.Combine(this._tempDir, "pages.tif");
		using (var pages = new MagickImageCollection { new MagickImage(MagickColors.Red, 30, 20), new MagickImage(MagickColors.Blue, 300, 200) }) {
			pages.Write(path, MagickFormat.Tiff);
		}

		var item = (await this._sut.RegisterMediaItemAsync(path)).ShouldNotBeNull();

		item.Width.ShouldBe(30);
		item.Height.ShouldBe(20);
	}

	/// <summary>
	/// RAW の撮影情報・位置情報と、縮小画像ではなく本体の幅と高さが登録され、サムネイルが作成されることを検証します。
	/// </summary>
	/// <param name="orientation">EXIF の画像方向</param>
	/// <param name="expectedWidth">登録される幅</param>
	/// <param name="expectedHeight">登録される高さ</param>
	[Theory]
	[InlineData(1, 240, 160)]
	[InlineData(8, 160, 240)]
	public async Task RegisterMediaItemAsync_WithRaw_StoresCaptureInfoAndDisplaySize(ushort orientation, int expectedWidth, int expectedHeight) {
		var path = Path.Combine(this._tempDir, "photo.dng");
		TiffTestFile.WriteDng(path, 240, 160, orientation);

		var item = (await this._sut.RegisterMediaItemAsync(path)).ShouldNotBeNull();

		item.Width.ShouldBe(expectedWidth);
		item.Height.ShouldBe(expectedHeight);
		item.IsInvalid.ShouldBeFalse();
		ShouldHaveTestCaptureInfo(item);
		var thumbnail = new MagickImageInfo(Path.Combine(this._tempDir, "thumbs", item.ThumbnailFileName.ShouldNotBeNull()));
		(thumbnail.Width > thumbnail.Height).ShouldBe(expectedWidth > expectedHeight);

		// ハンドルが残っていれば削除に失敗する
		TestFiles.Delete(path);
	}

	/// <summary>
	/// 中身が JPEG の <c>.dng</c>（一部のスマートフォンが作る）も、JPEG として登録できることを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WhenRawExtensionHasJpegContent_RegistersAsJpeg() {
		var path = Path.Combine(this._tempDir, "phone.dng");
		using (var image = new MagickImage(MagickColors.Green, 60, 40)) {
			image.Write(path, MagickFormat.Jpeg);
		}

		var item = (await this._sut.RegisterMediaItemAsync(path)).ShouldNotBeNull();

		item.Width.ShouldBe(60);
		item.Height.ShouldBe(40);
		item.ThumbnailFileName.ShouldNotBeNull();
	}

	/// <summary>
	/// <see cref="TiffTestFile"/> で作成したファイルの撮影情報と位置情報が登録されていることを検証します。
	/// </summary>
	private static void ShouldHaveTestCaptureInfo(MediaItem item) {
		item.TakenTime.ShouldBe(TiffTestFile.TakenTime);
		item.CameraMake.ShouldBe(TiffTestFile.Make);
		item.CameraModel.ShouldBe(TiffTestFile.Model);
		item.LensModel.ShouldBe(TiffTestFile.LensModel);
		item.Latitude.ShouldNotBeNull().ShouldBe(35.5, 0.0001);
		item.Longitude.ShouldNotBeNull().ShouldBe(139.75, 0.0001);
	}

	/// <summary>
	/// 幅が 65535 を超える画像でもメタデータの幅が正しく取得されることを検証します（16 ビット整数での取得による例外の回帰テスト）。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WhenWidthExceedsUInt16_ShouldKeepActualWidth() {
		const uint width = 70000;
		var path = Path.Combine(this._tempDir, "wide.png");
		File.WriteAllBytes(path, CreateBlackPng(width, 1));

		var item = await this._sut.RegisterMediaItemAsync(path);

		item.ShouldNotBeNull();
		item.Width.ShouldBe((int)width);
		item.Height.ShouldBe(1);
		item.Metadata.ShouldNotBeNull();
	}

	/// <summary>
	/// ImageMagick を使わずに、指定サイズの黒い RGB の PNG を組み立てます。
	/// </summary>
	/// <summary>
	/// 事前確認の後に同じパスが並行して登録された場合、null を返し、作成したサムネイルを削除することを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WhenRegisteredConcurrently_ShouldDeleteCreatedThumbnail() {
		var imagePath = this.CreateJpegWithGps("concurrent.jpg");
		var filePathService = this.CreateFilePathServiceMock();
		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<MediaItem?>>>(), It.IsAny<CancellationToken>()))
			.Returns(async (Func<CancellationToken, Task<MediaItem?>> op, CancellationToken ct) => {
				// 書き込みの直前に別の登録処理が同じパスを登録した状況を再現する
				await using (var db = new MediaDeckDbContext(this._dbOptions)) {
					db.MediaItems.Add(new MediaItem { MediaType = MediaType.Image, FilePath = imagePath, DirectoryPath = this._tempDir, Description = string.Empty, IsUnderFolderGroup = false });
					await db.SaveChangesAsync(ct);
				}
				return await op(ct);
			});
		var sut = this.CreateOperator(filePathService.Object, coordinator.Object);

		var result = await sut.RegisterMediaItemAsync(imagePath);

		result.ShouldBeNull();
		filePathService.Verify(x => x.DeleteThumbnailFiles(It.Is<string?>(rel => rel != null), It.IsAny<int>(), It.IsAny<int?>()), Times.Once);
	}

	/// <summary>
	/// DB への追加に失敗した場合、例外を送出し、作成したサムネイルを削除することを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterMediaItemAsync_WhenInsertFails_ShouldDeleteCreatedThumbnailAndThrow() {
		var imagePath = this.CreateJpegWithGps("insert-failure.jpg");
		var filePathService = this.CreateFilePathServiceMock();
		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<MediaItem?>>>(), It.IsAny<CancellationToken>()))
			.ThrowsAsync(new InvalidOperationException("database is locked"));
		var sut = this.CreateOperator(filePathService.Object, coordinator.Object);

		await Should.ThrowAsync<InvalidOperationException>(() => sut.RegisterMediaItemAsync(imagePath));

		filePathService.Verify(x => x.DeleteThumbnailFiles(It.Is<string?>(rel => rel != null), It.IsAny<int>(), It.IsAny<int?>()), Times.Once);
	}

	/// <summary>
	/// 破損した画像ファイルでは登録時に例外が送出され、フォールバック登録でエラー状態になり、
	/// 修復後の再解析でユーザーデータを保持したまま正常状態へ復帰することを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterFallbackAndReanalyze_WithCorruptedThenRepairedImage_ShouldRecover() {
		var imagePath = Path.Combine(this._tempDir, "broken.png");
		await File.WriteAllBytesAsync(imagePath, [0x00, 0x01, 0x02, 0x03]);

		var hashService = new Mock<IFileHashUpdaterService>();
		var filePathService = this.CreateFilePathServiceMock();
		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<MediaItem?>>>(), It.IsAny<CancellationToken>()))
			.Returns((Func<CancellationToken, Task<MediaItem?>> op, CancellationToken ct) => op(ct));
		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory
			.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => Task.FromResult(new MediaDeckDbContext(this._dbOptions)));
		var sut = new ImageMediaItemOperator(
			filePathService.Object,
			this._serviceProvider.GetRequiredService<ConfigModel>(),
			dbFactory.Object,
			hashService.Object,
			coordinator.Object,
			new Mock<ILogger<ImageMediaItemOperator>>().Object);

		var ex = await Should.ThrowAsync<Exception>(() => sut.RegisterMediaItemAsync(imagePath));

		var fallback = await sut.RegisterFallbackErrorItemAsync(imagePath, ex);
		fallback.ShouldNotBeNull();
		fallback.HealthStatus.ShouldBe(FileHealthStatus.ReadError);
		fallback.ErrorMessage.ShouldNotBeNullOrWhiteSpace();
		hashService.Verify(x => x.EnqueueHashUpdate(It.IsAny<long>()), Times.Never);

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var entity = await db.MediaItems.SingleAsync(x => x.MediaItemId == fallback.MediaItemId);
			entity.Rate = 4;
			entity.Description = "KeepMe";
			await db.SaveChangesAsync();
		}

		await File.WriteAllBytesAsync(imagePath, CreateBlackPng(12, 8));
		filePathService.Invocations.Clear();

		var reanalyzed = await sut.ReanalyzeMediaItemAsync(fallback.MediaItemId);

		reanalyzed.ShouldNotBeNull();
		reanalyzed.HealthStatus.ShouldBe(FileHealthStatus.Normal);
		reanalyzed.ErrorMessage.ShouldBeNull();
		reanalyzed.Width.ShouldBe(12);
		reanalyzed.Height.ShouldBe(8);
		reanalyzed.Rate.ShouldBe(4);
		reanalyzed.Description.ShouldBe("KeepMe");
		// 読み込みエラーで登録したときはサムネイルが無いため、再解析で作る
		reanalyzed.ThumbnailFileName.ShouldNotBeNull();
		reanalyzed.ThumbnailSize.ShouldBeGreaterThan(0);
		filePathService.Verify(x => x.GetThumbnailRelativeFilePath(It.IsAny<byte[]>()), Times.Once);
		filePathService.Verify(x => x.DeleteThumbnailFiles(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int?>()), Times.Never);
		hashService.Verify(x => x.EnqueueHashUpdate(fallback.MediaItemId), Times.Once);
	}

	/// <summary>
	/// 既にサムネイルを持つ正常画像を差し替えて再解析した際、解像度やファイルサイズは更新される一方で、
	/// 既存のサムネイル情報と実ファイルが保持され、再生成も削除も行われないことを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeMediaItemAsync_WithExistingThumbnail_UpdatesMetadataAndPreservesThumbnail() {
		var imagePath = Path.Combine(this._tempDir, "existing_thumb.png");
		await File.WriteAllBytesAsync(imagePath, CreateBlackPng(10, 8));

		var filePathService = this.CreateFilePathServiceMock();
		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<MediaItem?>>>(), It.IsAny<CancellationToken>()))
			.Returns((Func<CancellationToken, Task<MediaItem?>> op, CancellationToken ct) => op(ct));
		var sut = this.CreateOperator(filePathService.Object, coordinator.Object);

		var registered = await sut.RegisterMediaItemAsync(imagePath);
		registered.ShouldNotBeNull();
		var originalThumb = registered.ThumbnailFileName.ShouldNotBeNull();
		var originalThumbPath = Path.Combine(this._tempDir, "thumbs", originalThumb);
		var originalThumbBytes = await File.ReadAllBytesAsync(originalThumbPath);

		await using (var db = new MediaDeckDbContext(this._dbOptions)) {
			var entity = await db.MediaItems.SingleAsync(x => x.MediaItemId == registered.MediaItemId);
			entity.ThumbnailSize = 240;
			entity.LargeThumbnailSize = 1024;
			entity.IsAutoGeneratedThumbnail = false;
			await db.SaveChangesAsync();
		}

		// 解像度・サイズの異なる画像へ差し替える
		var replacedBytes = CreateBlackPng(24, 16);
		await File.WriteAllBytesAsync(imagePath, replacedBytes);
		filePathService.Invocations.Clear();

		var reanalyzed = await sut.ReanalyzeMediaItemAsync(registered.MediaItemId);

		reanalyzed.ShouldNotBeNull();
		reanalyzed.HealthStatus.ShouldBe(FileHealthStatus.Normal);
		reanalyzed.Width.ShouldBe(24);
		reanalyzed.Height.ShouldBe(16);
		reanalyzed.FileSize.ShouldBe(replacedBytes.Length);
		reanalyzed.ThumbnailFileName.ShouldBe(originalThumb);
		reanalyzed.ThumbnailSize.ShouldBe(240);
		reanalyzed.LargeThumbnailSize.ShouldBe(1024);
		reanalyzed.IsAutoGeneratedThumbnail.ShouldBeFalse();
		File.Exists(originalThumbPath).ShouldBeTrue();
		(await File.ReadAllBytesAsync(originalThumbPath)).ShouldBe(originalThumbBytes);
		filePathService.Verify(x => x.GetThumbnailRelativeFilePath(It.IsAny<byte[]>()), Times.Never);
		filePathService.Verify(x => x.DeleteThumbnailFiles(It.IsAny<string?>(), It.IsAny<int>(), It.IsAny<int?>()), Times.Never);
	}

	/// <summary>
	/// 再解析で読み込めなかったときは、エラー状態として記録するとともに、原因の例外をエラーとしてログへ残すことを検証します。
	/// </summary>
	[Fact]
	public async Task ReanalyzeMediaItemAsync_WhenStillBroken_MarksReadErrorAndLogsError() {
		var imagePath = Path.Combine(this._tempDir, "still_broken.png");
		await File.WriteAllBytesAsync(imagePath, [0x00, 0x01, 0x02, 0x03]);

		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<MediaItem?>>>(), It.IsAny<CancellationToken>()))
			.Returns((Func<CancellationToken, Task<MediaItem?>> op, CancellationToken ct) => op(ct));
		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory
			.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => Task.FromResult(new MediaDeckDbContext(this._dbOptions)));
		var logger = new Mock<ILogger<ImageMediaItemOperator>>();
		var sut = new ImageMediaItemOperator(
			this.CreateFilePathServiceMock().Object,
			this._serviceProvider.GetRequiredService<ConfigModel>(),
			dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			coordinator.Object,
			logger.Object);
		var fallback = await sut.RegisterFallbackErrorItemAsync(imagePath, new InvalidDataException("broken"));
		fallback.ShouldNotBeNull();

		var reanalyzed = await sut.ReanalyzeMediaItemAsync(fallback.MediaItemId);

		reanalyzed.ShouldNotBeNull();
		reanalyzed.HealthStatus.ShouldBe(FileHealthStatus.ReadError);
		logger.Verify(x => x.Log(
			LogLevel.Error,
			It.IsAny<EventId>(),
			It.Is<It.IsAnyType>((state, _) => $"{state}".Contains("Failed to reanalyze file") && $"{state}".Contains(imagePath)),
			It.IsNotNull<Exception>(),
			It.IsAny<Func<It.IsAnyType, Exception?, string>>()), Times.Once);
	}

	/// <summary>
	/// 一時ディレクトリにサムネイルを作成するファイルパスサービスのモックを作成します。
	/// </summary>
	private Mock<IFilePathService> CreateFilePathServiceMock() {
		var filePathService = new Mock<IFilePathService>();
		filePathService
			.Setup(x => x.GetThumbnailRelativeFilePath(It.IsAny<byte[]>()))
			.Returns(() => $"{Guid.NewGuid():N}.jpg");
		filePathService
			.Setup(x => x.GetThumbnailAbsoluteFilePath(It.IsAny<string>()))
			.Returns<string>(rel => Path.Combine(this._tempDir, "thumbs", rel));
		return filePathService;
	}

	/// <summary>
	/// 指定したファイルパスサービスと書き込みコーディネーターでテスト対象を作成します。
	/// </summary>
	private ImageMediaItemOperator CreateOperator(
		IFilePathService filePathService,
		IDatabaseWriteCoordinator coordinator,
		IReverseGeocodingService? reverseGeocodingService = null) {
		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory
			.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>()))
			.Returns(() => Task.FromResult(new MediaDeckDbContext(this._dbOptions)));
		return new ImageMediaItemOperator(
			filePathService,
			this._serviceProvider.GetRequiredService<ConfigModel>(),
			dbFactory.Object,
			new Mock<IFileHashUpdaterService>().Object,
			coordinator,
			new Mock<ILogger<ImageMediaItemOperator>>().Object,
			reverseGeocodingService);
	}

	private static IDatabaseWriteCoordinator CreatePassThroughCoordinator() {
		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<MediaItem?>>>(), It.IsAny<CancellationToken>()))
			.Returns((Func<CancellationToken, Task<MediaItem?>> op, CancellationToken ct) => op(ct));
		return coordinator.Object;
	}

	private static byte[] CreateBlackPng(uint width, uint height) {
		using var output = new MemoryStream();
		output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

		var header = new byte[13];
		BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(0, 4), width);
		BinaryPrimitives.WriteUInt32BigEndian(header.AsSpan(4, 4), height);
		header[8] = 8; // ビット深度
		header[9] = 2; // RGB
		WritePngChunk(output, "IHDR", header);

		using (var compressed = new MemoryStream()) {
			using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true)) {
				// 各行はフィルター種別 (0) と RGB 3 バイト × 幅
				var row = new byte[1 + (width * 3)];
				for (var y = 0; y < height; y++) {
					zlib.Write(row);
				}
			}
			WritePngChunk(output, "IDAT", compressed.ToArray());
		}

		WritePngChunk(output, "IEND", []);
		return output.ToArray();
	}

	/// <summary>
	/// PNG のチャンク（長さ・種別・データ・CRC）を書き込みます。
	/// </summary>
	private static void WritePngChunk(Stream output, string type, byte[] data) {
		var lengthBytes = new byte[4];
		BinaryPrimitives.WriteUInt32BigEndian(lengthBytes, (uint)data.Length);
		output.Write(lengthBytes);

		var typeAndData = new byte[4 + data.Length];
		System.Text.Encoding.ASCII.GetBytes(type, typeAndData);
		data.CopyTo(typeAndData, 4);
		output.Write(typeAndData);

		var crcBytes = new byte[4];
		BinaryPrimitives.WriteUInt32BigEndian(crcBytes, Crc32(typeAndData));
		output.Write(crcBytes);
	}

	/// <summary>
	/// PNG で使う CRC-32 を計算します。
	/// </summary>
	private static uint Crc32(byte[] bytes) {
		var crc = 0xFFFFFFFFu;
		foreach (var b in bytes) {
			crc ^= b;
			for (var k = 0; k < 8; k++) {
				crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
			}
		}
		return ~crc;
	}

	/// <summary>
	/// 登録の途中で消えたファイルを、実体のない読み込みエラーとして登録しないことを検証します。
	/// </summary>
	[Fact]
	public async Task RegisterFallbackErrorItemAsync_WhenFileDisappeared_DoesNotRegister() {
		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		var sut = this.CreateOperator(this.CreateFilePathServiceMock().Object, coordinator.Object);

		var result = await sut.RegisterFallbackErrorItemAsync(Path.Combine(this._tempDir, "disappeared.png"), new IOException("The network path was not found."));

		result.ShouldBeNull();
		coordinator.VerifyNoOtherCalls();
	}
}