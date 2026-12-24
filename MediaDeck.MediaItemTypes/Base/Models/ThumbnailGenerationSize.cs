namespace MediaDeck.MediaItemTypes.Base.Models;

/// <summary>
/// 作るサムネイルのサイズです。
/// </summary>
/// <param name="Small">小さいサムネイルの長辺サイズ。</param>
/// <param name="Large">大きいサムネイルの長辺の上限サイズ。大きいサムネイルを作らない場合は null。</param>
public readonly record struct ThumbnailGenerationSize(int Small, int? Large);