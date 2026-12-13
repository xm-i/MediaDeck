namespace MediaDeck.Composition.Enum;

/// <summary>
/// アプリケーションのアクセント色設定
/// </summary>
public enum AppAccentColor {
	/// <summary>
	/// Windows のアクセント色に従う
	/// </summary>
	System = 0,

	/// <summary>
	/// 彩度を落とした青
	/// </summary>
	MutedBlue = 1,

	/// <summary>
	/// わずかに青みのあるグレー
	/// </summary>
	Slate = 2,

	/// <summary>
	/// くすんだ青緑
	/// </summary>
	SageTeal = 3,

	/// <summary>
	/// 紫寄りの柔らかい青
	/// </summary>
	SoftIndigo = 4
}