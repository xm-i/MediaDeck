using System.Net;
using System.Reflection;
using System.Text;

namespace MediaDeck.WebViewer.Server;

/// <summary>
/// スマートフォン向け画面の HTML / JS / CSS（埋め込みリソース）
/// </summary>
internal sealed class WebViewerStaticAssets {
	/// <summary>
	/// 配信するパスと、埋め込みリソース名・Content-Type の対応
	/// </summary>
	private static readonly (string RequestPath, string ResourceName, string ContentType)[] AssetDefinitions = [
		(IndexPath, "wwwroot/index.html", "text/html; charset=utf-8"),
		("/app.js", "wwwroot/app.js", "text/javascript; charset=utf-8"),
		("/browse.js", "wwwroot/browse.js", "text/javascript; charset=utf-8"),
		("/gestures.js", "wwwroot/gestures.js", "text/javascript; charset=utf-8"),
		("/playback.js", "wwwroot/playback.js", "text/javascript; charset=utf-8"),
		("/reader.js", "wwwroot/reader.js", "text/javascript; charset=utf-8"),
		("/track.js", "wwwroot/track.js", "text/javascript; charset=utf-8"),
		("/app.css", "wwwroot/app.css", "text/css; charset=utf-8"),
	];

	/// <summary>
	/// 画面の HTML のパス
	/// </summary>
	public const string IndexPath = "/";

	/// <summary>
	/// 画面の HTML で、言語タグに置き換える目印
	/// </summary>
	public const string LanguagePlaceholder = "__MEDIADECK_LANG__";

	/// <summary>
	/// 画面の HTML で、ログイン画面の見出しに置き換える目印
	/// </summary>
	public const string LoginTitlePlaceholder = "__MEDIADECK_LOGIN_TITLE__";

	/// <summary>
	/// 画面の HTML で、検索入力欄のラベルに置き換える目印
	/// </summary>
	public const string SearchLabelPlaceholder = "__MEDIADECK_SEARCH_LABEL__";

	/// <summary>
	/// 画面の HTML で、種別選択欄のラベルに置き換える目印
	/// </summary>
	public const string TypeLabelPlaceholder = "__MEDIADECK_TYPE_LABEL__";

	/// <summary>
	/// 画面の HTML で、並べ替え選択欄のラベルに置き換える目印
	/// </summary>
	public const string SortLabelPlaceholder = "__MEDIADECK_SORT_LABEL__";

	/// <summary>
	/// 画面の HTML で、フォルダ・タグ・アルバムをたどって選ぶ画面のラベルに置き換える目印
	/// </summary>
	public const string BrowseLabelPlaceholder = "__MEDIADECK_BROWSE_LABEL__";

	/// <summary>
	/// 画面の HTML で、情報パネルの見出しに置き換える目印
	/// </summary>
	public const string InfoTitlePlaceholder = "__MEDIADECK_INFO_TITLE__";

	/// <summary>
	/// 画面の HTML で、ページを選ぶスライダーのラベルに置き換える目印
	/// </summary>
	public const string PageLabelPlaceholder = "__MEDIADECK_PAGE_LABEL__";

	/// <summary>
	/// 画面の HTML で、文言の JSON に置き換える目印
	/// </summary>
	public const string StringsPlaceholder = "__MEDIADECK_STRINGS__";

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
	/// 画面の HTML に、言語タグと文言を埋め込みます。
	/// </summary>
	/// <param name="template">画面の HTML（目印を含むもの）</param>
	/// <param name="strings">文言</param>
	/// <param name="stringsJson">文言の JSON。HTML の中に置くため、<c>&lt;</c> などがエスケープされた JSON にすること</param>
	/// <returns>埋め込んだ HTML</returns>
	public static byte[] RenderIndex(byte[] template, IReadOnlyDictionary<string, string> strings, string stringsJson) {
		var html = Encoding.UTF8.GetString(template)
			.Replace(LanguagePlaceholder, EncodeString(strings, "LanguageTag"), StringComparison.Ordinal)
			.Replace(LoginTitlePlaceholder, EncodeString(strings, "LoginTitle"), StringComparison.Ordinal)
			.Replace(SearchLabelPlaceholder, EncodeString(strings, "SearchPlaceholder"), StringComparison.Ordinal)
			.Replace(TypeLabelPlaceholder, EncodeString(strings, "TypeLabel"), StringComparison.Ordinal)
			.Replace(SortLabelPlaceholder, EncodeString(strings, "SortLabel"), StringComparison.Ordinal)
			.Replace(BrowseLabelPlaceholder, EncodeString(strings, "Browse"), StringComparison.Ordinal)
			.Replace(InfoTitlePlaceholder, EncodeString(strings, "Info"), StringComparison.Ordinal)
			.Replace(PageLabelPlaceholder, EncodeString(strings, "Page"), StringComparison.Ordinal)
			// 文言 JSON 内にプレースホルダー文字列が含まれる場合に誤置換されないよう最後に置き換える
			.Replace(StringsPlaceholder, stringsJson, StringComparison.Ordinal);
		return Encoding.UTF8.GetBytes(html);
	}

	/// <summary>
	/// 指定した文言キーの値を HTML エスケープして返します。
	/// </summary>
	/// <param name="strings">文言辞書。</param>
	/// <param name="key">取得するキー。</param>
	/// <returns>HTML エスケープ済みの文字列。</returns>
	private static string EncodeString(IReadOnlyDictionary<string, string> strings, string key) {
		return strings.TryGetValue(key, out var value) ? WebUtility.HtmlEncode(value) : string.Empty;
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