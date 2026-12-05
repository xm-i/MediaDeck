using MediaDeck.Composition.Enum;

namespace MediaDeck.Core.Models.Files.Group;

/// <summary>
/// メディアアイテムが属するグループの識別子と表示名を保持する記述子。
/// </summary>
/// <param name="Id">グループを一意に識別するID。</param>
/// <param name="DisplayName">UIに表示するグループ名。</param>
public readonly record struct MediaGroupDescriptor(string Id, string DisplayName);

/// <summary>
/// 読み込み済みファイル一覧に適用されているグルーピング状態のスナップショット。
/// </summary>
/// <param name="GroupKey">適用中のグルーピングキー。</param>
/// <param name="ReferenceDate">相対日付バケットの基準日。</param>
public readonly record struct LoadedGroupState(GroupKey GroupKey, DateTime ReferenceDate);