using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Composition.Tables.Metadata;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="MediaCaptureInfoReader"/> がメタデータから撮影日時・カメラ・レンズを読み取ることを検証するテスト。
/// </summary>
public sealed class MediaCaptureInfoReaderTests {
	/// <summary>
	/// 画像は EXIF の撮影日時・メーカー・機種・レンズを読み取り、前後の空白や NUL を取り除くこと。
	/// </summary>
	[Fact]
	public void Read_Image_ReadsExifValues() {
		var info = MediaCaptureInfoReader.Read(MediaType.Image, [
			Entry(MediaCaptureInfoReader.ImageDateTimeOriginalKey, "2024:05:01 12:34:56"),
			Entry(MediaCaptureInfoReader.ImageMakeKey, " Canon\0"),
			Entry(MediaCaptureInfoReader.ImageModelKey, "Canon EOS R5"),
			Entry(MediaCaptureInfoReader.ImageLensModelKey, "RF24-105mm F4 L IS USM"),
		]);

		info.TakenTime.ShouldBe(new DateTime(2024, 5, 1, 12, 34, 56));
		info.CameraMake.ShouldBe("Canon");
		info.CameraModel.ShouldBe("Canon EOS R5");
		info.LensModel.ShouldBe("RF24-105mm F4 L IS USM");
	}

	/// <summary>
	/// 画像の撮影日時が未設定（0000:00:00）の場合はデジタル化日時を使い、どちらも無ければ空になること。
	/// </summary>
	[Fact]
	public void Read_Image_FallsBackToDigitizedAndNeverToFileTimes() {
		var digitized = MediaCaptureInfoReader.Read(MediaType.Image, [
			Entry(MediaCaptureInfoReader.ImageDateTimeOriginalKey, "0000:00:00 00:00:00"),
			Entry(MediaCaptureInfoReader.ImageDateTimeDigitizedKey, "2020:01:02 03:04:05"),
		]);
		digitized.TakenTime.ShouldBe(new DateTime(2020, 1, 2, 3, 4, 5));

		var none = MediaCaptureInfoReader.Read(MediaType.Image, [Entry("Exif IFD0/Date/Time", "2020:01:02 03:04:05")]);
		none.ShouldBe(MediaCaptureInfoReader.Empty);
	}

	/// <summary>
	/// 動画はコンテナの作成日時を UTC としてローカル時刻へ変換し、QuickTime のメーカー・機種を読むこと。
	/// </summary>
	[Fact]
	public void Read_Video_ConvertsCreationTimeToLocal() {
		var info = MediaCaptureInfoReader.Read(MediaType.Video, [
			Entry("CREATION_TIME", "2024-05-01T03:34:56.000000Z"),
			Entry("com.apple.quicktime.make", "Apple"),
			Entry("com.apple.quicktime.model", "iPhone 15"),
		]);

		var expected = new DateTimeOffset(2024, 5, 1, 3, 34, 56, TimeSpan.Zero).ToLocalTime().DateTime;
		info.TakenTime.ShouldBe(expected);
		info.CameraMake.ShouldBe("Apple");
		info.CameraModel.ShouldBe("iPhone 15");
		info.LensModel.ShouldBeNull();
	}

	/// <summary>
	/// 動画の作成日時が無い、読めない、または起点の日付（1904 年・1970 年）の場合は空になること。
	/// </summary>
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("not a date")]
	[InlineData("1904-01-01T00:00:00.000000Z")]
	[InlineData("1970-01-01T00:00:00.000000Z")]
	public void TryParseVideoCreationTime_InvalidOrEpoch_ReturnsNull(string? value) {
		MediaCaptureInfoReader.TryParseVideoCreationTime(value).ShouldBeNull();
	}

	/// <summary>
	/// iPhone などの動画は、書き出した日時になることがある作成日時より、撮影した場所の時刻を優先すること。
	/// 撮影した場所の時刻が読めない場合は、作成日時を使うこと。
	/// </summary>
	/// <param name="appleCreationDate">撮影した場所の時刻。</param>
	/// <param name="usesAppleCreationDate">撮影した場所の時刻が使われるかどうか。</param>
	[Theory]
	[InlineData("2024-05-01T12:34:56+0900", true)]
	[InlineData("2024-05-01T12:34:56-08:00", true)]
	[InlineData("2024-05-01T12:34:56Z", true)]
	[InlineData("invalid", false)]
	[InlineData("1904-01-01T00:00:00Z", false)]
	[InlineData("", false)]
	public void Read_Video_PrefersAppleCreationDate(string appleCreationDate, bool usesAppleCreationDate) {
		var info = MediaCaptureInfoReader.Read(MediaType.Video, [
			Entry("creation_time", "2024-06-10T00:00:00.000000Z"),
			Entry("com.apple.quicktime.creationdate", appleCreationDate),
		]);

		var expected = usesAppleCreationDate
			? new DateTime(2024, 5, 1, 12, 34, 56)
			: new DateTimeOffset(2024, 6, 10, 0, 0, 0, TimeSpan.Zero).ToLocalTime().DateTime;
		info.TakenTime.ShouldBe(expected);
	}

	/// <summary>
	/// 画像・動画以外のメディアやメタデータの無いメディアは撮影情報を持たないこと。
	/// </summary>
	[Fact]
	public void Read_OtherTypesOrNoMetadata_ReturnsEmpty() {
		MediaCaptureInfoReader.Read(MediaType.Pdf, [Entry("creation_time", "2024-05-01T03:34:56Z")]).ShouldBe(MediaCaptureInfoReader.Empty);
		MediaCaptureInfoReader.Read(MediaType.Image, null).ShouldBe(MediaCaptureInfoReader.Empty);
	}

	/// <summary>
	/// <see cref="MediaCaptureInfoReader.ApplyTo"/> がメディアアイテムの撮影情報の列を上書きすること（読めなければ消すこと）。
	/// </summary>
	[Fact]
	public void ApplyTo_OverwritesCaptureColumns() {
		var item = new MediaItem {
			MediaType = MediaType.Image,
			DirectoryPath = "/",
			FilePath = "/a.jpg",
			Description = string.Empty,
			IsUnderFolderGroup = false,
			TakenTime = new DateTime(2000, 1, 1),
			CameraMake = "Old",
			Metadata = new MediaMetadata { Entries = [Entry(MediaCaptureInfoReader.ImageModelKey, "X100V")] },
		};

		MediaCaptureInfoReader.ApplyTo(item);

		item.TakenTime.ShouldBeNull();
		item.CameraMake.ShouldBeNull();
		item.CameraModel.ShouldBe("X100V");
		item.LensModel.ShouldBeNull();
	}

	private static MediaMetadataEntry Entry(string key, string value) {
		return new MediaMetadataEntry { Key = key, Value = value };
	}
}