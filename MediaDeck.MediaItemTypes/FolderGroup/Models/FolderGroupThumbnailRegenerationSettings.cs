using MediaDeck.Composition.Objects;

namespace MediaDeck.MediaItemTypes.FolderGroup.Models;

/// <summary>
/// フォルダグループのサムネイルを作り直すときの設定値です。
/// </summary>
/// <param name="ItemIndex">フォルダ内アイテムの何番目 (1 始まり) のサムネイルを使うか。</param>
public sealed record FolderGroupThumbnailRegenerationSettings(int ItemIndex) : ThumbnailRegenerationSettings;