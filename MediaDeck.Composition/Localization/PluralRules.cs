using System.Globalization;

namespace MediaDeck.Composition.Localization;

/// <summary>
/// Unicode CLDR の基数（cardinal）複数形規則に基づいて、件数に対応するカテゴリとリソースキーを解決するヘルパー。
/// </summary>
public static class PluralRules {
	private static readonly PluralCategory[] _otherOnlyCategories = [
		PluralCategory.Other,
	];

	private static readonly PluralCategory[] _oneOtherCategories = [
		PluralCategory.One,
		PluralCategory.Other,
	];

	private static readonly PluralCategory[] _russianCategories = [
		PluralCategory.One,
		PluralCategory.Few,
		PluralCategory.Many,
		PluralCategory.Other,
	];

	/// <summary>
	/// BCP-47 言語タグ（セミコロン・カンマ区切りの複数指定を含む）からプライマリ言語サブタグを小文字で取り出します。
	/// </summary>
	/// <param name="languageTag">言語タグ（例: "pt-BR", "zh-Hans", "ja-JP;en-US"）。</param>
	/// <returns>正規化されたプライマリ言語サブタグ（例: "pt", "zh", "ja"）。空や空白のみの場合は空文字列。</returns>
	public static string NormalizePrimaryLanguage(string? languageTag) {
		if (string.IsNullOrWhiteSpace(languageTag)) {
			return string.Empty;
		}

		var trimmed = languageTag.AsSpan().Trim();
		var listEnd = trimmed.IndexOfAny(';', ',');
		var firstTag = listEnd >= 0 ? trimmed[..listEnd].Trim() : trimmed;
		var subtagEnd = firstTag.IndexOfAny('-', '_');
		var primary = subtagEnd >= 0 ? firstTag[..subtagEnd] : firstTag;

		return primary.ToString().ToLowerInvariant();
	}

	/// <summary>
	/// 指定された言語タグと整数件数から CLDR の基数複数形カテゴリを選択します。
	/// </summary>
	/// <param name="languageTag">言語タグ（例: "en-US", "fr", "ru-RU", "ja"）。</param>
	/// <param name="count">判定対象の整数件数。</param>
	/// <returns>選択された <see cref="PluralCategory"/>。</returns>
	public static PluralCategory SelectCategory(string? languageTag, long count) {
		// long.MinValue でもオーバーフローしないよう、符号なし整数へ安全に絶対値変換する
		ulong abs = count < 0 ? (ulong)-(count + 1) + 1UL : (ulong)count;
		var primary = NormalizePrimaryLanguage(languageTag);

		switch (primary) {
			case "ja":
			case "zh":
			case "ko":
				return PluralCategory.Other;
			case "en":
			case "de":
			case "es":
			case "it":
				return abs == 1 ? PluralCategory.One : PluralCategory.Other;
			case "fr":
			case "pt":
				return abs <= 1 ? PluralCategory.One : PluralCategory.Other;
			case "ru": {
					var mod10 = abs % 10;
					var mod100 = abs % 100;
					if (mod10 == 1 && mod100 != 11) {
						return PluralCategory.One;
					}
					if (mod10 is >= 2 and <= 4 && mod100 is < 12 or > 14) {
						return PluralCategory.Few;
					}
					return PluralCategory.Many;
				}
			default:
				// 未知または空の言語は既定言語（en-US）と同じ規則を適用し、該当キーが無ければ _Other へフォールバックさせる
				return abs == 1 ? PluralCategory.One : PluralCategory.Other;
		}
	}

	/// <summary>
	/// 指定された言語でリソースファイルに定義すべき複数形カテゴリの一覧を返します。
	/// </summary>
	/// <param name="languageTag">言語タグまたはリソースフォルダ名。</param>
	/// <returns>必須の <see cref="PluralCategory"/> 一覧。</returns>
	public static IReadOnlyList<PluralCategory> GetRequiredCategories(string? languageTag) {
		var primary = NormalizePrimaryLanguage(languageTag);
		return primary switch {
			"ja" or "zh" or "ko" => _otherOnlyCategories,
			"en" or "de" or "es" or "fr" or "pt" or "it" => _oneOtherCategories,
			"ru" => _russianCategories,
			_ => _otherOnlyCategories,
		};
	}

	/// <summary>
	/// 複数形カテゴリに対応するリソースキーのサフィックスを返します。
	/// </summary>
	/// <param name="category">複数形カテゴリ。</param>
	/// <returns>サフィックス文字列（例: "_One", "_Few", "_Many", "_Other"）。</returns>
	public static string GetSuffix(PluralCategory category) {
		return category switch {
			PluralCategory.One => "_One",
			PluralCategory.Few => "_Few",
			PluralCategory.Many => "_Many",
			_ => "_Other",
		};
	}

	/// <summary>
	/// 複数形キー検索の候補キー一覧を優先順に返します。
	/// </summary>
	/// <param name="baseKey">サフィックスを除いたベースキー。</param>
	/// <param name="languageTag">言語タグ。</param>
	/// <param name="count">判定対象の整数件数。</param>
	/// <returns>優先順の候補キー一覧。</returns>
	public static IReadOnlyList<string> GetCandidateKeys(string baseKey, string? languageTag, long count) {
		var category = SelectCategory(languageTag, count);
		if (category == PluralCategory.Other) {
			return [baseKey + "_Other", baseKey];
		}
		return [baseKey + GetSuffix(category), baseKey + "_Other", baseKey];
	}

	/// <summary>
	/// 複数形規則に従って候補キーからリソース文字列を解決し、書式を適用します。
	/// </summary>
	/// <param name="baseKey">サフィックスを除いたベースキー。</param>
	/// <param name="languageTag">言語タグ。</param>
	/// <param name="count">判定対象の整数件数。</param>
	/// <param name="tryGetString">キーに対応する文字列を返すデリゲート（見つからない場合は <c>null</c>）。</param>
	/// <param name="args">フォーマット引数。省略または空の場合は <paramref name="count"/> を <c>{0}</c> として渡す。</param>
	/// <returns>フォーマット済みのローカライズ文字列。ベースキーが空の場合は空文字列。</returns>
	public static string FormatPlural(string baseKey, string? languageTag, long count, Func<string, string?> tryGetString, params object?[]? args) {
		if (string.IsNullOrEmpty(baseKey)) {
			return string.Empty;
		}

		string? format = null;
		foreach (var candidateKey in GetCandidateKeys(baseKey, languageTag, count)) {
			var resolved = tryGetString(candidateKey);
			if (resolved != null) {
				format = resolved;
				break;
			}
		}

		format ??= baseKey;
		var effectiveArgs = args is { Length: > 0 } ? args : [count];
		try {
			return string.Format(CultureInfo.CurrentCulture, format, effectiveArgs);
		} catch (FormatException) {
			return format;
		}
	}
}