using System.ComponentModel;
using System.Linq.Expressions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.Core.Models.Files.Sort;

/// <summary>
/// カスタムプロパティの値で並べ替えるソート項目。複数の値があるファイルは、先頭の値を使う。
/// </summary>
public class CustomPropertySortItem : ISortItem {
	/// <summary>
	/// 値が入っていないファイルかどうかを判定する式
	/// </summary>
	private readonly Expression<Func<MediaItem, bool>> _hasNoValue;

	/// <summary>
	/// 並べ替えに使う値を取り出す式
	/// </summary>
	private readonly Expression<Func<MediaItem, object?>> _keySelector;

	/// <inheritdoc />
	public SortItemKey Key {
		get;
		set;
	} = SortItemKey.CustomProperty;

	/// <inheritdoc />
	public ListSortDirection Direction {
		get;
		set;
	}

	/// <summary>
	/// <see cref="CustomPropertySortItem"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <param name="direction">ソート方向</param>
	public CustomPropertySortItem(CustomPropertyDefinition definition, ListSortDirection direction = ListSortDirection.Ascending) {
		ArgumentNullException.ThrowIfNull(definition);
		this.Direction = direction;
		var id = definition.Id;
		this._hasNoValue = m => !m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id);
		this._keySelector = CreateKeySelector(id, definition.ValueType);
	}

	/// <inheritdoc />
	public IOrderedQueryable<MediaItem> ApplySort(IQueryable<MediaItem> query, bool reverse) {
		// 値のないファイルは、昇順でも降順でも最後に並べる
		return this.ApplyKey(query.OrderBy(this._hasNoValue), reverse);
	}

	/// <inheritdoc />
	public IOrderedQueryable<MediaItem> ApplyThenBySort(IOrderedQueryable<MediaItem> query, bool reverse) {
		return this.ApplyKey(query.ThenBy(this._hasNoValue), reverse);
	}

	/// <summary>
	/// 値での並べ替えを足します。
	/// </summary>
	/// <param name="query">並べ替えの途中のクエリ</param>
	/// <param name="reverse">全体を逆順にする場合は <c>true</c></param>
	/// <returns>並べ替えたクエリ</returns>
	private IOrderedQueryable<MediaItem> ApplyKey(IOrderedQueryable<MediaItem> query, bool reverse) {
		return this.Direction == ListSortDirection.Ascending ^ reverse
			? query.ThenBy(this._keySelector)
			: query.ThenByDescending(this._keySelector);
	}

	/// <summary>
	/// 値の種類に合わせて、並べ替えに使う値を取り出す式を作成します。
	/// </summary>
	/// <param name="id">カスタムプロパティID</param>
	/// <param name="valueType">値の種類</param>
	/// <returns>並べ替えに使う値を取り出す式</returns>
	private static Expression<Func<MediaItem, object?>> CreateKeySelector(int id, CustomPropertyValueType valueType) {
		return valueType switch {
			CustomPropertyValueType.Number or CustomPropertyValueType.Boolean => m => m.MediaItemCustomProperties
				.Where(x => x.CustomPropertyId == id)
				.OrderBy(x => x.Seq)
				.Select(x => x.NumberValue)
				.FirstOrDefault(),
			CustomPropertyValueType.Choice => m => m.MediaItemCustomProperties
				.Where(x => x.CustomPropertyId == id)
				.OrderBy(x => x.Seq)
				.Select(x => (int?)x.CustomPropertyChoice!.SortOrder)
				.FirstOrDefault(),
			// 列の照合順序は、サブクエリで取り出した値には引き継がれない
			_ => m => EF.Functions.Collate(
				m.MediaItemCustomProperties
					.Where(x => x.CustomPropertyId == id)
					.OrderBy(x => x.Seq)
					.Select(x => x.Value)
					.FirstOrDefault(),
				"NOCASE"),
		};
	}
}