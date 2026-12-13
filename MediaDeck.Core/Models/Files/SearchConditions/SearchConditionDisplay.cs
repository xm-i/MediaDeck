namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// 検索欄のトークン・サジェストに表示するための、検索条件の表示情報。
/// </summary>
/// <param name="Kind">検索条件の種類。</param>
/// <param name="KindName">トークンの前に薄く表示する種類名（例: 「タグ」「フォルダ」、プロパティならプロパティ名）。</param>
/// <param name="Value">種類名の後に表示する値（例: フォルダ名だけ、「≥ 3」など）。</param>
/// <param name="ToolTip">省略せずに全体を示すツールチップの文言。</param>
/// <param name="Detail">サジェストの 2 行目に表示する補足（親フォルダやタグの一致理由など）。無ければ空文字列。</param>
/// <param name="IncludesChildren">サブフォルダ・サブアルバムなど配下も対象に含むかどうか。</param>
public sealed record SearchConditionDisplay(
	SearchConditionKind Kind,
	string KindName,
	string Value,
	string ToolTip,
	string Detail,
	bool IncludesChildren);