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
/// <item><description>日付の形式と週の始まりの曜日は、利用者がアプリの設定で選んでいれば、書式のカルチャのその部分だけを置き換える。</description></item>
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
	/// 書式のカルチャのうち、アプリの設定で選ばれた日付の形式と週の始まりの曜日だけを置き換えます。
	/// </summary>
	/// <param name="formatCulture">元になる書式のカルチャ。</param>
	/// <param name="shortDatePattern">短い日付の書式（<c>yyyy/MM/dd</c> など）。置き換えない場合は <see langword="null"/>。</param>
	/// <param name="firstDayOfWeek">週の始まりの曜日。置き換えない場合は <see langword="null"/>。存在しない曜日は無視する。</param>
	/// <returns>置き換えた読み取り専用のカルチャ。置き換えるものがない場合は <paramref name="formatCulture"/> のまま。</returns>
	public static CultureInfo Customize(CultureInfo formatCulture, string? shortDatePattern, DayOfWeek? firstDayOfWeek) {
		ArgumentNullException.ThrowIfNull(formatCulture);
		var firstDay = firstDayOfWeek is { } day && Enum.IsDefined(day) ? firstDayOfWeek : null;
		if (string.IsNullOrEmpty(shortDatePattern) && firstDay is null) {
			return formatCulture;
		}

		var customized = (CultureInfo)formatCulture.Clone();
		var format = customized.DateTimeFormat;
		if (!string.IsNullOrEmpty(shortDatePattern)) {
			// 地域設定が和暦などの場合も、選んだ形式の見本どおり西暦で表示する
			if (format.Calendar is not GregorianCalendar
				&& customized.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault() is { } gregorianCalendar) {
				format.Calendar = gregorianCalendar;
			}
			format.ShortDatePattern = shortDatePattern;
			// 書式の中の「/」は区切りの記号に置き換えられるため、ドイツ語の「.」などにならないよう、区切りも書式に合わせる
			format.DateSeparator = shortDatePattern.FirstOrDefault(x => !char.IsAsciiLetter(x), '/').ToString();
		}
		if (firstDay is { } value) {
			format.FirstDayOfWeek = value;
		}
		return CultureInfo.ReadOnly(customized);
	}

	/// <summary>
	/// アプリの設定で日付の形式や週の始まりを置き換える前の、書式のカルチャを取得します。
	/// </summary>
	/// <param name="formatCulture">書式のカルチャ。</param>
	/// <returns>置き換える前のカルチャ。Windows の地域設定で利用者が変えた書式は残る。</returns>
	public static CultureInfo WithoutCustomization(CultureInfo formatCulture) {
		ArgumentNullException.ThrowIfNull(formatCulture);
		return new CultureInfo(formatCulture.Name);
	}

	/// <summary>
	/// 表示言語とアプリの設定に合わせたカルチャを、現在のスレッドと以降に作られるスレッドの既定に設定します。
	/// </summary>
	/// <param name="languageTag">表示言語の言語タグ。</param>
	/// <param name="shortDatePattern">アプリの設定で選ばれた短い日付の書式。選ばれていない場合は <see langword="null"/>。</param>
	/// <param name="firstDayOfWeek">アプリの設定で選ばれた週の始まりの曜日。選ばれていない場合は <see langword="null"/>。</param>
	public static void Apply(string? languageTag, string? shortDatePattern, DayOfWeek? firstDayOfWeek) {
		// 表示言語が分からない場合も、日付の形式と週の始まりの設定は反映する
		var (uiCulture, baseFormatCulture) = Resolve(languageTag, CultureInfo.CurrentCulture) ?? (CultureInfo.CurrentUICulture, CultureInfo.CurrentCulture);
		var formatCulture = Customize(baseFormatCulture, shortDatePattern, firstDayOfWeek);
		CultureInfo.DefaultThreadCurrentUICulture = uiCulture;
		CultureInfo.DefaultThreadCurrentCulture = formatCulture;
		CultureInfo.CurrentUICulture = uiCulture;
		CultureInfo.CurrentCulture = formatCulture;
	}
}