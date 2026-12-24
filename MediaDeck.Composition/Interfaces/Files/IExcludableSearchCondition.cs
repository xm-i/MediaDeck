namespace MediaDeck.Composition.Interfaces.Files;

/// <summary>
/// 除外（NOT）に切り替えられる検索条件。
/// </summary>
/// <remarks>
/// <see cref="ISearchCondition.WherePredicate"/> は常に「一致する」側の条件を返し、除外の反転は検索条件を組み立てる側で行います。
/// </remarks>
public interface IExcludableSearchCondition : ISearchCondition {
	/// <summary>
	/// 一致するものを除外する条件かどうか
	/// </summary>
	public bool IsExcluded {
		get;
	}

	/// <summary>
	/// 内容が同じで、除外かどうかだけを指定した新しい条件を作ります。サジェスト候補を検索欄に追加するときの複製にも使います。
	/// </summary>
	/// <param name="isExcluded">除外する条件にする場合は true</param>
	/// <returns>新しい検索条件</returns>
	public IExcludableSearchCondition WithExcluded(bool isExcluded);
}