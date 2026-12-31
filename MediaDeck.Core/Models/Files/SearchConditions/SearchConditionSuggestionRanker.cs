using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 検索欄に出す候補を、入力に近い順に並べて件数を絞るクラス。
/// </summary>
/// <remarks>
/// 種類をまたいで、完全一致・前方一致・途中で一致・その他（親フォルダのパスや内部名だけの一致）の順に並べる。
/// 一致の強さが同じものは、タグ・プロパティ・メタデータ・アルバム・フォルダの順、その中では件数の多い順にする。
/// </remarks>
public static class SearchConditionSuggestionRanker {
	/// <summary>出すタグの数の上限</summary>
	public const int MaxTags = 8;

	/// <summary>出すアルバムの数の上限</summary>
	public const int MaxAlbums = 5;

	/// <summary>出すフォルダの数の上限</summary>
	public const int MaxFolders = 5;

	/// <summary>出す場所（住所）の数の上限</summary>
	public const int MaxAddresses = 5;

	/// <summary>出すプロパティの数の上限（<see cref="PropertySearchCondition.Prefix"/> から入力した場合は、一覧として使えるよう上限なし）</summary>
	public const int MaxProperties = 5;

	/// <summary>
	/// 入力に一致する候補を選び、出す順に並べて返します。
	/// </summary>
	/// <param name="candidates">すべての候補。</param>
	/// <param name="word">検索欄の入力。</param>
	/// <param name="getCount">候補の件数（タグが付いたファイル数、フォルダ内のファイル数など）を返す関数。件数のない種類では <see langword="null"/> を返す。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー（プロパティを表示名でも探すために使う）。</param>
	/// <returns>出す候補。入力が空の場合は空。</returns>
	public static IReadOnlyList<SearchConditionSuggestion> Rank(
		IEnumerable<ISearchCondition> candidates,
		string word,
		Func<ISearchCondition, long?> getCount,
		IStringProvider stringProvider) {
		var text = word.Trim();
		if (text.Length == 0) {
			return [];
		}
		var matches = new List<Match>();
		foreach (var candidate in candidates) {
			if (GetStrength(candidate, text, stringProvider) is { } strength) {
				matches.Add(new(candidate, strength, GetKindOrder(candidate), getCount(candidate), GetSortName(candidate)));
			}
		}

		var listsAllProperties = SearchTextNormalizer.StartsWith(text, PropertySearchCondition.Prefix);
		var shownCounts = new Dictionary<int, int>();
		var result = new List<SearchConditionSuggestion>();
		foreach (var match in matches
			.OrderBy(x => x.Strength)
			.ThenBy(x => x.KindOrder)
			.ThenByDescending(x => x.Count ?? 0)
			.ThenBy(x => x.SortName, StringComparer.CurrentCultureIgnoreCase)) {
			var shownCount = shownCounts.GetValueOrDefault(match.KindOrder);
			if (shownCount >= GetLimit(match.Condition, listsAllProperties)) {
				continue;
			}
			shownCounts[match.KindOrder] = shownCount + 1;
			result.Add(new(match.Condition, match.Count));
		}
		return result;
	}

	/// <summary>
	/// 候補が入力にどれだけ強く一致するかを求めます。
	/// </summary>
	/// <param name="condition">候補。</param>
	/// <param name="text">入力。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>一致の強さ。一致しない場合は <see langword="null"/>。</returns>
	private static MatchStrength? GetStrength(ISearchCondition condition, string text, IStringProvider stringProvider) {
		if (condition is TagSearchCondition { TagName: null }) {
			// 削除されたタグ
			return null;
		}
		if (CustomPropertySearchCondition.IsUnavailable(condition)) {
			return null;
		}
		var strength = GetNames(condition, text, stringProvider)
			.Select(name => Compare(name, text))
			.Min();
		// タグは、一致した別名を補足に出すため、名前で一致した場合も判定を通す
		if (condition is TagSearchCondition) {
			return condition.IsMatchForSuggest(text) ? strength ?? MatchStrength.Other : null;
		}
		return strength ?? (condition.IsMatchForSuggest(text) ? MatchStrength.Other : null);
	}

	/// <summary>
	/// 入力と比べる候補の名前を列挙します。
	/// </summary>
	/// <param name="condition">候補。</param>
	/// <param name="text">入力。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>比べる名前。</returns>
	private static IEnumerable<string?> GetNames(ISearchCondition condition, string text, IStringProvider stringProvider) {
		switch (condition) {
			case TagSearchCondition tag:
				return tag.GetSuggestNames();
			case FolderSearchCondition folder:
				return [GetPathName(folder.FolderPath, text)];
			case AlbumSearchCondition album:
				return [GetPathName(album.AlbumPath, text)];
			case PropertySearchCondition property:
				return SearchTextNormalizer.StartsWith(text, PropertySearchCondition.Prefix)
					? [$"{PropertySearchCondition.Prefix}{property.PropertyName}"]
					: [SearchConditionDisplayHelper.GetPropertyDisplayName(property.PropertyName, stringProvider), property.PropertyName];
			case CustomPropertySearchCondition customProperty:
				var name = customProperty.FindDefinition()?.Name;
				return SearchTextNormalizer.StartsWith(text, PropertySearchCondition.Prefix)
					? [$"{PropertySearchCondition.Prefix}{name}"]
					: [name];
			case MetadataSearchCondition:
				return [stringProvider.GetString("SearchToken_Kind_Metadata")];
			default:
				return [SearchConditionDisplayHelper.Format(condition, stringProvider).Value];
		}
	}

	/// <summary>
	/// フォルダ・アルバムの、入力と比べる名前を返します。
	/// </summary>
	/// <param name="path">フォルダまたはアルバムのパス。</param>
	/// <param name="text">入力。</param>
	/// <returns>末尾の名前。入力が区切り文字を含む場合は、パスを入力しているとみなしてパス全体。</returns>
	private static string GetPathName(string path, string text) {
		return text.AsSpan().IndexOfAny('\\', '/') >= 0 ? path : SearchConditionDisplayHelper.GetLastSegment(path);
	}

	/// <summary>
	/// 名前と入力を、表記の揺れを無視して比べます。
	/// </summary>
	/// <param name="name">候補の名前。</param>
	/// <param name="text">入力。</param>
	/// <returns>一致の強さ。一致しない場合は <see langword="null"/>。</returns>
	private static MatchStrength? Compare(string? name, string text) {
		var source = SearchTextNormalizer.Normalize(name);
		var value = SearchTextNormalizer.Normalize(text)!;
		var index = source?.IndexOf(value, StringComparison.Ordinal) ?? -1;
		if (index < 0) {
			return null;
		}
		if (index > 0) {
			return MatchStrength.Contains;
		}
		return source!.Length == value.Length ? MatchStrength.Exact : MatchStrength.Prefix;
	}

	/// <summary>
	/// 一致の強さが同じ候補の、種類による順番を返します。
	/// </summary>
	/// <param name="condition">候補。</param>
	/// <returns>順番。小さいほど先に出す。</returns>
	private static int GetKindOrder(ISearchCondition condition) {
		return condition switch {
			TagSearchCondition => 0,
			CustomPropertySearchCondition => 1,
			PropertySearchCondition => 2,
			MetadataSearchCondition => 3,
			AlbumSearchCondition => 4,
			FolderSearchCondition => 5,
			AddressSearchCondition => 6,
			_ => 7,
		};
	}

	/// <summary>
	/// 件数も同じ候補を並べる名前を返します。
	/// </summary>
	/// <param name="condition">候補。</param>
	/// <returns>名前。プロパティなど元の並びを保つ種類では空文字列。</returns>
	private static string GetSortName(ISearchCondition condition) {
		return condition switch {
			TagSearchCondition tag => tag.TagName ?? string.Empty,
			AlbumSearchCondition album => album.AlbumPath,
			FolderSearchCondition folder => folder.FolderPath,
			AddressSearchCondition address => SearchConditionExtensions.GetIdentity(address),
			_ => string.Empty,
		};
	}

	/// <summary>
	/// 種類ごとの、出す数の上限を返します。
	/// </summary>
	/// <param name="condition">候補。</param>
	/// <param name="listsAllProperties">プロパティをすべて出すかどうか。</param>
	/// <returns>上限。</returns>
	private static int GetLimit(ISearchCondition condition, bool listsAllProperties) {
		return condition switch {
			TagSearchCondition => MaxTags,
			PropertySearchCondition or CustomPropertySearchCondition => listsAllProperties ? int.MaxValue : MaxProperties,
			AlbumSearchCondition => MaxAlbums,
			AddressSearchCondition => MaxAddresses,
			_ => MaxFolders,
		};
	}

	/// <summary>
	/// 一致の強さ。値が小さいほど強い
	/// </summary>
	private enum MatchStrength {
		/// <summary>名前全体が一致</summary>
		Exact,
		/// <summary>名前の先頭が一致</summary>
		Prefix,
		/// <summary>名前の途中が一致</summary>
		Contains,
		/// <summary>名前以外（親フォルダのパス、内部名など）が一致</summary>
		Other,
	}

	/// <summary>
	/// 入力に一致した候補と、並べ替えに使う値
	/// </summary>
	/// <param name="Condition">候補</param>
	/// <param name="Strength">一致の強さ</param>
	/// <param name="KindOrder">種類による順番</param>
	/// <param name="Count">件数</param>
	/// <param name="SortName">最後に比べる名前</param>
	private sealed record Match(ISearchCondition Condition, MatchStrength Strength, int KindOrder, long? Count, string SortName);
}