using System.ComponentModel;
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
/// <param name="Direction">グループの並び順。</param>
public readonly record struct LoadedGroupState(GroupKey GroupKey, DateTime ReferenceDate, ListSortDirection Direction = ListSortDirection.Ascending);

/// <summary>
/// グループの並び順を決めるキー。DB でのグループ順（<see cref="GroupKeyHelper.ApplyGroupOrder"/>）と同じ順序になる。
/// </summary>
/// <param name="Number">数値で並べるキーの値（文字列で並べるキーでは 0）。</param>
/// <param name="Text">文字列で並べるキーの値（数値で並べるキーでは空文字列）。</param>
public readonly record struct GroupSortKey(long Number, string Text) : IComparable<GroupSortKey> {
	/// <inheritdoc />
	public int CompareTo(GroupSortKey other) {
		var result = this.Number.CompareTo(other.Number);
		return result != 0 ? result : string.CompareOrdinal(this.Text, other.Text);
	}
}