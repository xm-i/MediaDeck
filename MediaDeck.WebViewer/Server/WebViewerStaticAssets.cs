using System.Reflection;

namespace MediaDeck.WebViewer.Server;

/// <summary>
/// スマートフォン向け画面の HTML / JS / CSS（埋め込みリソース）
/// </summary>
internal sealed class WebViewerStaticAssets {
	/// <summary>
	/// 配信するパスと、埋め込みリソース名・Content-Type の対応
	/// </summary>
	private static readonly (string RequestPath, string ResourceName, string ContentType)[] AssetDefinitions = [
		("/", "wwwroot/index.html", "text/html; charset=utf-8"),
		("/app.js", "wwwroot/app.js", "text/javascript; charset=utf-8"),
		("/app.css", "wwwroot/app.css", "text/css; charset=utf-8"),
	];

	private readonly Dictionary<string, (byte[] Content, string ContentType)> _assets;

	/// <summary>
	/// <see cref="WebViewerStaticAssets"/> クラスの新しいインスタンスを初期化し、埋め込みリソースを読み込みます。
	/// </summary>
	/// <exception cref="InvalidOperationException">埋め込みリソースが見つからない場合</exception>
	public WebViewerStaticAssets() {
		var assembly = typeof(WebViewerStaticAssets).Assembly;
		this._assets = AssetDefinitions.ToDictionary(
			x => x.RequestPath,
			x => (ReadResource(assembly, x.ResourceName), x.ContentType),
			StringComparer.Ordinal);
	}

	/// <summary>
	/// 配信するパスの一覧
	/// </summary>
	public static IEnumerable<string> RequestPaths {
		get {
			return AssetDefinitions.Select(x => x.RequestPath);
		}
	}

	/// <summary>
	/// 指定したパスの内容を取得します。
	/// </summary>
	/// <param name="requestPath">要求されたパス</param>
	/// <param name="content">内容</param>
	/// <param name="contentType">Content-Type</param>
	/// <returns>見つかった場合は true</returns>
	public bool TryGet(string requestPath, out byte[] content, out string contentType) {
		if (this._assets.TryGetValue(requestPath, out var asset)) {
			content = asset.Content;
			contentType = asset.ContentType;
			return true;
		}
		content = [];
		contentType = string.Empty;
		return false;
	}

	/// <summary>
	/// 埋め込みリソースを読み込みます。
	/// </summary>
	/// <param name="assembly">リソースを含むアセンブリ</param>
	/// <param name="resourceName">リソース名</param>
	/// <returns>内容</returns>
	/// <exception cref="InvalidOperationException">リソースが見つからない場合</exception>
	private static byte[] ReadResource(Assembly assembly, string resourceName) {
		using var stream = assembly.GetManifestResourceStream(resourceName)
			?? throw new InvalidOperationException($"Embedded resource not found: {resourceName}");
		using var memory = new MemoryStream();
		stream.CopyTo(memory);
		return memory.ToArray();
	}
}