namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 起動引数の欄に入れられるプレースホルダー 1 つ分。
/// </summary>
/// <param name="Text">引数に入れる文字列（<c>{path}</c> など）。</param>
/// <param name="Description">何に置き換わるかの説明。</param>
public sealed record ArgumentPlaceholder(string Text, string Description);