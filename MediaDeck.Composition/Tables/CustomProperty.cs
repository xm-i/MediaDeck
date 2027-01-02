using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Tables;

/// <summary>
/// カスタムプロパティテーブル。利用者が自分で決めて、ファイルに値を入れられる項目を表す。
/// </summary>
/// <remarks>
/// <c>MediaItemProperty</c> は評価や幅などの作り付けの項目に使っている名前のため、<c>Custom</c> を付けて分ける。
/// </remarks>
public class CustomProperty {
	/// <summary>
	/// カスタムプロパティID
	/// </summary>
	public int CustomPropertyId {
		get;
		set;
	}

	/// <summary>
	/// 名前
	/// </summary>
	public required string PropertyName {
		get;
		set;
	}

	/// <summary>
	/// 値の種類
	/// </summary>
	public CustomPropertyValueType ValueType {
		get;
		set;
	}

	/// <summary>
	/// 1 つのファイルに複数の値を入れられるか否か
	/// </summary>
	public bool IsArray {
		get;
		set;
	}

	/// <summary>
	/// 数値の最小。制限しない場合は <c>null</c>
	/// </summary>
	public double? MinValue {
		get;
		set;
	}

	/// <summary>
	/// 数値の最大。制限しない場合は <c>null</c>
	/// </summary>
	public double? MaxValue {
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

	/// <summary>
	/// 値がなくても入力欄を表示するメディアの種類
	/// </summary>
	public CustomPropertyMediaTypes InputMediaTypes {
		get;
		set;
	}

	/// <summary>
	/// 値を入れられないようにしたメディアの種類
	/// </summary>
	/// <remarks>
	/// 使える種類ではなく使えない種類を保存し、あとで増えた種類も、選び直さずに使えるようにする。
	/// </remarks>
	public CustomPropertyMediaTypes UnavailableMediaTypes {
		get;
		set;
	}

	/// <summary>
	/// 選択肢
	/// </summary>
	public virtual ICollection<CustomPropertyChoice> Choices {
		get {
			return field ?? throw new InvalidOperationException();
		}
		set;
	}

	/// <summary>
	/// ファイルに入れた値
	/// </summary>
	public virtual ICollection<MediaItemCustomProperty> MediaItemCustomProperties {
		get {
			return field ?? throw new InvalidOperationException();
		}
		set;
	}
}