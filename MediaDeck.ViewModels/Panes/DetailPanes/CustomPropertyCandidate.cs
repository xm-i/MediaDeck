namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// 詳細ペインの「プロパティを追加」で選べるカスタムプロパティ
/// </summary>
/// <param name="Id">カスタムプロパティID</param>
/// <param name="Name">名前</param>
/// <param name="SummaryText">値の種類の説明</param>
/// <param name="IconGlyph">値の種類のアイコンのグリフ</param>
public sealed record CustomPropertyCandidate(int Id, string Name, string SummaryText, string IconGlyph);