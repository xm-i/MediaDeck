namespace MediaDeck.Composition.Tables;

/// <summary>
/// メディアアイテムに入れたカスタムプロパティの値のテーブル。値のないファイルには行を作らない。
/// </summary>
public class MediaItemCustomProperty {
	/// <summary>
	/// メディアアイテムID
	/// </summary>
	public long MediaItemId {
		get;
		set;
	}

	/// <summary>
	/// メディアアイテム
	/// </summary>
	public MediaItem MediaItem {
		get {
			return field ?? throw new InvalidOperationException();
		}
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
	/// 複数の値の順番。選択肢を消すと番号が抜けることがあるため、先頭の値は番号ではなく並び順で決める
	/// </summary>
	public int Seq {
		get;
		set;
	}

	/// <summary>
	/// 文字の値。日付は <c>yyyy-MM-dd</c> の形で入れる
	/// </summary>
	public string? Value {
		get;
		set;
	}

	/// <summary>
	/// 数値の値。はい・いいえは 1 と 0 で入れる
	/// </summary>
	public double? NumberValue {
		get;
		set;
	}

	/// <summary>
	/// 選んだ選択肢のID
	/// </summary>
	public int? CustomPropertyChoiceId {
		get;
		set;
	}

	/// <summary>
	/// 選んだ選択肢
	/// </summary>
	public CustomPropertyChoice? CustomPropertyChoice {
		get;
		set;
	}
}