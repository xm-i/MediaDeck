using System.Globalization;

namespace MediaDeck.Common.Utilities;

/// <summary>
/// アプリの表示言語に合わせて、.NET の UI カルチャと書式のカルチャを決めるユーティリティ。
/// </summary>
/// <remarks>
/// UI の文言はアプリの表示言語で表示されるが、.NET のカルチャは既定では Windows の設定のままになるため、
/// 日付・数値の書式やファイルサイズの単位が文言の言語と食い違うことがある。次の方針でそろえる。
/// <list type="bullet">
/// <item><description>UI カルチャ（<see cref="CultureInfo.CurrentUICulture"/>）は常に表示言語にする。</description></item>
/// <item><description>書式のカルチャ（<see cref="CultureInfo.CurrentCulture"/>）は、Windows の地域設定の言語が表示言語と同じならその地域設定を尊重し
/// （英語表示で英国の日付書式を使う場合など）、異なる場合は表示言語の既定の地域の書式にする。</description></item>
/// </list>
/// </remarks>
public static class AppCultureResolver {
	/// <summary>
	/// 表示言語と Windows の地域設定から、UI カルチャと書式のカルチャを決めます。
	/// </summary>
	/// <param name="languageTag">表示言語の言語タグ（<c>ja</c>、<c>zh-Hans</c>、<c>pt-BR</c> など）。</param>
	/// <param name="regionalCulture">Windows の地域設定のカルチャ。</param>
	/// <returns>UI カルチャと書式のカルチャ。言語タグが空または不正な場合は <see langword="null"/>（変更しない）。</returns>
	public static (CultureInfo UICulture, CultureInfo FormatCulture)? Resolve(string? languageTag, CultureInfo regionalCulture) {
		ArgumentNullException.ThrowIfNull(regionalCulture);
		if (string.IsNullOrWhiteSpace(languageTag)) {
			return null;
		}

		CultureInfo uiCulture;
		try {
			uiCulture = CultureInfo.GetCultureInfo(languageTag.Trim());
		} catch (CultureNotFoundException) {
			return null;
		}
		if (uiCulture.Equals(CultureInfo.InvariantCulture)) {
			return null;
		}

		if (string.Equals(regionalCulture.TwoLetterISOLanguageName, uiCulture.TwoLetterISOLanguageName, StringComparison.OrdinalIgnoreCase)) {
			return (uiCulture, regionalCulture);
		}

		try {
			return (uiCulture, CultureInfo.CreateSpecificCulture(GetDefaultRegionCultureName(uiCulture.Name)));
		} catch (ArgumentException) {
			return (uiCulture, regionalCulture);
		}
	}

	/// <summary>
	/// 表示言語の既定の地域を決めるときに使う、カルチャの名前を取得します。
	/// </summary>
	/// <param name="cultureName">表示言語のカルチャの名前。</param>
	/// <returns>繁体字中国語は台湾。.NET に任せると香港になり、日付が「日/月/年」の順になるため。それ以外は渡された名前のまま。</returns>
	private static string GetDefaultRegionCultureName(string cultureName) {
		return string.Equals(cultureName, "zh-Hant", StringComparison.OrdinalIgnoreCase) ? "zh-TW" : cultureName;
	}

	/// <summary>
	/// 表示言語に合わせたカルチャを、現在のスレッドと以降に作られるスレッドの既定に設定します。
	/// </summary>
	/// <param name="languageTag">表示言語の言語タグ。</param>
	/// <returns>カルチャを変更した場合は <see langword="true"/>。</returns>
	public static bool Apply(string? languageTag) {
		if (Resolve(languageTag, CultureInfo.CurrentCulture) is not var (uiCulture, formatCulture)) {
			return false;
		}
		CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
		CultureInfo.DefaultThreadCurrentCulture = formatCulture;
		CultureInfo.CurrentUICulture = uiCulture;
		CultureInfo.CurrentCulture = formatCulture;
		return true;
	}
}