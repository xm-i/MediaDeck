using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Localization;

namespace MediaDeck.WebViewer.Localization;

/// <summary>
/// スマートフォン向け画面で使う文言のリソースキー
/// </summary>
/// <remarks>
/// 画面の文言もアプリ本体と同じ .resw で管理し、ブラウザーの言語（対応していなければアプリの表示言語）で解決して画面へ渡します（<see cref="WebViewerLocalizedStrings"/>）。
/// 画面（app.js）では、キーから接頭辞 <see cref="KeyPrefix"/> を除いた名前で参照します。
/// </remarks>
internal static class WebViewerWebStrings {
	/// <summary>
	/// リソースキーの接頭辞
	/// </summary>
	public const string KeyPrefix = "WebViewerWeb_";

	/// <summary>
	/// 画面で使う文言の名前（接頭辞を除いたもの）
	/// </summary>
	public static IReadOnlyList<string> Names {
		get;
	} = [
		"LanguageTag",
		"SearchPlaceholder",
		"SearchButton",
		"TypeAll",
		"TypeImage",
		"TypeVideo",
		"TypePdf",
		"TypeArchive",
		"TypeLabel",
		"SuggestionsLabel",
		"SuggestTag",
		"SuggestFolder",
		"RemoveFilter",
		"SortLabel",
		"SortDefault",
		"SortReverse",
		"NoResults",
		"Loading",
		"LoadFailed",
		"LoginTitle",
		"LoginDescription",
		"LoginPinPlaceholder",
		"LoginButton",
		"LoginInvalid",
		"LoginLocked",
		"Close",
		"Previous",
		"Next",
		"Download",
		"OpenFile",
		"CopyExternalUrl",
		"CopyExternalUrlDone",
		"CopyExternalUrlManual",
		"UnsupportedVideo",
		"UnsupportedFile",
		"ImageLoadFailed",
		"Retry",
		"More",
		"Info",
		"InfoTakenTime",
		"InfoModifiedTime",
		"InfoResolution",
		"InfoFileSize",
		"InfoDuration",
		"InfoCamera",
		"InfoLens",
		"InfoRating",
		"Slideshow",
		"SlideshowStop",
		"SlideshowInterval",
		"SuggestAlbum",
		"Browse",
		"BrowseUp",
		"BrowseShow",
		"BrowseEmpty",
		"SuggestFilter",
		"RateAtLeast",
		"ResumedFormat",
		"SkipBack",
		"SkipForward",
		"PlaybackSpeed",
		"Read",
		"Page",
		"ReadLeftToRight",
		"ReadRightToLeft",
		"ReadResumedFormat",
	];

	/// <summary>
	/// 画面で使う複数形文言のベース名（接頭辞および <c>_One</c> / <c>_Other</c> などのサフィックスを除いたもの）
	/// </summary>
	public static IReadOnlyList<string> PluralNames {
		get;
	} = [
		"ResultCountFormat",
	];

	/// <summary>
	/// 現在の表示言語で文言を解決します。
	/// 複数形の文言は現在の表示言語で必須のサフィックスのみを問い合わせ、他言語へのフォールバックによる混在を防ぎます。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>名前（接頭辞を除いたもの）と文言の対応表</returns>
	public static IReadOnlyDictionary<string, string> Resolve(IStringProvider stringProvider) {
		var result = Names.ToDictionary(x => x, x => stringProvider.GetString(KeyPrefix + x), StringComparer.Ordinal);
		var languageTag = result.TryGetValue("LanguageTag", out var tag) ? tag : null;
		foreach (var category in PluralRules.GetRequiredCategories(languageTag)) {
			var suffix = PluralRules.GetSuffix(category);
			foreach (var name in PluralNames) {
				var resolvedName = name + suffix;
				result[resolvedName] = stringProvider.GetString(KeyPrefix + resolvedName);
			}
		}
		return result;
	}
}