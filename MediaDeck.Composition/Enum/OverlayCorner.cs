namespace MediaDeck.Composition.Enum;

/// <summary>
/// サムネイルの上に項目を重ねる位置。設定ファイルに数値で保存するため、値は変えない。
/// </summary>
public enum OverlayCorner {
	/// <summary>
	/// 左上
	/// </summary>
	TopLeft = 0,

	/// <summary>
	/// 右上
	/// </summary>
	TopRight = 1,

	/// <summary>
	/// 左下
	/// </summary>
	BottomLeft = 2,

	/// <summary>
	/// 右下
	/// </summary>
	BottomRight = 3,
}