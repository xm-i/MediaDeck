using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Stores.Config.Model.Objects;

/// <summary>
/// サムネイルの上に重ねる項目と、その位置の組。
/// </summary>
/// <param name="Item">項目の ID（<see cref="MediaDeck.Composition.Constants.DisplayItemIds"/>）</param>
/// <param name="Corner">重ねる位置</param>
public sealed record OverlayItemPlacement(string Item, OverlayCorner Corner);