using MediaDeck.Composition.Enum;

namespace MediaDeck.Composition.Tables;

/// <summary>
/// メディアアイテム閲覧履歴テーブル
/// </summary>
public class MediaItemViewHistory {
	/// <summary>
	/// メディアアイテム閲覧履歴ID
	/// </summary>
	public long MediaItemViewHistoryId {
		get;
		set;
	}

	/// <summary>
	/// メディアアイテムID
	/// </summary>
	public long MediaItemId {
		get;
		set;
	}

	/// <summary>
	/// メディアアイテム
	/// </summary>
	public MediaItem MediaItem {
		get {
			return field ?? throw new InvalidOperationException();
		}
		set;
	}

	/// <summary>
	/// 開いた日時（ローカル時刻）
	/// </summary>
	public DateTime ViewedTime {
		get;
		set;
	}

	/// <summary>
	/// どこで開いたか
	/// </summary>
	public MediaViewSource ViewSource {
		get;
		set;
	}
}