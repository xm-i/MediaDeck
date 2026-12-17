namespace MediaDeck.Composition.Tables.Metadata;

/// <summary>
/// メタデータ値の解釈種別を表します。
/// </summary>
public enum MetadataValueKind {
	/// <summary>テキスト（含む / 一致）。</summary>
	Text = 0,

	/// <summary>整数。</summary>
	Integer = 1,

	/// <summary>小数または単位付き数値（mm / fps / kbps / EV 等）。</summary>
	Decimal = 2,

	/// <summary>F値（例: f/2.8）。</summary>
	FNumber = 3,

	/// <summary>シャッター速度・露出時間（秒。例: 1/250 sec、0.5 sec）。</summary>
	ExposureTime = 4,

	/// <summary>日時（EXIF / コンテナ作成日時 / ISO 日付）。</summary>
	DateTime = 5,
}