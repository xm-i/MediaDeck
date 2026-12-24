namespace MediaDeck.Composition.Objects;

/// <summary>
/// サムネイルを作り直すときの、メディアタイプごとの設定値です。
/// 画面を閉じたあとも処理を続けられるよう、実行した時点の値を写した変更できない値として扱います。
/// 固有の設定がないメディアタイプでは、この型をそのまま使います。
/// </summary>
public record ThumbnailRegenerationSettings;