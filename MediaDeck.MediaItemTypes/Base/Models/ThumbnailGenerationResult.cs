namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 小さいサムネイルと大きいサムネイルの生成結果を保持する構造体。
/// </summary>
/// <param name="Small">小さいサムネイルのバイナリデータ。</param>
/// <param name="Large">大きいサムネイルのバイナリデータ。生成しない場合は null。</param>
public readonly record struct ThumbnailGenerationResult(byte[] Small, byte[]? Large);