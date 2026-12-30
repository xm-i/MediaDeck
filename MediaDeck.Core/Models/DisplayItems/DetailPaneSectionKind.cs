namespace MediaDeck.Core.Models.DisplayItems;

/// <summary>
/// 詳細ペインの項目のまとまりの種類。
/// </summary>
public enum DetailPaneSectionKind {
	/// <summary>
	/// プレビュー
	/// </summary>
	Preview,

	/// <summary>
	/// 見出し（ファイル名・評価・お気に入り・パス）
	/// </summary>
	Heading,

	/// <summary>
	/// 項目名と値を並べるプロパティ
	/// </summary>
	Properties,

	/// <summary>
	/// メタデータ
	/// </summary>
	Metadata,

	/// <summary>
	/// 説明
	/// </summary>
	Description,

	/// <summary>
	/// カスタムプロパティ
	/// </summary>
	CustomProperties,
}