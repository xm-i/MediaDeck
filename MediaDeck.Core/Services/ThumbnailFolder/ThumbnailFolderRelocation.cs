namespace MediaDeck.Core.Services.ThumbnailFolder;

/// <summary>
/// データの保存先が変わり、サムネイルのフォルダが前の保存先を指したままになっている状態。
/// </summary>
/// <param name="PreviousFolder">前の保存先にあるサムネイルのフォルダ。</param>
/// <param name="CurrentFolder">今の保存先にあるサムネイルのフォルダ。</param>
/// <param name="HasPreviousThumbnails">前の保存先にサムネイルがあるかどうか。</param>
/// <param name="HasCurrentThumbnails">今の保存先にサムネイルがあるかどうか。</param>
public sealed record ThumbnailFolderRelocation(string PreviousFolder, string CurrentFolder, bool HasPreviousThumbnails, bool HasCurrentThumbnails);