namespace MediaDeck.Composition.Enum;

/// <summary>
/// 日時のフィルターの絞り込み方。フィルターの設定に数値で保存するため、一度公開した値は変えない。
/// </summary>
public enum DateTimeFilterMode {
	/// <summary>
	/// 開始日から終了日まで。片方だけの指定もできる。
	/// </summary>
	Range = 0,

	/// <summary>
	/// 今日から数えて、指定した長さ以内（過去 30 日以内など）。
	/// </summary>
	Within = 1,

	/// <summary>
	/// 今日から数えて、指定した長さより前（1 年より前など）。
	/// </summary>
	Before = 2,

	/// <summary>
	/// 日時が記録されている。
	/// </summary>
	HasValue = 3,

	/// <summary>
	/// 日時が記録されていない。
	/// </summary>
	HasNoValue = 4
}