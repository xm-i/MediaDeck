namespace MediaDeck.Core.Services.ThumbnailFolder;

/// <summary>
/// どの登録からも使われていない、サムネイルか、サムネイルに指定された元の画像のファイル。
/// </summary>
/// <param name="RootPath">サムネイルのフォルダか、元の画像のフォルダのパス。</param>
/// <param name="RelativePath"><paramref name="RootPath"/> からの相対パス（区切りは <c>/</c>）。</param>
/// <param name="FileSize">ファイルサイズ（バイト）。</param>
public readonly record struct UnusedThumbnail(string RootPath, string RelativePath, long FileSize);