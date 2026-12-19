using MediaDeck.Composition.Interfaces;

namespace MediaDeck.WebViewer.Localization;

/// <summary>
/// スマートフォン向け画面で使う文言のリソースキー
/// </summary>
/// <remarks>
/// 画面の文言もアプリ本体と同じ .resw で管理し、サーバーの開始時にアプリの表示言語で解決して画面へ渡します。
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
		"ResultCountFormat",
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
	];

	/// <summary>
	/// 現在の表示言語で文言を解決します。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>名前（接頭辞を除いたもの）と文言の対応表</returns>
	public static IReadOnlyDictionary<string, string> Resolve(IStringProvider stringProvider) {
		return Names.ToDictionary(x => x, x => stringProvider.GetString(KeyPrefix + x), StringComparer.Ordinal);
	}
}