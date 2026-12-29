namespace MediaDeck.Composition.Enum;

/// <summary>
/// カスタムプロパティの値の種類。DB に数値で保存するため、一度公開した値は変えない。
/// </summary>
public enum CustomPropertyValueType {
	/// <summary>文字</summary>
	Text = 0,

	/// <summary>数値</summary>
	Number = 1,

	/// <summary>日付（時刻は持たない）</summary>
	Date = 2,

	/// <summary>はい・いいえ</summary>
	Boolean = 3,

	/// <summary>選択肢</summary>
	Choice = 4
}