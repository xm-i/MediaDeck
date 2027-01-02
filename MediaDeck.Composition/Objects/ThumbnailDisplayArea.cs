namespace MediaDeck.Composition.Objects;

/// <summary>
/// 一覧で、サムネイルを表示する枠の大きさです。
/// </summary>
/// <param name="Width">枠の幅（DIP）。</param>
/// <param name="Height">枠の高さ（DIP）。</param>
/// <param name="RasterizationScale">枠を表示しているディスプレイの拡大率（例: 100% は 1.0、150% は 1.5）。</param>
public readonly record struct ThumbnailDisplayArea(double Width, double Height, double RasterizationScale);