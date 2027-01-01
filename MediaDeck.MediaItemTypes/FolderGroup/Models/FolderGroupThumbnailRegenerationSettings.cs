using MediaDeck.Composition.Objects;

namespace MediaDeck.MediaItemTypes.FolderGroup.Models;

/// <summary>
/// フォルダグループのサムネイルを作り直すときの設定値です。
/// </summary>
/// <param name="ItemIndex">フォルダ内アイテムの何番目 (1 始まり) のサムネイルを使うか。</param>
/// <param name="IsRandom">番号を使わず、フォルダグループごとにランダムに選んだアイテムのサムネイルを使うかどうか。</param>
public sealed record FolderGroupThumbnailRegenerationSettings(int ItemIndex, bool IsRandom = false) : ThumbnailRegenerationSettings;