namespace MediaDeck.Composition.Constants;

/// <summary>
/// 配布元（GitHub リポジトリ・Microsoft Store）の URL を一か所にまとめた定数
/// </summary>
public static class AppLinkConstants {
	/// <summary>
	/// GitHub リポジトリの URL
	/// </summary>
	public const string RepositoryUrl = "https://github.com/xm-i/MediaDeck";

	/// <summary>
	/// GitHub のリリース一覧ページの URL
	/// </summary>
	public const string ReleasesPageUrl = RepositoryUrl + "/releases";

	/// <summary>
	/// GitHub の最新リリース取得 API の URL
	/// </summary>
	public const string LatestReleaseApiUrl = "https://api.github.com/repos/xm-i/MediaDeck/releases/latest";

	/// <summary>
	/// GitHub リポジトリ内のファイルの内容を取得する URL の先頭部分（この後にタグ名とファイルのパスを続ける）
	/// </summary>
	public const string RawContentBaseUrl = "https://raw.githubusercontent.com/xm-i/MediaDeck";

	/// <summary>
	/// Microsoft Store の製品ページの URI
	/// </summary>
	public const string MicrosoftStoreProductUri = "ms-windows-store://pdp/?ProductId=9P4G7D3P2XM4";

	/// <summary>
	/// オフライン逆ジオコーディング用データベースのマニフェスト URL
	/// </summary>
	public const string GeocodingManifestUrl = "https://data.mediadeck.xm-i.net/geocoding/v1/manifest.json";

	/// <summary>
	/// HTTP 要求の User-Agent を作ります。
	/// </summary>
	/// <param name="versionText">アプリのバージョン（例: 1.2.0）</param>
	/// <returns>User-Agent の文字列</returns>
	public static string CreateUserAgent(string versionText) {
		return $"MediaDeck/{versionText} (+{RepositoryUrl})";
	}
}