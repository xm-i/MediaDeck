using System.ComponentModel;
using System.Linq.Expressions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.Core.Models.Files.Sort;

/// <summary>
/// カスタムプロパティの値で並べ替えるソート項目。複数の値があるファイルは、先頭の値を使う。
/// </summary>
public class CustomPropertySortItem : SortItem {
	/// <summary>
	/// <see cref="CustomPropertySortItem"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <param name="direction">ソート方向</param>
	public CustomPropertySortItem(CustomPropertyDefinition definition, ListSortDirection direction = ListSortDirection.Ascending)
		: base(SortItemKey.CustomProperty, CreateKeySelector(definition), direction, CreateNoValuePredicate(definition.Id)) {
	}

	/// <summary>
	/// 値が入っていないファイルかどうかを判定する式を作成します。
	/// </summary>
	/// <param name="id">カスタムプロパティID</param>
	/// <returns>値が入っていないファイルかどうかを判定する式</returns>
	private static Expression<Func<MediaItem, bool>> CreateNoValuePredicate(int id) {
		return m => !m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id);
	}

	/// <summary>
	/// 値の種類に合わせて、並べ替えに使う値を取り出す式を作成します。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <returns>並べ替えに使う値を取り出す式</returns>
	private static Expression<Func<MediaItem, object?>> CreateKeySelector(CustomPropertyDefinition definition) {
		ArgumentNullException.ThrowIfNull(definition);
		var id = definition.Id;
		return definition.ValueType switch {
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