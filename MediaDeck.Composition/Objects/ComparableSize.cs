namespace MediaDeck.Composition.Objects;

/// <summary>
/// 比較可能なサイズ構造体
/// </summary>
public struct ComparableSize : IComparable<ComparableSize>, IComparable {
	/// <summary>
	/// 幅
	/// </summary>
	public double Width {
		get;
		set {
			field = value;
			this.UpdateArea();
		}
	}

	/// <summary>
	/// 高さ
	/// </summary>
	public double Height {
		get;
		set {
			field = value;
			this.UpdateArea();
		}
	}

	/// <summary>
	/// 面積
	/// </summary>
	public double Area {
		get;
		private set;
	}

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="width">幅</param>
	/// <param name="height">高さ</param>
	public ComparableSize(double width, double height) : this() {
		this.Width = width;
		this.Height = height;
	}

	/// <summary>
	/// 面積更新
	/// </summary>
	private void UpdateArea() {
		if (double.IsNaN(this.Width) || double.IsNaN(this.Height)) {
			this.Area = double.NaN;
		} else {
			this.Area = this.Width * this.Height;
		}
	}

	public int CompareTo(ComparableSize other) {
		if (this.Area > other.Area) {
			return 1;
		} else if (this.Area < other.Area) {
			return -1;
		} else {
			return 0;
		}
	}

	public int CompareTo(object? obj) {
		if (obj is ComparableSize cs) {
			return this.CompareTo(cs);
		} else {
			return -1;
		}
	}

	public static bool operator ==(ComparableSize cs, ComparableSize cs2) {
		return cs.CompareTo(cs2) == 0;
	}

	public static bool operator !=(ComparableSize cs, ComparableSize cs2) {
		return cs.CompareTo(cs2) != 0;
	}

	public static bool operator <(ComparableSize cs, ComparableSize cs2) {
		return cs.CompareTo(cs2) < 0;
	}

	public static bool operator >(ComparableSize cs, ComparableSize cs2) {
		return cs.CompareTo(cs2) > 0;
	}

	public static bool operator <=(ComparableSize cs, ComparableSize cs2) {
		return cs.CompareTo(cs2) <= 0;
	}

	public static bool operator >=(ComparableSize cs, ComparableSize cs2) {
		return cs.CompareTo(cs2) >= 0;
	}

	/// <summary>
	/// 解像度を表示用の文字列にします（例: <c>1920×1080</c>）。
	/// </summary>
	/// <remarks>
	/// 解像度フィルターの入力欄やプリセットと同じく乗算記号 <c>×</c> を使い、数値は地域設定にかかわらず桁区切りなしで表示する。
	/// </remarks>
	/// <returns>表示用の文字列。</returns>
	public override string ToString() {
		return string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{this.Width}×{this.Height}");
	}

	/// <inheritdoc/>
	public override bool Equals(object? obj) {
		if (obj is not ComparableSize cs) {
			return false;
		}

		return this.Width.CompareTo(cs.Width) == 0 &&
			this.Height.CompareTo(cs.Height) == 0;
	}

	public override int GetHashCode() {
		return this.Width.GetHashCode() ^ this.Height.GetHashCode();
	}
}