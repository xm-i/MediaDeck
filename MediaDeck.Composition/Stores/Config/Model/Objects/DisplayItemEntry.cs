namespace MediaDeck.Composition.Stores.Config.Model.Objects;

/// <summary>
/// 詳細ペインやサムネイルの下に表示する 1 つの項目。
/// </summary>
/// <remarks>
/// 項目ごとの設定をあとから足せるように、文字列ではなくクラスで保存する。
/// </remarks>
/// <param name="Item">項目の ID（<see cref="MediaDeck.Composition.Constants.DisplayItemIds"/>）</param>
public sealed record DisplayItemEntry(string Item);