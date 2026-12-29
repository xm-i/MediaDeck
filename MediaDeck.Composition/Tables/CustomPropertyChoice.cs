namespace MediaDeck.Composition.Tables;

/// <summary>
/// カスタムプロパティの選択肢テーブル
/// </summary>
public class CustomPropertyChoice {
	/// <summary>
	/// 選択肢ID
	/// </summary>
	public int CustomPropertyChoiceId {
		get;
		set;
	}

	/// <summary>
	/// カスタムプロパティID
	/// </summary>
	public int CustomPropertyId {
		get;
		set;
	}

	/// <summary>
	/// カスタムプロパティ
	/// </summary>
	public CustomProperty CustomProperty {
		get {
			return field ?? throw new InvalidOperationException();
		}
		set;
	}

	/// <summary>
	/// 選択肢の名前
	/// </summary>
	public required string ChoiceName {
		get;
		set;
	}

	/// <summary>
	/// 並び順（小さいものが上）
	/// </summary>
	public int SortOrder {
		get;
		set;
	}
}