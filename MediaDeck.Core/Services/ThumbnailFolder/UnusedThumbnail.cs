namespace MediaDeck.Core.Services.ThumbnailFolder;

/// <summary>
/// どの登録からも使われていないサムネイルのファイル。
/// </summary>
/// <param name="RelativePath">サムネイルのフォルダからの相対パス（区切りは <c>/</c>）。</param>
/// <param name="FileSize">ファイルサイズ（バイト）。</param>
public readonly record struct UnusedThumbnail(string RelativePath, long FileSize);