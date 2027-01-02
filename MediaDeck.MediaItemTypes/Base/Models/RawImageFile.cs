using System.Collections.Generic;
using System.IO;
using ImageMagick;
using ImageMagick.Formats;

namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// カメラの RAW ファイルの、表示したときのサイズと画像を読み取るクラス。
/// </summary>
/// <remarks>
/// <para>NEF・ARW・CR2・DNG などの RAW は中身が TIFF の入れ物になっている。ImageMagick に中身だけで形式を判定させると普通の TIFF として扱われ、
/// 先頭にある小さなプレビューを本体と取り違えたり、読み込みに失敗したりするため、RAW の拡張子を持つファイルは RAW として読み込む。</para>
/// <para>RAW の現像には 1 枚あたり数百ミリ秒以上かかるため、カメラが埋め込んだプレビュー（JPEG）が必要な大きさを満たす場合はそれを使う。</para>
/// </remarks>
public sealed class RawImageFile {
	/// <summary>
	/// プレビューの長辺が、必要な大きさのこの割合以上あれば足りるとみなす。
	/// プレビューは、周囲の数ピクセルを除いた大きさで記録されていることが多いため。
	/// </summary>
	private const double SufficientPreviewRatio = 0.95;

	/// <summary>
	/// 短辺が長辺のこの割合以上なら、ほぼ正方形とみなす。
	/// </summary>
	private const double NearlySquareRatio = 0.95;

	/// <summary>
	/// 埋め込みプレビューが入る ImageMagick のプロファイル名。
	/// </summary>
	private const string PreviewProfileName = "dng:thumbnail";

	/// <summary>
	/// RAW として読み込むファイルの拡張子。
	/// </summary>
	private static readonly HashSet<string> RawExtensions = new(StringComparer.OrdinalIgnoreCase) {
		".3fr", ".arw", ".cr2", ".cr3", ".crw", ".dcr", ".dng", ".erf", ".fff", ".iiq", ".k25", ".kdc", ".mef", ".mos",
		".mrw", ".nef", ".nrw", ".orf", ".pef", ".raf", ".rw2", ".rwl", ".sr2", ".srf", ".srw", ".x3f"
	};

	private readonly string _filePath;
	private readonly byte[]? _preview;
	private readonly (uint Width, uint Height) _previewSize;
	private readonly Orientation _orientation;
	private readonly uint _rawWidth;
	private readonly uint _rawHeight;

	/// <summary>
	/// <see cref="RawImageFile"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filePath">RAW ファイルのパス。</param>
	/// <param name="header">ヘッダーだけを読み込んだ画像。</param>
	private RawImageFile(string filePath, MagickImage header) {
		this._filePath = filePath;
		(this._preview, this._previewSize) = ReadPreview(header);
		this._orientation = header.Orientation;
		this._rawWidth = header.Width;
		this._rawHeight = header.Height;
		(this.Width, this.Height) = this.GetDisplaySize();
	}

	/// <summary>
	/// 表示したとき（向きを直した後）の幅。
	/// </summary>
	public int Width {
		get;
	}

	/// <summary>
	/// 表示したとき（向きを直した後）の高さ。
	/// </summary>
	public int Height {
		get;
	}

	/// <summary>
	/// RAW ファイルを開き、サイズ・向き・埋め込みプレビューを読み取ります。現像はしません。
	/// </summary>
	/// <param name="filePath">ファイルのパス。</param>
	/// <returns>RAW ファイル。RAW の拡張子ではない場合や、RAW として読めない場合（中身が JPEG の <c>.dng</c> など）は <c>null</c>。</returns>
	public static RawImageFile? TryOpen(string filePath) {
		if (!RawExtensions.Contains(Path.GetExtension(filePath))) {
			return null;
		}
		try {
			using var header = new MagickImage();
			header.Ping(filePath, CreateReadSettings(new DngReadDefines {
				ReadThumbnail = true
			}));
			return header.Width > 0 && header.Height > 0 ? new RawImageFile(filePath, header) : null;
		} catch (MagickException) {
			// 中身が RAW ではない、または対応していない機種。呼び出し側が、中身から形式を判定する通常の方法で読み込む
			return null;
		}
	}

	/// <summary>
	/// メモリー上の RAW ファイルの、表示したときのサイズを読み取ります。現像はしません。
	/// </summary>
	/// <param name="content">ファイルの内容。</param>
	/// <param name="fileName">ファイルの名前。RAW かどうかを拡張子で判断するために使います。</param>
	/// <returns>幅と高さ。RAW の拡張子ではない場合や、RAW として読めない場合は <c>null</c>。</returns>
	public static (int Width, int Height)? TryReadSize(byte[] content, string fileName) {
		ArgumentNullException.ThrowIfNull(content);
		if (!RawExtensions.Contains(Path.GetExtension(fileName))) {
			return null;
		}
		try {
			using var header = new MagickImage();
			header.Ping(content, CreateReadSettings(new DngReadDefines {
				ReadThumbnail = true
			}));
			if (header.Width == 0 || header.Height == 0) {
				return null;
			}
			var raw = new RawImageFile(fileName, header);
			return (raw.Width, raw.Height);
		} catch (MagickException) {
			// 中身が RAW ではない、または対応していない機種
			return null;
		}
	}

	/// <summary>
	/// 画像を、必要な大きさを満たす範囲でなるべく速い方法で読み込みます。
	/// </summary>
	/// <param name="requiredLongSide">必要な長辺の大きさ。埋め込みプレビューがこれより小さい場合だけ現像します。</param>
	/// <returns>読み込んだ画像。現像できない場合は、必要な大きさより小さいプレビューを返します。向きは直していないため、表示や縮小の前に <see cref="IMagickImage.AutoOrient"/> を呼び出してください。</returns>
	public MagickImage CreateImage(uint requiredLongSide) {
		if (this._preview is not null && this.IsPreviewSufficient(requiredLongSide)) {
			try {
				return this.CreatePreviewImage(this._preview);
			} catch (MagickException) {
				// プレビューが壊れている。現像した画像を使う
			}
		}
		try {
			return new MagickImage(this._filePath, CreateReadSettings());
		} catch (MagickException) when (this._preview is not null) {
			// 新しい機種の圧縮方式など、サイズは読めても現像できない RAW がある。小さくても、プレビューがあれば表示できる
			return this.CreatePreviewImage(this._preview);
		}
	}

	/// <summary>
	/// 埋め込みプレビューと、そのサイズを取り出します。
	/// </summary>
	/// <param name="header">ヘッダーだけを読み込んだ画像。</param>
	/// <returns>プレビューとサイズ。プレビューが無い場合や、JPEG として読めない場合のプレビューは <c>null</c>。</returns>
	private static (byte[]? Preview, (uint Width, uint Height) Size) ReadPreview(MagickImage header) {
		if (header.GetProfile(PreviewProfileName)?.ToByteArray() is not { } preview) {
			return default;
		}
		try {
			var info = new MagickImageInfo(preview, new MagickReadSettings {
				Format = MagickFormat.Jpeg
			});
			return (preview, (info.Width, info.Height));
		} catch (MagickException) {
			return default;
		}
	}

	/// <summary>
	/// 埋め込みプレビューが、必要な大きさを満たすかどうかを判定します。
	/// </summary>
	/// <param name="requiredLongSide">必要な長辺の大きさ。</param>
	/// <returns>満たす場合は <c>true</c>。</returns>
	private bool IsPreviewSufficient(uint requiredLongSide) {
		// 現像しても元の大きさより大きくはならないため、元の大きさがあれば足りる
		var longSide = Math.Min(requiredLongSide, Math.Max(this._rawWidth, this._rawHeight));
		return Math.Max(this._previewSize.Width, this._previewSize.Height) >= longSide * SufficientPreviewRatio;
	}

	/// <summary>
	/// 埋め込みプレビューを読み込み、向きを RAW 本体に揃えます。
	/// </summary>
	/// <param name="content">プレビューの内容。</param>
	/// <returns>プレビュー。</returns>
	private MagickImage CreatePreviewImage(byte[] content) {
		var preview = new MagickImage(content, MagickFormat.Jpeg);
		this.AlignOrientation(preview);
		return preview;
	}

	/// <summary>
	/// プレビューの向きを、RAW 本体を表示したときの向きに揃えます。
	/// プレビューに向きが記録されているとは限らず、記録されていない場合は、回転済みのプレビューにも本体の向きが補われているためです。
	/// </summary>
	/// <param name="preview">埋め込みプレビュー。</param>
	private void AlignOrientation(MagickImage preview) {
		if (this._orientation is Orientation.Undefined or Orientation.TopLeft) {
			return;
		}
		// 縦横の関係が RAW 本体と違うプレビューは、カメラがあらかじめ回転して記録したものなので、それ以上回転しない
		var isSameAspect = (preview.Width >= preview.Height) == (this._rawWidth >= this._rawHeight);
		preview.Orientation = isSameAspect ? this._orientation : Orientation.TopLeft;
	}

	/// <summary>
	/// 表示したときのサイズを求めます。
	/// </summary>
	/// <returns>幅と高さ。</returns>
	private (int Width, int Height) GetDisplaySize() {
		// 画素が斜めに並ぶセンサー（富士フイルムのスーパー CCD ハニカム）の RAW は、現像するまで斜めのままの正方形に近いサイズになり、
		// 表示したときの縦横比と合わないため、プレビューのサイズを使う
		var isDiagonalSensor = this._preview is not null
			&& IsNearlySquare(this._rawWidth, this._rawHeight)
			&& !IsNearlySquare(this._previewSize.Width, this._previewSize.Height);
		var (width, height) = isDiagonalSensor ? this._previewSize : (this._rawWidth, this._rawHeight);
		// 画像の向きが 5〜8 の画像は、90 度または 270 度回転して表示される
		return (int)this._orientation is >= 5 and <= 8 ? ((int)height, (int)width) : ((int)width, (int)height);
	}

	/// <summary>
	/// ほぼ正方形かどうかを判定します。
	/// </summary>
	/// <param name="width">幅。</param>
	/// <param name="height">高さ。</param>
	/// <returns>ほぼ正方形の場合は <c>true</c>。</returns>
	private static bool IsNearlySquare(uint width, uint height) {
		return Math.Min(width, height) >= Math.Max(width, height) * NearlySquareRatio;
	}

	/// <summary>
	/// RAW として読み込むための設定を作ります。機種ごとの違いは ImageMagick の RAW 読み込み（LibRaw）が中身から判定します。
	/// </summary>
	/// <param name="defines">RAW の読み込み方の指定。</param>
	/// <returns>読み込みの設定。</returns>
	private static MagickReadSettings CreateReadSettings(DngReadDefines? defines = null) {
		var settings = defines is null ? new MagickReadSettings() : new MagickReadSettings(defines);
		settings.Format = MagickFormat.Dng;
		return settings;
	}
}