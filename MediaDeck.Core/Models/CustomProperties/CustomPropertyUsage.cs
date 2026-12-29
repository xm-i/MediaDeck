namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// カスタムプロパティの値が入っているファイルの件数
/// </summary>
/// <param name="FileCount">値が入っているファイルの件数</param>
/// <param name="MultipleValueFileCount">2 つ以上の値が入っているファイルの件数</param>
/// <param name="ChoiceFileCounts">選択肢ID ごとの、その選択肢を選んだファイルの件数。選んだファイルのない選択肢は含まない</param>
public sealed record CustomPropertyUsage(int FileCount, int MultipleValueFileCount, IReadOnlyDictionary<int, int> ChoiceFileCounts) {
	/// <summary>
	/// 値が 1 つも入っていない状態
	/// </summary>
	public static CustomPropertyUsage None {
		get;
	} = new(0, 0, new Dictionary<int, int>());
}