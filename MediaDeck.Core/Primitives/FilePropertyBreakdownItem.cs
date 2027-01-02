using MediaDeck.Composition.Interfaces.Files;

namespace MediaDeck.Core.Primitives;

/// <summary>
/// 複数選択時に表示する、値ごとの件数の内訳 1 行。
/// </summary>
/// <param name="label">値、または「記録なし」などの見出し</param>
/// <param name="countText">表示用の件数</param>
public class FilePropertyBreakdownItem(string label, string countText) {
	/// <summary>
	/// 値、または「記録なし」などの見出し
	/// </summary>
	public string Label {
		get;
	} = label;

	/// <summary>
	/// 表示用の件数
	/// </summary>
	public string CountText {
		get;
	} = countText;

	/// <summary>
	/// 値の行かどうか（「ほか N 種類」「記録なし」「値なし」などの見出しの行では <see langword="false"/>）。
	/// </summary>
	public bool IsValue {
		get;
		init;
	}

	/// <summary>
	/// この行の値で検索するための条件を生成する関数。検索できない行（「ほか N 種類」「記録なし」「値なし」など）では <see langword="null"/>。
	/// </summary>
	public Func<IReadOnlyList<ISearchCondition>>? CreateSearchConditions {
		get;
		init;
	}

	/// <summary>
	/// この行の値で検索できるかどうか。
	/// </summary>
	public bool CanSearch {
		get {
			return this.CreateSearchConditions is not null;
		}
	}
}