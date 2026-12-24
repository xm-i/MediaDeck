namespace MediaDeck.Composition.Utils;

/// <summary>
/// FFmpeg フォルダの解決結果。
/// </summary>
/// <param name="FolderPath">実際に使うフォルダパス。</param>
/// <param name="IsFallback">指定したフォルダに FFmpeg が無く、既定のフォルダへ切り替えた場合は true。</param>
public readonly record struct FFMpegFolderResolution(string FolderPath, bool IsFallback);