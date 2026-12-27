namespace MediaDeck.Composition.Utils;

/// <summary>
/// サムネイルのファイル名の末尾を決め、透明な部分があるかどうかをファイル名から判定するクラス。
/// </summary>
/// <remarks>
/// 透明な画像の下には市松模様を敷く。一覧を表示するたびに画像の中身を調べずに済むように、透明かどうかを保存するときにファイル名へ記録する。
/// 以前のバージョンや、WebP を表示できない PC で作った JPEG のサムネイルもあるため、拡張子は画像の中身に合わせる。
/// </remarks>
public static class ThumbnailFileName {
	/// <summary>
	/// 透明な部分がないサムネイルの末尾
	/// </summary>
	public const string OpaqueSuffix = ".webp";

	/// <summary>
	/// 透明な部分があるサムネイルの末尾
	/// </summary>
	public const string TransparentSuffix = "-alpha.webp";

	/// <summary>
	/// JPEG のサムネイルの末尾。以前のバージョンと、WebP を表示できない PC で作ったものが当てはまる
	/// </summary>
	public const string JpegSuffix = ".jpg";

	/// <summary>
	/// サムネイルの中身から、ファイル名の末尾を決めます。
	/// </summary>
	/// <param name="thumbnail">サムネイルの中身</param>
	/// <returns>ファイル名の末尾（拡張子を含む）</returns>
	public static string GetSuffix(ReadOnlySpan<byte> thumbnail) {
		if (!IsWebP(thumbnail)) {
			return JpegSuffix;
		}
		return HasAlpha(thumbnail) ? TransparentSuffix : OpaqueSuffix;
	}

	/// <summary>
	/// サムネイルの相対パスの末尾を、新しい中身に合わせて付け替えます。
	/// </summary>
	/// <param name="relativePath">今のサムネイルの相対パス</param>
	/// <param name="thumbnail">新しいサムネイルの中身</param>
	/// <returns>新しいサムネイルの相対パス</returns>
	public static string ReplaceSuffix(string relativePath, ReadOnlySpan<byte> thumbnail) {
		ArgumentNullException.ThrowIfNull(relativePath);
		var suffix = IsTransparent(relativePath) ? TransparentSuffix : Path.GetExtension(relativePath);
		return relativePath[..^suffix.Length] + GetSuffix(thumbnail);
	}

	/// <summary>
	/// 透明な部分があるサムネイルかどうかを、ファイル名から判定します。
	/// </summary>
	/// <param name="pathOrUri">サムネイルのパスまたは URI。ない場合は null</param>
	/// <returns>透明な部分がある場合は true</returns>
	public static bool IsTransparent(string? pathOrUri) {
		var path = pathOrUri.AsSpan();
		// 作り直したサムネイルの URI には、読み込み直すための値が「?」に続けて付いている
		var query = path.IndexOf('?');
		return (query < 0 ? path : path[..query]).EndsWith(TransparentSuffix, StringComparison.OrdinalIgnoreCase);
	}

	/// <summary>
	/// 画像の中身が WebP かどうかを判定します。
	/// </summary>
	/// <param name="content">画像の中身</param>
	/// <returns>WebP の場合は true</returns>
	private static bool IsWebP(ReadOnlySpan<byte> content) {
		return content.Length >= 12 && content[..4].SequenceEqual("RIFF"u8) && content[8..12].SequenceEqual("WEBP"u8);
	}

	/// <summary>
	/// サムネイルとして作った WebP に、透明な部分があるかどうかを判定します。
	/// </summary>
	/// <param name="webp">WebP の中身</param>
	/// <returns>透明な部分がある場合は true</returns>
	private static bool HasAlpha(ReadOnlySpan<byte> webp) {
		// 透明度やカラープロファイルを持つ WebP は、先頭に VP8X があり、その次のバイトの 0x10 が透明度の有無を表す
		return webp.Length > 20 && webp[12..16].SequenceEqual("VP8X"u8) && (webp[20] & 0x10) != 0;
	}
}