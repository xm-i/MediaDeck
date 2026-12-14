using System.Linq.Expressions;

using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.Filter;

/// <summary>
/// フィルター条件
/// </summary>
/// <remarks>
/// <see cref="FilterItemFactory"/>から生成する。
/// </remarks>
public class FilterItem {
	private readonly Func<Expression<Func<MediaItem, bool>>> _conditionFactory;

	/// <summary>
	/// 固定の条件からフィルター条件を初期化します。
	/// </summary>
	/// <param name="condition">フィルタリング条件（SQL翻訳可能なExpression）</param>
	public FilterItem(Expression<Func<MediaItem, bool>> condition) {
		this._conditionFactory = () => condition;
	}

	/// <summary>
	/// 参照するたびに条件を組み立て直すフィルター条件を初期化します。タグの親子関係のように、後から変わる情報を使う条件に使います。
	/// </summary>
	/// <param name="conditionFactory">フィルタリング条件（SQL翻訳可能なExpression）を作る関数</param>
	public FilterItem(Func<Expression<Func<MediaItem, bool>>> conditionFactory) {
		this._conditionFactory = conditionFactory;
	}

	/// <summary>
	/// フィルタリング条件
	/// </summary>
	public Expression<Func<MediaItem, bool>> Condition {
		get {
			return this._conditionFactory();
		}
	}

	public override string ToString() {
		return $"<[{base.ToString()}] {this.Condition}>";
	}
}