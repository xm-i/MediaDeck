using System.Globalization;

namespace MediaDeck.Core.Services.Geocoding;

/// <summary>
/// 逆ジオコーディングで扱う 11 言語の正規化、国ごとの主要言語判定、および表示名整形を行います。
/// </summary>
internal static class GeocodingLanguageResolver {
	private const string FallbackLanguage = "en";

	/// <summary>
	/// 地理データベースに格納されている対応 11 言語の一覧。
	/// </summary>
	public static IReadOnlyList<string> SupportedLanguages {
		get;
	} = ["en", "ja", "zh-Hans", "zh-Hant", "ko", "de", "es", "fr", "pt-BR", "ru", "it"];

	private static readonly HashSet<string> EastAsianLanguages = new(StringComparer.Ordinal) {
		"ja",
		"zh-Hans",
		"zh-Hant",
		"ko",
	};

	/// <summary>
	/// 国コードごとの主要言語（<c>primary_name</c> がその言語であることを期待できる国）。
	/// <c>tools/geocoding/query_geocoding_db.py</c> の定義と一致させます。
	/// </summary>
	private static readonly Dictionary<string, HashSet<string>> CountryPrimaryLanguages = new(StringComparer.OrdinalIgnoreCase) {
		["JP"] = new(StringComparer.Ordinal) { "ja" },
		["CN"] = new(StringComparer.Ordinal) { "zh-Hans" },
		["SG"] = new(StringComparer.Ordinal) { "zh-Hans", "en" },
		["TW"] = new(StringComparer.Ordinal) { "zh-Hant" },
		["HK"] = new(StringComparer.Ordinal) { "zh-Hant", "en" },
		["MO"] = new(StringComparer.Ordinal) { "zh-Hant" },
		["KR"] = new(StringComparer.Ordinal) { "ko" },
		["DE"] = new(StringComparer.Ordinal) { "de" },
		["AT"] = new(StringComparer.Ordinal) { "de" },
		["CH"] = new(StringComparer.Ordinal) { "de", "fr", "it" },
		["LI"] = new(StringComparer.Ordinal) { "de" },
		["FR"] = new(StringComparer.Ordinal) { "fr" },
		["MC"] = new(StringComparer.Ordinal) { "fr" },
		["IT"] = new(StringComparer.Ordinal) { "it" },
		["SM"] = new(StringComparer.Ordinal) { "it" },
		["VA"] = new(StringComparer.Ordinal) { "it" },
		["ES"] = new(StringComparer.Ordinal) { "es" },
		["MX"] = new(StringComparer.Ordinal) { "es" },
		["AR"] = new(StringComparer.Ordinal) { "es" },
		["CO"] = new(StringComparer.Ordinal) { "es" },
		["CL"] = new(StringComparer.Ordinal) { "es" },
		["PE"] = new(StringComparer.Ordinal) { "es" },
		["EC"] = new(StringComparer.Ordinal) { "es" },
		["UY"] = new(StringComparer.Ordinal) { "es" },
		["PY"] = new(StringComparer.Ordinal) { "es" },
		["BO"] = new(StringComparer.Ordinal) { "es" },
		["VE"] = new(StringComparer.Ordinal) { "es" },
		["CU"] = new(StringComparer.Ordinal) { "es" },
		["DO"] = new(StringComparer.Ordinal) { "es" },
		["GT"] = new(StringComparer.Ordinal) { "es" },
		["HN"] = new(StringComparer.Ordinal) { "es" },
		["NI"] = new(StringComparer.Ordinal) { "es" },
		["CR"] = new(StringComparer.Ordinal) { "es" },
		["PA"] = new(StringComparer.Ordinal) { "es" },
		["SV"] = new(StringComparer.Ordinal) { "es" },
		["PR"] = new(StringComparer.Ordinal) { "es" },
		["BR"] = new(StringComparer.Ordinal) { "pt-BR" },
		["RU"] = new(StringComparer.Ordinal) { "ru" },
		["BY"] = new(StringComparer.Ordinal) { "ru" },
		["US"] = new(StringComparer.Ordinal) { "en" },
		["GB"] = new(StringComparer.Ordinal) { "en" },
		["CA"] = new(StringComparer.Ordinal) { "en", "fr" },
		["AU"] = new(StringComparer.Ordinal) { "en" },
		["NZ"] = new(StringComparer.Ordinal) { "en" },
		["IE"] = new(StringComparer.Ordinal) { "en" },
	};

	/// <summary>
	/// 言語タグ（BCP-47）を地理データベースの対応言語コードへ正規化します。
	/// 省略時または空白時は <see cref="CultureInfo.CurrentUICulture"/> を使用します。
	/// </summary>
	/// <param name="languageTag">言語タグ。</param>
	/// <returns>対応 11 言語のいずれか。非対応の場合は <c>"en"</c>。</returns>
	public static string ResolveLanguage(string? languageTag) {
		if (string.IsNullOrWhiteSpace(languageTag)) {
			return ResolveLanguage(CultureInfo.CurrentUICulture);
		}

		try {
			return ResolveLanguage(CultureInfo.GetCultureInfo(languageTag.Trim()));
		} catch (CultureNotFoundException) {
			return FallbackLanguage;
		}
	}

	/// <summary>
	/// <see cref="CultureInfo"/> を地理データベースの対応言語コードへ正規化します。
	/// </summary>
	/// <param name="culture">対象のカルチャ。</param>
	/// <returns>対応 11 言語のいずれか。非対応の場合は <c>"en"</c>。</returns>
	public static string ResolveLanguage(CultureInfo culture) {
		ArgumentNullException.ThrowIfNull(culture);

		for (var current = culture; !string.IsNullOrEmpty(current.Name); current = current.Parent) {
			var name = current.Name;
			if (name.Equals("zh-CN", StringComparison.OrdinalIgnoreCase)
				|| name.Equals("zh-SG", StringComparison.OrdinalIgnoreCase)
				|| name.Equals("zh-Hans", StringComparison.OrdinalIgnoreCase)
				|| name.StartsWith("zh-Hans-", StringComparison.OrdinalIgnoreCase)) {
				return "zh-Hans";
			}
			if (name.Equals("zh-TW", StringComparison.OrdinalIgnoreCase)
				|| name.Equals("zh-HK", StringComparison.OrdinalIgnoreCase)
				|| name.Equals("zh-MO", StringComparison.OrdinalIgnoreCase)
				|| name.Equals("zh-Hant", StringComparison.OrdinalIgnoreCase)
				|| name.StartsWith("zh-Hant-", StringComparison.OrdinalIgnoreCase)) {
				return "zh-Hant";
			}
			if (name.Equals("zh", StringComparison.OrdinalIgnoreCase)) {
				return "zh-Hans";
			}
			if (name.Equals("pt", StringComparison.OrdinalIgnoreCase)
				|| name.StartsWith("pt-", StringComparison.OrdinalIgnoreCase)) {
				return "pt-BR";
			}

			var matched = SupportedLanguages.FirstOrDefault(x => string.Equals(x, name, StringComparison.OrdinalIgnoreCase));
			if (matched is not null) {
				return matched;
			}
		}

		return FallbackLanguage;
	}

	/// <summary>
	/// 指定した言語が、指定国コードの主要言語に含まれるか判定します。
	/// </summary>
	/// <param name="countryCode">ISO 2 文字国コード。</param>
	/// <param name="lang">正規化済み言語コード。</param>
	/// <returns>主要言語に含まれる場合は <see langword="true"/>。</returns>
	public static bool IsPrimaryLanguageForCountry(string? countryCode, string lang) {
		if (string.IsNullOrEmpty(countryCode)) {
			return false;
		}
		return CountryPrimaryLanguages.TryGetValue(countryCode, out var langs) && langs.Contains(lang);
	}

	/// <summary>
	/// 広域から詳細の順に並んだ住所階層から、言語に応じた表示名を組み立てます。
	/// 連続する同一名称は 1 つに集約します。
	/// </summary>
	/// <param name="addresses">広域→詳細順の住所階層。</param>
	/// <param name="lang">正規化済み言語コード。</param>
	/// <returns>整形された表示名。空の場合は <see langword="null"/>。</returns>
	public static string? FormatDisplayName(IReadOnlyList<ReverseGeocodingAddress> addresses, string lang) {
		ArgumentNullException.ThrowIfNull(addresses);
		if (addresses.Count == 0) {
			return null;
		}

		var parts = new List<string>(addresses.Count);
		foreach (var address in addresses) {
			if (string.IsNullOrWhiteSpace(address.Name)) {
				continue;
			}
			if (parts.Count > 0 && string.Equals(parts[^1], address.Name, StringComparison.OrdinalIgnoreCase)) {
				continue;
			}
			parts.Add(address.Name);
		}

		if (parts.Count == 0) {
			return null;
		}

		if (EastAsianLanguages.Contains(lang)) {
			return string.Join(' ', parts);
		}

		parts.Reverse();
		return string.Join(", ", parts);
	}
}