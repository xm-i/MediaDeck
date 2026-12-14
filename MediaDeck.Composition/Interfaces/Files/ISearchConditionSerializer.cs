namespace MediaDeck.Composition.Interfaces.Files;

/// <summary>
/// 検索条件の一覧を JSON 文字列に変換して保存・復元するサービス（スマートアルバムの検索条件の保存に使う）。
/// </summary>
public interface ISearchConditionSerializer {
	/// <summary>
	/// 検索条件の一覧を JSON 文字列に変換します。
	/// </summary>
	/// <param name="conditions">検索条件の一覧</param>
	/// <returns>JSON 文字列</returns>
	public string Serialize(IEnumerable<ISearchCondition> conditions);

	/// <summary>
	/// JSON 文字列から検索条件の一覧を復元します。読めない場合は空の一覧を返します。
	/// </summary>
	/// <param name="json">JSON 文字列</param>
	/// <returns>検索条件の一覧</returns>
	public IReadOnlyList<ISearchCondition> Deserialize(string json);
}