namespace MediaDeck.Core.Primitives;

/// <param name="title">タイトル</param>
/// <param name="values">値と件数リスト</param>
/// <param name="description">項目の説明（説明が無い項目は <see langword="null"/>）</param>
public class FileProperty(string title, IEnumerable<ValueCountPair<string?>> values, string? description = null) {
	/// <summary>
	/// タイトル
	/// </summary>
	public string Title {
		get;
	} = title;

	/// <summary>
	/// 項目の説明。項目名のツールチップに表示する（説明が無い項目は <see langword="null"/>）
	/// </summary>
	public string? Description {
		get;
	} = description;

	/// <summary>
	/// 代表値と件数
	/// </summary>
	public ValueCountPair<string?> RepresentativeValue {
		get {
			return this.Values.First();
		}
	}

	/// <summary>
	/// 値と件数リスト
	/// </summary>
	public IEnumerable<ValueCountPair<string?>> Values {
		get;
	} = values;

	/// <summary>
	/// 複数の値が含まれているか
	/// </summary>
	public bool HasMultipleValues {
		get {
			return this.Values.Count() >= 2;
		}
	}
}