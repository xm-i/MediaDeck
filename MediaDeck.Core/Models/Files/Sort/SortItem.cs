using System.ComponentModel;
using System.Linq.Expressions;

using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.Sort;

/// <summary>
/// ソート条件
/// </summary>
public class SortItem : ISortItem {
	/// <summary>
	/// 値が入っていないファイルかどうかを判定する式。どのファイルにも値がある項目では <see langword="null"/>
	/// </summary>
	private readonly Expression<Func<MediaItem, bool>>? _hasNoValue;

	/// <summary>
	/// 保存時のキー値
	/// </summary>
	public SortItemKey Key {
		get;
		set;
	}

	/// <summary>
	/// ソートの方向
	/// </summary>
	public ListSortDirection Direction {
		get;
		set;
	}

	/// <summary>
	/// ソートキー（Expression Tree）
	/// </summary>
	public Expression<Func<MediaItem, object?>> KeySelector {
		get;
	}

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="key">保存時のキー</param>
	/// <param name="dbKeySelector">DB用ソートキー</param>
	/// <param name="direction">ソート方向</param>
	/// <param name="hasNoValue">値が入っていないファイルかどうかを判定する式。指定すると、値のないファイルを常に最後に並べる</param>
	public SortItem(
		SortItemKey key,
		Expression<Func<MediaItem, object?>> dbKeySelector,
		ListSortDirection direction = ListSortDirection.Ascending,
		Expression<Func<MediaItem, bool>>? hasNoValue = null) {
		this.Key = key;
		this.KeySelector = dbKeySelector;
		this.Direction = direction;
		this._hasNoValue = hasNoValue;
	}

	/// <summary>
	/// IQueryable用ソート適用
	/// </summary>
	public IOrderedQueryable<MediaItem> ApplySort(IQueryable<MediaItem> query, bool reverse) {
		if (this._hasNoValue is not null) {
			// 値のないファイルは、昇順でも降順でも最後に並べる
			return this.ApplyKey(query.OrderBy(this._hasNoValue), reverse);
		}

		return this.IsAscending(reverse)
			? query.OrderBy(this.KeySelector)
			: query.OrderByDescending(this.KeySelector);
	}

	/// <summary>
	/// IQueryable用追加ソート適用
	/// </summary>
	public IOrderedQueryable<MediaItem> ApplyThenBySort(IOrderedQueryable<MediaItem> query, bool reverse) {
		return this.ApplyKey(this._hasNoValue is null ? query : query.ThenBy(this._hasNoValue), reverse);
	}

	/// <summary>
	/// 値での並べ替えを、並べ替えの途中のクエリに足します。
	/// </summary>
	/// <param name="query">並べ替えの途中のクエリ</param>
	/// <param name="reverse">全体を逆順にする場合は <c>true</c></param>
	/// <returns>並べ替えたクエリ</returns>
	private IOrderedQueryable<MediaItem> ApplyKey(IOrderedQueryable<MediaItem> query, bool reverse) {
		return this.IsAscending(reverse)
			? query.ThenBy(this.KeySelector)
			: query.ThenByDescending(this.KeySelector);
	}

	/// <summary>
	/// 全体の逆順の指定も合わせて、昇順に並べるかどうかを判定します。
	/// </summary>
	/// <param name="reverse">全体を逆順にする場合は <c>true</c></param>
	/// <returns>昇順に並べる場合は <c>true</c></returns>
	private bool IsAscending(bool reverse) {
		return this.Direction == ListSortDirection.Ascending ^ reverse;
	}

	public override string ToString() {
		return $"<[{base.ToString()}] {this.Key}>";
	}
}

public interface ISortItem {
	/// <summary>
	/// 保存時のキー値
	/// </summary>
	public SortItemKey Key {
		get;
		set;
	}

	/// <summary>
	/// ソートの方向
	/// </summary>
	public ListSortDirection Direction {
		get;
		set;
	}

	/// <summary>
	/// IQueryable用ソート適用
	/// </summary>
	public IOrderedQueryable<MediaItem> ApplySort(IQueryable<MediaItem> query, bool reverse);

	/// <summary>
	/// IQueryable用追加ソート適用
	/// </summary>
	public IOrderedQueryable<MediaItem> ApplyThenBySort(IOrderedQueryable<MediaItem> query, bool reverse);
}