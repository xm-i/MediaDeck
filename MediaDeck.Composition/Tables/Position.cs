namespace MediaDeck.Composition.Tables;

public class Position {
	/// <summary>
	/// 緯度
	/// </summary>
	public double Latitude {
		get;
		set;
	}

	/// <summary>
	/// 経度
	/// </summary>
	public double Longitude {
		get;
		set;
	}

	/// <summary>
	/// 表示名
	/// </summary>
	public string? DisplayName {
		get;
		set;
	}

	/// <summary>
	/// アドレス
	/// </summary>
	public virtual ICollection<PositionAddress> Addresses {
		get {
			return field ?? throw new InvalidOperationException();
		}
		set;
	}

	/// <summary>
	/// データ取得済みか否か
	/// </summary>
	public bool IsAcquired {
		get;
		set;
	}

	/// <summary>
	/// メディアアイテム
	/// </summary>
	public ICollection<MediaItem> MediaItems {
		get {
			return field ?? throw new InvalidOperationException();
		}
		set;
	}
}