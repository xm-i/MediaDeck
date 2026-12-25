using System.Buffers.Binary;
using System.Text;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// 撮影情報を持つ TIFF と、カメラの RAW と同じ構造の DNG を作るテスト用ヘルパー。
/// </summary>
/// <remarks>
/// ImageMagick は TIFF に EXIF を書き込めず、RAW は書き出せないため、ファイルの構造を直接組み立てる。
/// </remarks>
internal static class TiffTestFile {
	/// <summary>
	/// 作成するファイルに入れるカメラのメーカー。
	/// </summary>
	public const string Make = "TestMaker";

	/// <summary>
	/// 作成するファイルに入れるカメラの機種。
	/// </summary>
	public const string Model = "TestCamera";

	/// <summary>
	/// 作成するファイルに入れるレンズの機種。
	/// </summary>
	public const string LensModel = "TestLens 50mm";

	/// <summary>
	/// 作成するファイルに入れる撮影日時。
	/// </summary>
	public static readonly DateTime TakenTime = new(2024, 5, 1, 12, 34, 56);

	/// <summary>
	/// DNG の IFD0 に入れる、縮小画像の幅。
	/// </summary>
	private const int DngThumbnailWidth = 32;

	/// <summary>
	/// DNG の IFD0 に入れる、縮小画像の高さ。
	/// </summary>
	private const int DngThumbnailHeight = 24;

	/// <summary>
	/// 撮影情報と位置情報（北緯 35.5 度・東経 139.75 度）を持つ TIFF を作成します。
	/// </summary>
	/// <param name="path">保存先。</param>
	/// <param name="width">記録する幅。</param>
	/// <param name="height">記録する高さ。</param>
	/// <param name="orientation">EXIF の画像方向。</param>
	public static void WriteTiff(string path, int width, int height, ushort orientation = 1) {
		var ifd0 = CreateRgbImage(width, height, isReduced: false);
		AddCaptureInfo(ifd0, orientation);
		Save(path, ifd0);
	}

	/// <summary>
	/// 撮影情報・位置情報・縮小画像・プレビューを持つ DNG を作成します。
	/// </summary>
	/// <param name="path">保存先。</param>
	/// <param name="width">RAW 本体の幅。</param>
	/// <param name="height">RAW 本体の高さ。</param>
	/// <param name="orientation">EXIF の画像方向。</param>
	/// <param name="preview">埋め込むプレビューの内容と大きさ。埋め込まない場合は <c>null</c>。</param>
	/// <param name="compression">RAW 本体の圧縮方式として記録する値（1 は無圧縮）。画素は、この値にかかわらず無圧縮で書き込む。</param>
	public static void WriteDng(string path, int width, int height, ushort orientation = 1, (byte[] Jpeg, int Width, int Height)? preview = null, ushort compression = 1) {
		var raw = new Ifd();
		raw.AddLong(0x00FE, 0);
		raw.AddLong(0x0100, (uint)width);
		raw.AddLong(0x0101, (uint)height);
		raw.AddShort(0x0102, 16);
		raw.AddShort(0x0103, compression);
		raw.AddShort(0x0106, 32803);
		raw.AddShort(0x0115, 1);
		raw.AddLong(0x0116, (uint)height);
		raw.AddShort(0x828D, 2, 2);
		raw.AddBytes(0x828E, 0, 1, 1, 2);
		raw.AddLong(0xC61D, ushort.MaxValue);
		raw.AddData(0x0111, 0x0117, CreateRawPixels(width, height));

		var children = new List<Ifd> { raw };
		if (preview is { } p) {
			var previewIfd = new Ifd();
			previewIfd.AddLong(0x00FE, 1);
			previewIfd.AddLong(0x0100, (uint)p.Width);
			previewIfd.AddLong(0x0101, (uint)p.Height);
			previewIfd.AddShort(0x0102, 8, 8, 8);
			previewIfd.AddShort(0x0103, 7);
			previewIfd.AddShort(0x0106, 6);
			previewIfd.AddShort(0x0115, 3);
			previewIfd.AddLong(0x0116, (uint)p.Height);
			previewIfd.AddData(0x0111, 0x0117, p.Jpeg);
			children.Add(previewIfd);
		}

		var ifd0 = CreateRgbImage(DngThumbnailWidth, DngThumbnailHeight, isReduced: true);
		AddCaptureInfo(ifd0, orientation);
		ifd0.AddChildren(0x014A, [.. children]);
		ifd0.AddBytes(0xC612, 1, 4, 0, 0);
		ifd0.AddBytes(0xC613, 1, 1, 0, 0);
		ifd0.AddAscii(0xC614, $"{Make} {Model}");
		Save(path, ifd0);
	}

	/// <summary>
	/// 無圧縮の RGB 画像を表す IFD を作成します。
	/// </summary>
	private static Ifd CreateRgbImage(int width, int height, bool isReduced) {
		var ifd = new Ifd();
		ifd.AddLong(0x00FE, isReduced ? 1u : 0u);
		ifd.AddLong(0x0100, (uint)width);
		ifd.AddLong(0x0101, (uint)height);
		ifd.AddShort(0x0102, 8, 8, 8);
		ifd.AddShort(0x0103, 1);
		ifd.AddShort(0x0106, 2);
		ifd.AddShort(0x0115, 3);
		ifd.AddLong(0x0116, (uint)height);
		ifd.AddData(0x0111, 0x0117, new byte[width * height * 3]);
		return ifd;
	}

	/// <summary>
	/// RAW 本体の画素（明るい灰色）を作成します。
	/// </summary>
	private static byte[] CreateRawPixels(int width, int height) {
		var pixels = new byte[width * height * 2];
		for (var i = 0; i < pixels.Length; i += 2) {
			BinaryPrimitives.WriteUInt16LittleEndian(pixels.AsSpan(i), 40000);
		}
		return pixels;
	}

	/// <summary>
	/// 向き・カメラ・撮影日時・レンズ・位置情報を追加します。
	/// </summary>
	private static void AddCaptureInfo(Ifd ifd0, ushort orientation) {
		ifd0.AddAscii(0x010F, Make);
		ifd0.AddAscii(0x0110, Model);
		ifd0.AddShort(0x0112, orientation);

		var exif = new Ifd();
		exif.AddAscii(0x9003, TakenTime.ToString("yyyy:MM:dd HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture));
		exif.AddAscii(0xA434, LensModel);
		ifd0.AddChildren(0x8769, exif);

		var gps = new Ifd();
		gps.AddAscii(0x0001, "N");
		gps.AddRational(0x0002, 35, 30, 0);
		gps.AddAscii(0x0003, "E");
		gps.AddRational(0x0004, 139, 45, 0);
		ifd0.AddChildren(0x8825, gps);
	}

	/// <summary>
	/// IFD をファイルに書き込みます。
	/// </summary>
	private static void Save(string path, Ifd ifd0) {
		using var stream = new MemoryStream();
		stream.Write([(byte)'I', (byte)'I', 42, 0, 0, 0, 0, 0]);
		var offset = ifd0.WriteTo(stream);
		var bytes = stream.ToArray();
		BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), offset);
		File.WriteAllBytes(path, bytes);
	}

	/// <summary>
	/// TIFF の IFD（タグの一覧）。タグが指すデータと子の IFD を先に書き、最後に自身を書き込む。
	/// </summary>
	private sealed class Ifd {
		private const ushort TypeByte = 1;
		private const ushort TypeAscii = 2;
		private const ushort TypeShort = 3;
		private const ushort TypeLong = 4;
		private const ushort TypeRational = 5;

		private readonly SortedDictionary<ushort, (ushort Type, uint Count, Func<MemoryStream, byte[]> GetValue)> _entries = [];

		/// <summary>
		/// 1 バイトの値を追加します。
		/// </summary>
		public void AddBytes(ushort tag, params byte[] values) {
			this._entries[tag] = (TypeByte, (uint)values.Length, _ => values);
		}

		/// <summary>
		/// 文字列を追加します。
		/// </summary>
		public void AddAscii(ushort tag, string value) {
			var bytes = Encoding.ASCII.GetBytes(value + "\0");
			this._entries[tag] = (TypeAscii, (uint)bytes.Length, _ => bytes);
		}

		/// <summary>
		/// 2 バイトの値を追加します。
		/// </summary>
		public void AddShort(ushort tag, params ushort[] values) {
			this._entries[tag] = (TypeShort, (uint)values.Length, _ => [.. values.SelectMany(x => new[] { (byte)x, (byte)(x >> 8) })]);
		}

		/// <summary>
		/// 4 バイトの値を追加します。
		/// </summary>
		public void AddLong(ushort tag, params uint[] values) {
			this._entries[tag] = (TypeLong, (uint)values.Length, _ => ToBytes(values));
		}

		/// <summary>
		/// 分母が 1 の分数を追加します。
		/// </summary>
		public void AddRational(ushort tag, params uint[] numerators) {
			this._entries[tag] = (TypeRational, (uint)numerators.Length, _ => ToBytes([.. numerators.SelectMany(x => new[] { x, 1u })]));
		}

		/// <summary>
		/// 画像データを追加し、その位置と長さのタグを設定します。
		/// </summary>
		public void AddData(ushort offsetTag, ushort lengthTag, byte[] data) {
			this._entries[offsetTag] = (TypeLong, 1, stream => ToBytes([Append(stream, data)]));
			this.AddLong(lengthTag, (uint)data.Length);
		}

		/// <summary>
		/// 子の IFD を追加します。
		/// </summary>
		public void AddChildren(ushort tag, params Ifd[] children) {
			this._entries[tag] = (TypeLong, (uint)children.Length, stream => ToBytes([.. children.Select(x => x.WriteTo(stream))]));
		}

		/// <summary>
		/// IFD を末尾に書き込みます。
		/// </summary>
		/// <param name="stream">書き込み先。</param>
		/// <returns>書き込んだ位置。</returns>
		public uint WriteTo(MemoryStream stream) {
			var ifd = new byte[2 + (this._entries.Count * 12) + 4];
			BinaryPrimitives.WriteUInt16LittleEndian(ifd, (ushort)this._entries.Count);
			var position = 2;
			foreach (var (tag, (type, count, getValue)) in this._entries) {
				var value = getValue(stream);
				if (value.Length > 4) {
					value = ToBytes([Append(stream, value)]);
				}
				BinaryPrimitives.WriteUInt16LittleEndian(ifd.AsSpan(position), tag);
				BinaryPrimitives.WriteUInt16LittleEndian(ifd.AsSpan(position + 2), type);
				BinaryPrimitives.WriteUInt32LittleEndian(ifd.AsSpan(position + 4), count);
				value.CopyTo(ifd, position + 8);
				position += 12;
			}
			return Append(stream, ifd);
		}

		private static byte[] ToBytes(uint[] values) {
			var bytes = new byte[values.Length * 4];
			for (var i = 0; i < values.Length; i++) {
				BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i * 4), values[i]);
			}
			return bytes;
		}

		private static uint Append(MemoryStream stream, byte[] data) {
			// TIFF のデータは偶数の位置から始める
			if (stream.Position % 2 != 0) {
				stream.WriteByte(0);
			}
			var offset = (uint)stream.Position;
			stream.Write(data);
			return offset;
		}
	}
}