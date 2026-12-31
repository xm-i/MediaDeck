using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.Core.Models.Tags;

/// <summary>
/// タグモデルの拡張メソッドを提供します。
/// </summary>
public static class TagExtensions {
	/// <summary>
	/// タグが指定された検索テキストのフィルタ条件に一致するかどうかを判定します。
	/// 大文字小文字・全角半角の違いは無視します（ひらがなとカタカナは区別します）（<see cref="SearchTextNormalizer"/>）。
	/// </summary>
	/// <param name="tag">判定対象のタグ</param>
	/// <param name="text">検索テキスト</param>
	/// <param name="representativeText">一致したエイリアステキスト（直接一致または不一致の場合はnull）</param>
	/// <returns>フィルタ条件に一致する場合は true、それ以外は false</returns>
	public static bool MatchesFilter(this ITagModel tag, string text, out string? representativeText) {
		representativeText = null;
		if (string.IsNullOrEmpty(text)) {
			return false;
		}

		var normalizedText = SearchTextNormalizer.Normalize(text)!;
		if (ContainsNormalized(tag.TagName, normalizedText) ||
			ContainsNormalized(tag.Ruby, normalizedText) ||
			ContainsNormalized(tag.Romaji, normalizedText)) {
			return true;
		}

		var result = tag.TagAliases.FirstOrDefault(x =>
			ContainsNormalized(x.Alias, normalizedText) ||
			ContainsNormalized(x.Ruby, normalizedText) ||
			ContainsNormalized(x.Romaji, normalizedText));

		representativeText = result?.Alias;
		return result != null;
	}

	/// <summary>
	/// 検索テキストと比べる名前（タグ名・読み・ローマ字と、別名のそれぞれ）を列挙します。
	/// </summary>
	/// <param name="tag">対象のタグ</param>
	/// <returns>比べる名前</returns>
	public static IEnumerable<string?> GetSearchNames(this ITagModel tag) {
		return tag.TagAliases
			.SelectMany(x => new[] { x.Alias, x.Ruby, x.Romaji })
			.Concat([tag.TagName, tag.Ruby, tag.Romaji]);
	}

	/// <summary>
	/// 統合されて消えたタグから、統合先のタグをたどります。
	/// </summary>
	/// <param name="tag">対象のタグ</param>
	/// <returns>統合先のタグ。統合されていない場合は <paramref name="tag"/> 自身</returns>
	public static ITagModel GetSurvivingTag(this ITagModel tag) {
		while (tag.MergedInto is { } target) {
			tag = target;
		}
		return tag;
	}

	/// <summary>
	/// ファイルのタグのうち、読み込んだあとに統合されて消えたものを、統合先のタグに置き換えます。
	/// </summary>
	/// <param name="tags">ファイルのタグ。直接書き換えます</param>
	public static void ReplaceMergedTags(this List<ITagModel> tags) {
		if (!tags.Exists(x => x.MergedInto != null)) {
			return;
		}
		var survivingTags = tags.Select(x => x.GetSurvivingTag()).Distinct().ToArray();
		tags.Clear();
		tags.AddRange(survivingTags);
	}

	/// <summary>
	/// 表記の揺れをそろえた検索テキストを、対象の文字列が含むかどうかを判定します。
	/// </summary>
	/// <param name="source">対象の文字列。</param>
	/// <param name="normalizedText">表記の揺れをそろえた検索テキスト。</param>
	/// <returns>含む場合は <see langword="true"/>。</returns>
	private static bool ContainsNormalized(string? source, string normalizedText) {
		return source is not null && SearchTextNormalizer.Normalize(source)!.Contains(normalizedText, StringComparison.Ordinal);
	}
}