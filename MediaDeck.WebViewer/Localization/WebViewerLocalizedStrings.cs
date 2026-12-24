using System.Collections.Concurrent;
using MediaDeck.Composition.Interfaces;

namespace MediaDeck.WebViewer.Localization;

/// <summary>
/// ブラウザーの言語ごとに解決した、画面で使う文言
/// </summary>
/// <remarks>
/// ブラウザーの <c>Accept-Language</c> に対応言語があればその言語で、なければアプリの表示言語で文言を返します。
/// アプリの表示言語の文言はサーバーの開始時に解決し、ほかの言語は初めて要求されたときに解決して使い回します。
/// </remarks>
internal sealed class WebViewerLocalizedStrings {
	private readonly IStringProvider _stringProvider;
	private readonly IReadOnlyDictionary<string, string> _defaultStrings;
	private readonly ConcurrentDictionary<string, IReadOnlyDictionary<string, string>> _cache = new(StringComparer.OrdinalIgnoreCase);

	/// <summary>
	/// <see cref="WebViewerLocalizedStrings"/> クラスの新しいインスタンスを初期化し、アプリの表示言語の文言を解決します。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public WebViewerLocalizedStrings(IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this._defaultStrings = WebViewerWebStrings.Resolve(stringProvider);
	}

	/// <summary>
	/// ブラウザーの言語に合わせた文言を取得します。
	/// </summary>
	/// <param name="acceptLanguage"><c>Accept-Language</c> ヘッダーの値</param>
	/// <returns>名前（接頭辞を除いたもの）と文言の対応表</returns>
	public IReadOnlyDictionary<string, string> Get(string? acceptLanguage) {
		var languageTag = WebViewerLanguageNegotiator.Negotiate(acceptLanguage);
		if (languageTag is null) {
			return this._defaultStrings;
		}
		return this._cache.GetOrAdd(languageTag, tag => WebViewerWebStrings.Resolve(this._stringProvider.ForLanguage(tag)));
	}
}