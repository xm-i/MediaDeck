namespace MediaDeck.Composition.Tables;

public class PositionAddress {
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
	/// 階層の順番（0 始まりの昇順。0 が国などの最上位、大きいほど詳細な階層）
	/// </summary>
	public int SequenceNumber {
		get;
		set;
	}

	/// <summary>
	/// 場所の種類
	/// </summary>
	public string Type {
		get {
			return field ?? throw new InvalidOperationException();
		}
		set;
	}

	/// <summary>
	/// 名前
	/// </summary>
	public string Name {
		get {
			return field ?? throw new InvalidOperationException();
		}
		set;
	}

	/// <summary>
	/// 位置情報
	/// </summary>
	public Position Position {
		get {
			return field ?? throw new InvalidOperationException();
		}
		set;
	}
}