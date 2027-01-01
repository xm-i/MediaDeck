namespace MediaDeck.Composition.Objects;

/// <summary>
/// ユーザーがダイアログで選んだ画像ファイルです。
/// </summary>
/// <param name="FileName">ファイル名（拡張子を含む）。</param>
/// <param name="Content">ファイルの中身。</param>
public sealed record PickedImage(string FileName, byte[] Content);