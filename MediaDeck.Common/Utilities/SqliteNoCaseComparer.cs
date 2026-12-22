namespace MediaDeck.Common.Utilities;

/// <summary>
/// SQLite の照合順序 <c>NOCASE</c> と同じ規則で文字列を比較します。
/// ASCII の英字だけ大文字と小文字を区別せず、それ以外は文字コードの順に並べます。
/// DB の一意制約や並び順と結果を合わせたいときに使います。
/// </summary>
public sealed class SqliteNoCaseComparer : IComparer<string>, IEqualityComparer<string> {
	/// <summary>
	/// 共有インスタンス。
	/// </summary>
	public static readonly SqliteNoCaseComparer Instance = new();

	/// <summary>
	/// <see cref="SqliteNoCaseComparer"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	private SqliteNoCaseComparer() {
	}

	/// <inheritdoc />
	public int Compare(string? x, string? y) {
		if (ReferenceEquals(x, y)) {
			return 0;
		}
		if (x is null) {
			return -1;
		}
		if (y is null) {
			return 1;
		}
		var length = Math.Min(x.Length, y.Length);
		for (var i = 0; i < length; i++) {
			var left = Fold(x[i]);
			var right = Fold(y[i]);
			if (left != right) {
				return ToCodePointOrder(left).CompareTo(ToCodePointOrder(right));
			}
		}
		return x.Length.CompareTo(y.Length);
	}

	/// <inheritdoc />
	public bool Equals(string? x, string? y) {
		return this.Compare(x, y) == 0;
	}

	/// <inheritdoc />
	public int GetHashCode(string obj) {
		ArgumentNullException.ThrowIfNull(obj);
		var hash = new HashCode();
		foreach (var c in obj) {
			hash.Add(Fold(c));
		}
		return hash.ToHashCode();
	}

	/// <summary>
	/// ASCII の大文字を小文字にそろえます。
	/// </summary>
	/// <param name="c">対象の文字。</param>
	/// <returns>そろえた文字。</returns>
	private static char Fold(char c) {
		return char.IsAsciiLetterUpper(c) ? (char)(c | 0x20) : c;
	}

	/// <summary>
	/// 比較に使う順序の値を取得します。DB は UTF-8 で比べるため、サロゲートペアで表す文字は、ほかのどの文字よりも後ろに並べます。
	/// </summary>
	/// <param name="c">対象の文字。</param>
	/// <returns>順序の値。</returns>
	private static int ToCodePointOrder(char c) {
		return char.IsSurrogate(c) ? c + 0x10000 : c;
	}
}