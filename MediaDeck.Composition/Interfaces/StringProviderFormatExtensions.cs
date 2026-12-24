using System.Globalization;

namespace MediaDeck.Composition.Interfaces;

/// <summary>
/// 括弧・区切りなど、言語によって記号が変わる組み立てを行う <see cref="IStringProvider"/> の拡張メソッド。
/// </summary>
/// <remarks>
/// コードに <c>" (…)"</c> や <c>", "</c> を直接書くと、中国語の全角括弧や日本語・中国語の読点「、」にならないため、
/// 記号はリソースの書式キーから取得する。リソースが見つからない場合（テストのスタブなど）は英語の記号で組み立てる。
/// </remarks>
public static class StringProviderFormatExtensions {
	/// <summary>
	/// 本文に補足を括弧で添える書式のリソースキー（例: <c>{0} ({1})</c>、<c>{0}（{1}）</c>）。
	/// </summary>
	public const string ParenthesizedFormatKey = "Common_ParenthesizedFormat";

	/// <summary>
	/// 一覧の区切りのリソースキー（例: <c>, </c>、<c>、</c>）。
	/// </summary>
	public const string ListSeparatorKey = "Common_ListSeparator";

	/// <summary>
	/// 件数を括弧で囲む書式のリソースキー（例: <c>({0})</c>、<c>（{0}）</c>）。
	/// </summary>
	public const string ParenthesizedCountFormatKey = "Common_ParenthesizedCountFormat";

	/// <summary>
	/// 名前の直後に件数を括弧で添える書式のリソースキー（例: <c> ({0})</c>、<c>（{0}）</c>）。
	/// 半角括弧の言語では前の空白も書式に含める。
	/// </summary>
	public const string CountSuffixFormatKey = "Common_CountSuffixFormat";

	/// <summary>
	/// フィルターの条件で、比較（以上・以下など）を値より前に置くかどうかのリソースキー（<c>true</c> / <c>false</c>）。
	/// </summary>
	public const string FilterOperatorFirstKey = "FilterCreator_OperatorFirst";

	/// <summary>
	/// 本文に補足を括弧で添えます（例: <c>評価 (昇順)</c> → 日本語では <c>評価（昇順）</c>）。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="text">本文。</param>
	/// <param name="detail">括弧内に添える補足。</param>
	/// <returns>組み立てた文字列。</returns>
	public static string FormatParenthesized(this IStringProvider stringProvider, string text, string detail) {
		return Format(stringProvider, ParenthesizedFormatKey, "{0} ({1})", text, detail);
	}

	/// <summary>
	/// 項目を一覧の区切りでつなげます（例: 英語は <c>A, B</c>、日本語は <c>A、B</c>）。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="items">項目。</param>
	/// <returns>つなげた文字列。</returns>
	public static string JoinList(this IStringProvider stringProvider, IEnumerable<string> items) {
		return string.Join(GetListSeparator(stringProvider), items);
	}

	/// <summary>
	/// 一覧の区切りを取得します。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <returns>一覧の区切り。</returns>
	public static string GetListSeparator(this IStringProvider stringProvider) {
		return GetFormatOrDefault(stringProvider, ListSeparatorKey, ", ");
	}

	/// <summary>
	/// 件数を括弧で囲みます（例: <c>(1,234)</c>、<c>（1,234）</c>）。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="count">件数（数値は現在のカルチャの桁区切りで表示する）または表示済みの文字列。</param>
	/// <returns>組み立てた文字列。</returns>
	public static string FormatParenthesizedCount(this IStringProvider stringProvider, object? count) {
		return Format(stringProvider, ParenthesizedCountFormatKey, "({0})", FormatCount(count));
	}

	/// <summary>
	/// 名前の直後に添える、括弧で囲んだ件数を作ります（例: <c> (12)</c>、<c>（12）</c>）。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="count">件数（数値は現在のカルチャの桁区切りで表示する）または表示済みの文字列。</param>
	/// <returns>組み立てた文字列。</returns>
	public static string FormatCountSuffix(this IStringProvider stringProvider, object? count) {
		return Format(stringProvider, CountSuffixFormatKey, " ({0})", FormatCount(count));
	}

	/// <summary>
	/// フィルターの条件で、比較（以上・以下など）を値より前に置く言語かどうかを取得します。
	/// 日本語・韓国語は「★3 以上」のように値が先、英語などは「at least ★3」のように比較が先になる。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <returns>比較を値より前に置く場合は <see langword="true"/>。リソースが見つからない場合も <see langword="true"/>。</returns>
	public static bool IsFilterOperatorFirst(this IStringProvider stringProvider) {
		var value = GetFormatOrDefault(stringProvider, FilterOperatorFirstKey, bool.TrueString);
		return !bool.TryParse(value, out var result) || result;
	}

	/// <summary>
	/// 件数を表示用の文字列にします。整数は現在のカルチャの桁区切りを入れます。
	/// </summary>
	/// <param name="count">件数。</param>
	/// <returns>表示用の文字列。</returns>
	private static string FormatCount(object? count) {
		return count switch {
			int i => i.ToString("N0", CultureInfo.CurrentCulture),
			long l => l.ToString("N0", CultureInfo.CurrentCulture),
			null => string.Empty,
			_ => Convert.ToString(count, CultureInfo.CurrentCulture) ?? string.Empty,
		};
	}

	/// <summary>
	/// 書式キーで文字列を組み立てます。書式が見つからない、または壊れている場合は既定の書式を使います。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="key">書式のリソースキー。</param>
	/// <param name="defaultFormat">既定の書式。</param>
	/// <param name="args">書式の引数。</param>
	/// <returns>組み立てた文字列。</returns>
	private static string Format(IStringProvider stringProvider, string key, string defaultFormat, params object?[] args) {
		var format = GetFormatOrDefault(stringProvider, key, defaultFormat);
		try {
			return string.Format(CultureInfo.CurrentCulture, format, args);
		} catch (FormatException) {
			return string.Format(CultureInfo.CurrentCulture, defaultFormat, args);
		}
	}

	/// <summary>
	/// リソースの値を取得します。見つからない場合は既定値を返します。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="key">リソースキー。</param>
	/// <param name="defaultValue">既定値。</param>
	/// <returns>リソースの値または既定値。</returns>
	private static string GetFormatOrDefault(IStringProvider stringProvider, string key, string defaultValue) {
		ArgumentNullException.ThrowIfNull(stringProvider);
		var value = stringProvider.GetString(key);
		return string.IsNullOrEmpty(value) || value == key ? defaultValue : value;
	}
}