namespace MediaDeck.ViewModels.Panes.ViewerPanes.Calendar;

/// <summary>
/// 年表示の凡例の 1 項目。
/// </summary>
/// <param name="Level">件数の段階（<see cref="CalendarLayoutBuilder.GetLevel"/>）。</param>
/// <param name="Text">件数の範囲。</param>
public sealed record CalendarLegendItem(int Level, string Text);