using MediaDeck.Composition.Objects;

namespace MediaDeck.MediaItemTypes.Archive.Models;

/// <summary>
/// アーカイブのサムネイルを作り直すときの設定値です。
/// </summary>
/// <param name="EntryIndex">アーカイブ内の画像エントリのうち、何番目 (1 始まり) を代表画像とするか。</param>
/// <param name="IsRandom">番号を使わず、アーカイブごとにランダムに選んだ画像を代表画像とするかどうか。</param>
public sealed record ArchiveThumbnailRegenerationSettings(int EntryIndex, bool IsRandom = false) : ThumbnailRegenerationSettings;