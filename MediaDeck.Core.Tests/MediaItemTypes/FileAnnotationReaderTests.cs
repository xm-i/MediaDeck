using System.Text;
using ImageMagick;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="FileAnnotationReader"/> の単体テスト。
/// </summary>
public sealed class FileAnnotationReaderTests : IDisposable {
	private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"MediaDeck_Annotations_{Guid.NewGuid():N}");
	private readonly FileAnnotationReader _sut = new(NullLogger<FileAnnotationReader>.Instance);

	/// <summary>
	/// 一時ディレクトリを作成します。
	/// </summary>
	public FileAnnotationReaderTests() {
		Directory.CreateDirectory(this._tempDir);
	}

	/// <inheritdoc />
	public void Dispose() {
		TestFiles.DeleteDirectory(this._tempDir);
	}

	/// <summary>
	/// 各形式の画像に埋め込まれた XMP の評価とキーワードを読めることを検証します。
	/// </summary>
	/// <param name="extension">拡張子</param>
	/// <param name="format">画像の形式</param>
	[Theory]
	[InlineData(".jpg", MagickFormat.Jpeg)]
	[InlineData(".png", MagickFormat.Png)]
	[InlineData(".webp", MagickFormat.WebP)]
	[InlineData(".tif", MagickFormat.Tiff)]
	[InlineData(".avif", MagickFormat.Avif)]
	public void Read_EmbeddedXmp(string extension, MagickFormat format) {
		var path = this.CreateImage($"photo{extension}", format, CreateXmp("xmp:Rating=\"4\"", Bag("dc:subject", "海", "夏")));

		var result = this._sut.Read(path, MediaType.Image);

		result.Rate.ShouldBe(4);
		ToTexts(result).ShouldBe(["海", "夏"]);
	}

	/// <summary>
	/// 評価の書き方ごとの結果を検証します。却下（-1）と 0 は評価なしになり、小数は切り捨てます。
	/// </summary>
	/// <param name="text">書かれている評価</param>
	/// <param name="expected">期待する評価</param>
	[Theory]
	[InlineData("5", 5)]
	[InlineData("3.5", 3)]
	[InlineData("9", 5)]
	[InlineData("0", 0)]
	[InlineData("-1", 0)]
	[InlineData("", null)]
	[InlineData("good", null)]
	[InlineData("NaN", null)]
	public void Read_Rating(string text, int? expected) {
		var path = this.CreateSidecarOnly("video.mp4.xmp", CreateXmp($"xmp:Rating=\"{text}\""));

		this._sut.Read(Path.ChangeExtension(path, null), MediaType.Video).Rate.ShouldBe(expected);
	}

	/// <summary>
	/// 階層を持つキーワードが親子になり、階層に出てくる名前は、階層のない項目にあっても重ねて数えないことを検証します。
	/// </summary>
	/// <param name="property">階層の項目の名前</param>
	/// <param name="separator">階層の区切り文字</param>
	[Theory]
	[InlineData("lr:hierarchicalSubject", '|')]
	[InlineData("digiKam:TagsList", '/')]
	[InlineData("MicrosoftPhoto:LastKeywordXMP", '/')]
	public void Read_HierarchicalKeywords(string property, char separator) {
		var xmp = CreateXmp(string.Empty, Bag(property, $"場所{separator}日本{separator}東京") + Bag("dc:subject", "日本", "東京", "夜景"));
		var path = this.CreateSidecarOnly("photo.cr2.xmp", xmp);

		ToTexts(this._sut.Read(Path.ChangeExtension(path, null), MediaType.Video)).ShouldBe(["場所>日本>東京", "夜景"]);
	}

	/// <summary>
	/// 空白だけの名前や、大文字と小文字だけが違う同じキーワードを除くことを検証します。
	/// </summary>
	[Fact]
	public void Read_NormalizesKeywords() {
		var path = this.CreateSidecarOnly("a.mp4.xmp", CreateXmp(string.Empty, Bag("dc:subject", " Cat ", "cat", " ", "dog")));

		ToTexts(this._sut.Read(Path.ChangeExtension(path, null), MediaType.Video)).ShouldBe(["Cat", "dog"]);
	}

	/// <summary>
	/// XMP にキーワードがなければ IPTC のキーワードを使い、あれば使わないことを検証します。
	/// </summary>
	[Fact]
	public void Read_UsesIptcOnlyWithoutXmpKeywords() {
		var iptcOnly = this.CreateImage("iptc.jpg", MagickFormat.Jpeg, null, "海", "夏");
		var both = this.CreateImage("both.jpg", MagickFormat.Jpeg, CreateXmp("xmp:Rating=\"2\"", Bag("dc:subject", "山")), "海");

		var iptcResult = this._sut.Read(iptcOnly, MediaType.Image);
		iptcResult.Rate.ShouldBeNull();
		ToTexts(iptcResult).ShouldBe(["海", "夏"]);
		ToTexts(this._sut.Read(both, MediaType.Image)).ShouldBe(["山"]);
	}

	/// <summary>
	/// .xmp ファイルの内容を画像の中の内容より優先し、.xmp ファイルにない項目は画像の中の内容で補うことを検証します。
	/// </summary>
	[Fact]
	public void Read_PrefersSidecar() {
		var path = this.CreateImage("photo.jpg", MagickFormat.Jpeg, CreateXmp("xmp:Rating=\"2\"", Bag("dc:subject", "埋め込み")));
		File.WriteAllText(Path.Combine(this._tempDir, "photo.xmp"), CreateXmp("xmp:Rating=\"5\""));

		var result = this._sut.Read(path, MediaType.Image);

		result.Rate.ShouldBe(5);
		ToTexts(result).ShouldBe(["埋め込み"]);
	}

	/// <summary>
	/// 名前の拡張子だけが違うファイルの .xmp ファイルを、別のファイルの内容として読まないことを検証します。
	/// </summary>
	[Fact]
	public void Read_IgnoresSidecarForAnotherExtension() {
		var path = this.CreateImage("photo.jpg", MagickFormat.Jpeg, null);
		File.WriteAllText(Path.Combine(this._tempDir, "photo.xmp"), CreateXmp("xmp:Rating=\"5\" photoshop:SidecarForExtension=\"CR2\""));

		this._sut.Read(path, MediaType.Image).Rate.ShouldBeNull();
		this._sut.Read(Path.Combine(this._tempDir, "photo.cr2"), MediaType.Video).Rate.ShouldBe(5);
	}

	/// <summary>
	/// 壊れた .xmp ファイルや、画像として読めないファイルでは、何も書かれていないものとして扱うことを検証します。
	/// </summary>
	[Fact]
	public void Read_BrokenContent_ReturnsEmpty() {
		var path = Path.Combine(this._tempDir, "broken.jpg");
		File.WriteAllText(path, "this is not an image at all");
		File.WriteAllText($"{path}.xmp", "<x:xmpmeta");

		var result = this._sut.Read(path, MediaType.Image);

		result.Rate.ShouldBeNull();
		result.Keywords.ShouldBeEmpty();
	}

	/// <summary>
	/// 読んだファイルの内容と更新日時が変わらないことを検証します。
	/// </summary>
	[Fact]
	public void Read_DoesNotModifyFiles() {
		var path = this.CreateImage("photo.jpg", MagickFormat.Jpeg, CreateXmp("xmp:Rating=\"2\""));
		var before = (File.ReadAllBytes(path), File.GetLastWriteTimeUtc(path));

		this._sut.Read(path, MediaType.Image);

		File.ReadAllBytes(path).ShouldBe(before.Item1);
		File.GetLastWriteTimeUtc(path).ShouldBe(before.Item2);
		Directory.GetFiles(this._tempDir).ShouldBe([path]);
	}

	/// <summary>
	/// 画像ファイルがない場合は、読めなかったことが分かるよう例外になることを検証します。
	/// </summary>
	[Fact]
	public void Read_MissingImage_Throws() {
		Should.Throw<FileNotFoundException>(() => this._sut.Read(Path.Combine(this._tempDir, "missing.jpg"), MediaType.Image));
	}

	/// <summary>
	/// キーワードを「親&gt;子」の形の文字列にします。
	/// </summary>
	/// <param name="annotations">読み取った内容</param>
	/// <returns>文字列の一覧</returns>
	private static string[] ToTexts(FileAnnotations annotations) {
		return [.. annotations.Keywords.Select(x => string.Join('>', x.SelfAndAncestors().Select(k => k.Name).Reverse()))];
	}

	/// <summary>
	/// 複数の値を持つ XMP の項目を作ります。
	/// </summary>
	/// <param name="name">項目の名前</param>
	/// <param name="values">値</param>
	/// <returns>XML</returns>
	private static string Bag(string name, params string[] values) {
		return $"<{name}><rdf:Bag>{string.Concat(values.Select(x => $"<rdf:li>{x}</rdf:li>"))}</rdf:Bag></{name}>";
	}

	/// <summary>
	/// XMP を作ります。
	/// </summary>
	/// <param name="attributes">属性として書く項目</param>
	/// <param name="elements">要素として書く項目</param>
	/// <returns>XMP の文字列</returns>
	private static string CreateXmp(string attributes, string elements = "") {
		return $"""
			<x:xmpmeta xmlns:x="adobe:ns:meta/"><rdf:RDF xmlns:rdf="http://www.w3.org/1999/02/22-rdf-syntax-ns#"><rdf:Description rdf:about=""
			xmlns:xmp="http://ns.adobe.com/xap/1.0/" xmlns:dc="http://purl.org/dc/elements/1.1/" xmlns:lr="http://ns.adobe.com/lightroom/1.0/"
			xmlns:digiKam="http://www.digikam.org/ns/1.0/" xmlns:MicrosoftPhoto="http://ns.microsoft.com/photo/1.0/" xmlns:photoshop="http://ns.adobe.com/photoshop/1.0/"
			{attributes}>{elements}</rdf:Description></rdf:RDF></x:xmpmeta>
			""";
	}

	/// <summary>
	/// 対象のファイルは作らず、.xmp ファイルだけを作ります。
	/// </summary>
	/// <param name="fileName">.xmp ファイルの名前</param>
	/// <param name="xmp">XMP</param>
	/// <returns>.xmp ファイルのパス</returns>
	private string CreateSidecarOnly(string fileName, string xmp) {
		var path = Path.Combine(this._tempDir, fileName);
		File.WriteAllText(path, xmp);
		return path;
	}

	/// <summary>
	/// メタデータを埋め込んだ画像を作ります。
	/// </summary>
	/// <param name="fileName">ファイル名</param>
	/// <param name="format">画像の形式</param>
	/// <param name="xmp">埋め込む XMP。埋め込まない場合は <c>null</c></param>
	/// <param name="iptcKeywords">埋め込む IPTC のキーワード</param>
	/// <returns>画像のパス</returns>
	private string CreateImage(string fileName, MagickFormat format, string? xmp, params string[] iptcKeywords) {
		var path = Path.Combine(this._tempDir, fileName);
		using var image = new MagickImage(MagickColors.Red, 32, 32);
		if (xmp is not null) {
			image.SetProfile(new XmpProfile(Encoding.UTF8.GetBytes(xmp)));
		}
		if (iptcKeywords.Length > 0) {
			var iptc = new IptcProfile();
			foreach (var keyword in iptcKeywords) {
				iptc.SetValue(IptcTag.Keyword, keyword);
			}
			image.SetProfile(iptc);
		}
		image.Write(path, format);
		return path;
	}
}