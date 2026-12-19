using MediaDeck.Composition.Enum;
using Microsoft.AspNetCore.StaticFiles;

namespace MediaDeck.WebViewer.Media;

/// <summary>
/// ファイルの拡張子から、ブラウザでの扱い方と Content-Type を判定するヘルパー
/// </summary>
internal static class MediaContentTypes {
	/// <summary>
	/// 主要なモバイルブラウザ（iOS Safari / Android Chrome）がそのまま表示できる画像の拡張子
	/// </summary>
	private static readonly HashSet<string> BrowserImageExtensions = new(StringComparer.OrdinalIgnoreCase) {
		".jpg", ".jpeg", ".jfif", ".png", ".gif", ".webp", ".bmp", ".avif"
	};

	/// <summary>
	/// 主要なモバイルブラウザが video 要素でそのまま再生できる見込みのある動画の拡張子。
	/// コーデックによっては再生できないため、画面側では再生できなかった場合に変換しながらの再生へ切り替える
	/// </summary>
	private static readonly HashSet<string> BrowserVideoExtensions = new(StringComparer.OrdinalIgnoreCase) {
		".mp4", ".m4v", ".mov", ".webm"
	};

	/// <summary>
	/// 拡張子から Content-Type を求めるプロバイダー
	/// </summary>
	private static readonly FileExtensionContentTypeProvider ContentTypeProvider = CreateContentTypeProvider();

	/// <summary>
	/// 判定できない場合の Content-Type
	/// </summary>
	public const string FallbackContentType = "application/octet-stream";

	/// <summary>
	/// Web ビューアでのファイルの開き方を判定します。
	/// </summary>
	/// <param name="mediaType">メディアの種別</param>
	/// <param name="filePath">ファイルのパス</param>
	/// <returns>開き方</returns>
	public static WebViewerOpenMode GetOpenMode(MediaType mediaType, string filePath) {
		return mediaType switch {
			MediaType.Image => WebViewerOpenMode.Image,
			MediaType.Video => IsBrowserPlayableVideo(filePath) ? WebViewerOpenMode.Video : WebViewerOpenMode.Stream,
			_ => WebViewerOpenMode.File
		};
	}

	/// <summary>
	/// ブラウザが変換なしで表示できる画像形式かどうかを判定します。
	/// </summary>
	/// <param name="filePath">ファイルのパス</param>
	/// <returns>そのまま表示できる場合は true</returns>
	public static bool IsBrowserDisplayableImage(string filePath) {
		return BrowserImageExtensions.Contains(Path.GetExtension(filePath));
	}

	/// <summary>
	/// ブラウザが video 要素でそのまま再生できる見込みのある動画形式かどうかを判定します。
	/// </summary>
	/// <param name="filePath">ファイルのパス</param>
	/// <returns>再生できる見込みがある場合は true</returns>
	public static bool IsBrowserPlayableVideo(string filePath) {
		return BrowserVideoExtensions.Contains(Path.GetExtension(filePath));
	}

	/// <summary>
	/// ファイルの Content-Type を取得します。
	/// </summary>
	/// <param name="filePath">ファイルのパス</param>
	/// <returns>Content-Type。判定できない場合は <see cref="FallbackContentType"/></returns>
	public static string GetContentType(string filePath) {
		return ContentTypeProvider.TryGetContentType(filePath, out var contentType) ? contentType : FallbackContentType;
	}

	/// <summary>
	/// 既定の対応表に、ブラウザでの再生に必要な拡張子を補ったプロバイダーを生成します。
	/// </summary>
	/// <returns>プロバイダー</returns>
	private static FileExtensionContentTypeProvider CreateContentTypeProvider() {
		var provider = new FileExtensionContentTypeProvider();
		// m4v は既定で video/x-m4v になり、Chrome では再生できないことがあるため中身と同じ MP4 として返す
		provider.Mappings[".m4v"] = "video/mp4";
		provider.Mappings[".jfif"] = "image/jpeg";
		provider.Mappings[".avif"] = "image/avif";
		provider.Mappings[".webp"] = "image/webp";
		return provider;
	}
}