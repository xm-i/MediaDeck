using System.Collections.Generic;
using System.IO;
using ImageMagick;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 画像ファイルを、縮小や変換のために読み込むクラス。
/// </summary>
public static class ImageFileReader {
	/// <summary>
	/// ファイルの先頭に形式を示す印がなく、ImageMagick が中身から判定できない形式。拡張子で判断する。
	/// </summary>
	private static readonly Dictionary<string, MagickFormat> FormatsWithoutSignature = new(StringComparer.OrdinalIgnoreCase) {
		[".ico"] = MagickFormat.Ico,
		[".cur"] = MagickFormat.Cur,
		[".tga"] = MagickFormat.Tga
	};

	/// <summary>
	/// 画像ファイルを読み込みます。RAW ファイルは、必要な大きさを満たす埋め込みプレビューがあれば現像せずにそれを使います。
	/// </summary>
	/// <param name="filePath">画像ファイルのパス。</param>
	/// <param name="requiredLongSide">必要な長辺の大きさ。</param>
	/// <returns>読み込んだ画像。向きは直していないため、縮小や変換の前に <see cref="IMagickImage.AutoOrient"/> を呼び出してください。</returns>
	public static MagickImage Open(string filePath, uint requiredLongSide) {
		if (RawImageFile.TryOpen(filePath) is { } rawImage) {
			return rawImage.CreateImage(requiredLongSide);
		}
		using var stream = File.OpenRead(filePath);
		return Read(stream, filePath);
	}

	/// <summary>
	/// RAW 以外の画像をストリームから読み込みます。アイコンのように大きさの違う画像が入っている場合は、最も大きいものを使います。
	/// </summary>
	/// <param name="stream">画像のストリーム。シークできる必要があります。</param>
	/// <param name="fileName">画像ファイルの名前。中身から形式を判定できない場合に、拡張子で判断するために使います。</param>
	/// <returns>読み込んだ画像。向きは直していません。</returns>
	public static MagickImage Read(Stream stream, string fileName) {
		if (FormatsWithoutSignature.TryGetValue(Path.GetExtension(fileName), out var format)) {
			var start = stream.Position;
			try {
				using var images = new MagickImageCollection(stream, format);
				if (images.Count > 0) {
					return new MagickImage(images.MaxBy(x => (ulong)x.Width * x.Height)!);
				}
			} catch (MagickException) {
				// 拡張子と中身の形式が違う（PNG の拡張子を .ico に変えたものなど）。中身から判定する通常の方法で読み込む
			}
			stream.Position = start;
		}
		return new MagickImage(stream);
	}

	/// <summary>
	/// 画像が透明度の情報を持つかどうかを、画像の先頭の情報だけを読んで調べます。
	/// </summary>
	/// <param name="content">画像の内容。</param>
	/// <param name="fileName">画像ファイルの名前。中身から形式を判定できない場合に、拡張子で判断するために使います。</param>
	/// <returns>透明度の情報を持つ場合は true（実際には透明な部分がない場合も含む）。読み取れない場合は false。</returns>
	public static bool HasAlphaChannel(byte[] content, string fileName) {
		var settings = FormatsWithoutSignature.TryGetValue(Path.GetExtension(fileName), out var format)
			? new MagickReadSettings { Format = format }
			: null;
		try {
			using var image = new MagickImage();
			image.Ping(content, settings);
			return image.HasAlpha;
		} catch (MagickException) {
			return false;
		}
	}

	/// <summary>
	/// RAW 以外の画像の大きさをストリームから読み取ります。
	/// </summary>
	/// <param name="stream">画像のストリーム。シークできる必要があります。</param>
	/// <param name="fileName">画像ファイルの名前。</param>
	/// <returns>幅と高さ。</returns>
	public static (int Width, int Height) ReadSize(Stream stream, string fileName) {
		if (FormatsWithoutSignature.ContainsKey(Path.GetExtension(fileName))) {
			using var image = Read(stream, fileName);
			return ((int)image.Width, (int)image.Height);
		}
		var info = new MagickImageInfo(stream);
		return ((int)info.Width, (int)info.Height);
	}
}