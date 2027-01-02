namespace MediaDeck.Composition.Enum;

/// <summary>
/// 撮影機材のフィルターで調べる機材。フィルターの設定に数値で保存するため、一度公開した値は変えない。
/// </summary>
public enum CameraFilterTarget {
	/// <summary>
	/// カメラ（メーカーと機種）
	/// </summary>
	Camera = 0,

	/// <summary>
	/// レンズ
	/// </summary>
	Lens = 1
}