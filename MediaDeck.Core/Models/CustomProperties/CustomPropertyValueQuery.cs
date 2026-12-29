using MediaDeck.Composition.Database;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// ファイルに入れたカスタムプロパティの値を DB から読むクエリ
/// </summary>
internal static class CustomPropertyValueQuery {
	/// <summary>
	/// 指定したファイルの値を読みます。
	/// </summary>
	/// <param name="db">データベースコンテキスト</param>
	/// <param name="mediaItemIds">ファイルの ID</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ファイルの ID ごとの値。値の入っていないファイルも含む</returns>
	public static async Task<Dictionary<long, CustomPropertyValueSet>> ReadAsync(MediaDeckDbContext db, IEnumerable<long> mediaItemIds, CancellationToken cancellationToken) {
		var result = new Dictionary<long, CustomPropertyValueSet>();
		foreach (var chunk in mediaItemIds.Distinct().Chunk(DatabaseQueryLimits.IdChunkSize)) {
			var rows = await ReadRowsAsync(db, chunk, cancellationToken).ConfigureAwait(false);
			foreach (var id in chunk) {
				result.Add(id, CreateSet(rows[id]));
			}
		}
		return result;
	}

	/// <summary>
	/// 指定したファイルの値の行を 1 回のクエリで読みます。
	/// </summary>
	/// <param name="db">データベースコンテキスト</param>
	/// <param name="mediaItemIds">ファイルの ID。1 回のクエリで指定できる数まで</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>ファイルの ID ごとの行</returns>
	public static async Task<ILookup<long, MediaItemCustomProperty>> ReadRowsAsync(MediaDeckDbContext db, long[] mediaItemIds, CancellationToken cancellationToken) {
		var rows = await db.MediaItemCustomProperties
			.AsNoTracking()
			.Where(x => mediaItemIds.Contains(x.MediaItemId))
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);
		return rows.ToLookup(x => x.MediaItemId);
	}

	/// <summary>
	/// 1 つのファイルの行から、値の集まりを作成します。
	/// </summary>
	/// <param name="rows">1 つのファイルの行</param>
	/// <returns>値の集まり</returns>
	public static CustomPropertyValueSet CreateSet(IEnumerable<MediaItemCustomProperty> rows) {
		var values = rows
			.OrderBy(x => x.Seq)
			.Select(x => (x.CustomPropertyId, ToValue(x)))
			.ToArray();
		return values.Length == 0 ? CustomPropertyValueSet.Empty : new CustomPropertyValueSet(values);
	}

	/// <summary>
	/// 行から値を作成します。
	/// </summary>
	/// <param name="row">行</param>
	/// <returns>値</returns>
	public static CustomPropertyValue ToValue(MediaItemCustomProperty row) {
		return new(row.Value, row.NumberValue, row.CustomPropertyChoiceId);
	}
}