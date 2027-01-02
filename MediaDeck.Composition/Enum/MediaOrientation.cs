namespace MediaDeck.Composition.Enum;

/// <summary>
/// 画像や動画の向き。フィルターの設定に数値で保存するため、一度公開した値は変えない。
/// </summary>
public enum MediaOrientation {
	/// <summary>
	/// 横長
	/// </summary>
	Landscape = 0,

	/// <summary>
	/// 縦長
	/// </summary>
	Portrait = 1,

	/// <summary>
	/// 正方形
	/// </summary>
	Square = 2
}