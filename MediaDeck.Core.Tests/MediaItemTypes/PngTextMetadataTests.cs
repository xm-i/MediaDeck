using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using MediaDeck.MediaItemTypes.Image.Utils.Formats;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// PNG のテキストチャンクから作るメタデータの単体テスト。
/// </summary>
public class PngTextMetadataTests {
	/// <summary>
	/// テキストチャンクが、種類とキーごとの項目に分かれ、ほかのメタデータはそのまま残ることを検証します。
	/// </summary>
	[Fact]
	public void CreateMetadata_SeparatesTextChunksByKey() {
		var entries = ReadEntries(
			("tEXt", CreateText("parameters", "Steps: 20\nSampler: Euler")),
			("tEXt", CreateText("Software", "NovelAI")),
			("zTXt", CreateCompressedText("workflow", Encoding.UTF8.GetBytes("{}"))),
			("iTXt", CreateInternationalText("Title", "桜")));

		entries.Where(x => !x.Key.StartsWith("PNG-IHDR/", StringComparison.Ordinal)).ShouldBe([
			("PNG-tEXt/parameters", "Steps: 20\nSampler: Euler"),
			("PNG-tEXt/Software", "NovelAI"),
			("PNG-zTXt/workflow", "{}"),
			("PNG-iTXt/Title", "桜"),
		]);
		entries.ShouldContain(("PNG-IHDR/Image Width", "1"));
	}

	/// <summary>
	/// 同じキーのチャンクが複数あるときに、どちらの値も残ることを検証します。
	/// </summary>
	[Fact]
	public void CreateMetadata_KeepsAllValuesOfSameKey() {
		ReadTextEntries(
			("tEXt", CreateText("Comment", "first")),
			("tEXt", CreateText("Comment", "second"))).ShouldBe([
				("PNG-tEXt/Comment", "first"),
				("PNG-tEXt/Comment", "second"),
			]);
	}

	/// <summary>
	/// キーの前後の空白を除き、キーのない壊れたチャンクの値も失わないことを検証します。
	/// </summary>
	[Fact]
	public void CreateMetadata_NormalizesIrregularKeys() {
		ReadTextEntries(
			("tEXt", CreateText(" Author ", "mi")),
			("tEXt", CreateText(string.Empty, "no key"))).ShouldBe([
				("PNG-tEXt/Author", "mi"),
				("PNG-tEXt/Textual Data", "no key"),
			]);
	}

	/// <summary>
	/// tEXt と zTXt の値を、UTF-8 として正しければ UTF-8、そうでなければ Latin-1 として読むことを検証します。
	/// </summary>
	[Theory]
	[InlineData("桜の木 😀", true)]
	[InlineData("café ©", true)]
	[InlineData("café ©", false)]
	[InlineData("plain ascii", false)]
	public void CreateMetadata_DecodesUtf8AndFallsBackToLatin1(string text, bool isUtf8) {
		var bytes = (isUtf8 ? Encoding.UTF8 : Encoding.Latin1).GetBytes(text);

		ReadTextEntries(
			("tEXt", [.. Encoding.Latin1.GetBytes("Description\0"), .. bytes]),
			("zTXt", CreateCompressedText("Description", bytes))).ShouldBe([
				("PNG-tEXt/Description", text),
				("PNG-zTXt/Description", text),
			]);
	}

	/// <summary>
	/// 途中から UTF-8 として正しくなくなる値は、全体を Latin-1 として読むことを検証します。
	/// </summary>
	[Fact]
	public void CreateMetadata_PartiallyInvalidUtf8_IsReadAsLatin1() {
		byte[] bytes = [.. Encoding.UTF8.GetBytes("é"), 0xE9];

		ReadTextEntries(("tEXt", [.. Encoding.Latin1.GetBytes("Comment\0"), .. bytes]))
			.ShouldBe([("PNG-tEXt/Comment", "Ã©é")]);
	}

	/// <summary>
	/// 指定したチャンクを持つ PNG から、テキストチャンクのメタデータだけを読み取ります。
	/// </summary>
	private static (string Key, string Value)[] ReadTextEntries(params (string Type, byte[] Data)[] chunks) {
		return [.. ReadEntries(chunks).Where(x => !x.Key.StartsWith("PNG-IHDR/", StringComparison.Ordinal))];
	}

	/// <summary>
	/// 指定したチャンクを持つ PNG から、メタデータを読み取ります。
	/// </summary>
	private static (string Key, string Value)[] ReadEntries(params (string Type, byte[] Data)[] chunks) {
		var stream = new MemoryStream();
		stream.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
		// 幅 1・高さ 1・8 ビット・RGB
		WriteChunk(stream, "IHDR", [0, 0, 0, 1, 0, 0, 0, 1, 8, 2, 0, 0, 0]);
		foreach (var (type, data) in chunks) {
			WriteChunk(stream, type, data);
		}
		WriteChunk(stream, "IEND", []);
		stream.Position = 0;

		using var png = new Png(stream);
		return [.. png.CreateMetadata().Entries.Select(x => (x.Key, x.Value))];
	}

	/// <summary>
	/// tEXt チャンクの内容を作ります。
	/// </summary>
	private static byte[] CreateText(string key, string value) {
		return Encoding.Latin1.GetBytes($"{key}\0{value}");
	}

	/// <summary>
	/// zTXt チャンクの内容を作ります。
	/// </summary>
	private static byte[] CreateCompressedText(string key, byte[] value) {
		using var compressed = new MemoryStream();
		using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true)) {
			zlib.Write(value);
		}
		return [.. Encoding.Latin1.GetBytes($"{key}\0\0"), .. compressed.ToArray()];
	}

	/// <summary>
	/// 圧縮しない iTXt チャンクの内容を作ります。
	/// </summary>
	private static byte[] CreateInternationalText(string key, string value) {
		return [.. Encoding.Latin1.GetBytes($"{key}\0\0\0ja\0\0"), .. Encoding.UTF8.GetBytes(value)];
	}

	/// <summary>
	/// チャンクを書き込みます。メタデータの読み取りでは CRC を確かめないため、CRC は 0 にします。
	/// </summary>
	private static void WriteChunk(MemoryStream stream, string type, byte[] data) {
		var length = new byte[4];
		BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
		stream.Write(length);
		stream.Write(Encoding.ASCII.GetBytes(type));
		stream.Write(data);
		stream.Write(new byte[4]);
	}
}