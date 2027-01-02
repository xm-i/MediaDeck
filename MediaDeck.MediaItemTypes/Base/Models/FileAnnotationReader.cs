using System.Collections.Generic;
using System.IO;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MetadataExtractor;
using MetadataExtractor.Formats.Iptc;
using MetadataExtractor.Formats.Xmp;
using Microsoft.Extensions.Logging;
using XmpCore;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 画像の中（XMP / IPTC）と、横に置かれた .xmp ファイルから、評価とキーワードを読み取るクラス。
/// </summary>
/// <param name="logger">ロガー</param>
[Inject(InjectServiceLifetime.Singleton, typeof(IFileAnnotationReader))]
public sealed class FileAnnotationReader(ILogger<FileAnnotationReader> logger) : IFileAnnotationReader {
	private readonly ILogger<FileAnnotationReader> _logger = logger;

	/// <inheritdoc />
	public FileAnnotations Read(string filePath, MediaType mediaType) {
		var sidecar = this.ReadSidecars(filePath);
		if (mediaType != MediaType.Image || sidecar is { Rate: not null, Keywords.Count: > 0 }) {
			return sidecar;
		}
		return sidecar.FillMissing(this.ReadEmbedded(filePath));
	}

	/// <summary>
	/// 横に置かれた .xmp ファイルを読み取ります。
	/// </summary>
	/// <param name="filePath">対象のファイルのパス</param>
	/// <returns>読み取った内容</returns>
	private FileAnnotations ReadSidecars(string filePath) {
		// digiKam や darktable は「写真.CR2.xmp」、Lightroom は「写真.xmp」という名前を使う
		var result = this.ReadSidecar($"{filePath}.xmp") is { } appended ? XmpAnnotationParser.Parse(appended) : FileAnnotations.Empty;
		if (this.ReadSidecar(Path.ChangeExtension(filePath, ".xmp")) is not { } replaced) {
			return result;
		}
		// 「写真.CR2」と「写真.JPG」が並んでいるとどちらにも当てはまるため、どちらのものかが書かれていれば従う
		var extension = XmpAnnotationParser.GetSidecarExtension(replaced);
		return string.IsNullOrEmpty(extension) || string.Equals($".{extension}", Path.GetExtension(filePath), StringComparison.OrdinalIgnoreCase)
			? result.FillMissing(XmpAnnotationParser.Parse(replaced))
			: result;
	}

	/// <summary>
	/// .xmp ファイルを 1 つ読み取ります。
	/// </summary>
	/// <param name="sidecarPath">.xmp ファイルのパス</param>
	/// <returns>XMP。ファイルがない場合や、XMP として読めない場合は <c>null</c></returns>
	private IXmpMeta? ReadSidecar(string sidecarPath) {
		if (!File.Exists(sidecarPath)) {
			return null;
		}
		var directory = new XmpReader().Extract(File.ReadAllBytes(sidecarPath));
		if (directory.XmpMeta is null) {
			this._logger.LogWarning("Failed to parse sidecar file {SidecarPath}: {Errors}", sidecarPath, string.Join(" / ", directory.Errors));
		}
		return directory.XmpMeta;
	}

	/// <summary>
	/// 画像の中に書かれた内容を読み取ります。
	/// </summary>
	/// <param name="filePath">画像ファイルのパス</param>
	/// <returns>読み取った内容。対応していない形式の場合は空</returns>
	private FileAnnotations ReadEmbedded(string filePath) {
		IReadOnlyList<MetadataExtractor.Directory> directories;
		// ほかのソフトで編集しているファイルも読めるようにする
		using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) {
			try {
				directories = ImageMetadataReader.ReadMetadata(stream);
			} catch (ImageProcessingException ex) {
				this._logger.LogDebug(ex, "Metadata is not supported or broken: {FilePath}", filePath);
				return FileAnnotations.Empty;
			}
		}

		var result = directories
			.OfType<XmpDirectory>()
			.Select(x => x.XmpMeta)
			.OfType<IXmpMeta>()
			.Aggregate(FileAnnotations.Empty, (current, xmp) => current.FillMissing(XmpAnnotationParser.Parse(xmp)));
		// IPTC のキーワードは長さに上限があり、途中で切れていることがあるため、XMP にないときだけ使う
		return result.Keywords.Count > 0
			? result
			: new(result.Rate, XmpAnnotationParser.CreateFlatKeywords(directories.OfType<IptcDirectory>().SelectMany(x => x.GetKeywords() ?? [])));
	}
}