using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.SearchConditions;

public static class SearchConditionExtensions {
	/// <summary>
	/// 検索条件を引数に渡されたクエリに適用して返却する。OR の行や除外の扱いは <see cref="SearchConditionRows"/> に従う。
	/// </summary>
	/// <param name="query">絞り込みクエリを適用するクエリ</param>
	/// <param name="conditions">適用する検索条件</param>
	/// <returns>検索条件適用後クエリ</returns>
	public static IQueryable<MediaItem> Where(this IQueryable<MediaItem> query, IEnumerable<ISearchCondition> conditions) {
		var predicate = SearchConditionRows.BuildPredicate(conditions);
		return predicate == null ? query : query.Where(predicate);
	}

	/// <summary>
	/// 検索条件の内容を表す文字列を取得します。
	/// </summary>
	/// <remarks>
	/// タグ条件の表示文字列には、サジェストで一致した別名やタグの現在の名前が入って変わることがあるため、タグ ID で比べる。
	/// </remarks>
	/// <param name="condition">検索条件。</param>
	/// <returns>条件の種類と内容を表す文字列。</returns>
	public static string GetIdentity(this ISearchCondition condition) {
		return condition switch {
			TagSearchCondition tag => $"tag:{tag.TagId}{(tag.IsExcluded ? ":not" : string.Empty)}",
			AddressSearchCondition address => BuildAddressIdentity(address),
			_ => $"{condition.GetType().FullName}:{condition.DisplayText}"
		};
	}

	/// <summary>
	/// 住所検索条件の階層全体・特殊状態・除外有無を含めた一意識別子を組み立てます。
	/// </summary>
	private static string BuildAddressIdentity(AddressSearchCondition condition) {
		var suffix = condition.IsExcluded ? ":not" : string.Empty;
		if (condition.Address.IsYet) {
			return $"address:$unacquired{suffix}";
		}
		if (condition.Address.IsFailure) {
			return $"address:$unavailable{suffix}";
		}

		var parts = new List<string>();
		var current = condition.Address;
		while (current is { Type: not null } && current.Name is not null) {
			var type = EscapeAddressSegment(current.Type);
			var name = EscapeAddressSegment(current.Name);
			parts.Add($"{type}:{name}");
			current = current.Parent;
		}
		parts.Reverse();
		return $"address:{string.Join('/', parts)}{suffix}";
	}

	/// <summary>
	/// 住所識別子の区切り文字をエスケープします。
	/// </summary>
	private static string EscapeAddressSegment(string value) {
		return value
			.Replace("\\", "\\\\", StringComparison.Ordinal)
			.Replace("/", "\\/", StringComparison.Ordinal)
			.Replace(":", "\\:", StringComparison.Ordinal);
	}

	/// <summary>
	/// 比較条件を設定する前の、サジェスト用のプロパティ条件またはメタデータ条件かどうかを判定します。
	/// </summary>
	/// <param name="condition">判定する検索条件。</param>
	/// <returns>設定する前の場合は <see langword="true"/>。</returns>
	public static bool IsUnconfiguredStub(this ISearchCondition condition) {
		return condition is PropertySearchCondition { IsConfigured: false }
			or CustomPropertySearchCondition { IsConfigured: false }
			or MetadataSearchCondition { IsConfigured: false };
	}

	/// <summary>
	/// 同じ内容の、別のインスタンスの検索条件を作ります。検索欄から追加できる種類だけを複製し、ほかの種類は元のインスタンスを返します。
	/// </summary>
	/// <remarks>
	/// 適用中の条件は参照で区別しているため、同じインスタンスを 2 つの行に入れることはできない。
	/// </remarks>
	/// <param name="condition">検索条件。</param>
	/// <returns>複製した検索条件。</returns>
	public static ISearchCondition Copy(this ISearchCondition condition) {
		return condition switch {
			IExcludableSearchCondition excludable => excludable.WithExcluded(excludable.IsExcluded),
			FolderSearchCondition folder => new FolderSearchCondition { FolderPath = folder.FolderPath, IncludeSubDirectories = folder.IncludeSubDirectories },
			AlbumSearchCondition album => new AlbumSearchCondition { AlbumPath = album.AlbumPath, IncludeSubAlbums = album.IncludeSubAlbums },
			_ => condition,
		};
	}
}