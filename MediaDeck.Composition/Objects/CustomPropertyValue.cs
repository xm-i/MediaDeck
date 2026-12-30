using System.Globalization;
using MediaDeck.Common.Utilities;

namespace MediaDeck.Composition.Objects;

/// <summary>
/// ファイルに入れたカスタムプロパティの値 1 つ。値の種類に応じて、どれか 1 つだけが入る。
/// </summary>
/// <param name="Text">文字の値。日付は <see cref="DateFormat"/> の形で入れる</param>
/// <param name="Number">数値の値。はい・いいえは 1 と 0 で入れる</param>
/// <param name="ChoiceId">選んだ選択肢のID</param>
public sealed record CustomPropertyValue(string? Text, double? Number, int? ChoiceId) {
	/// <summary>
	/// 日付を保存するときの形。文字の順がそのまま日付の順になる
	/// </summary>
	public const string DateFormat = "yyyy-MM-dd";

	/// <summary>
	/// 日付として読んだ値。日付でない場合は <c>null</c>
	/// </summary>
	public DateOnly? Date {
		get {
			return DateOnly.TryParseExact(this.Text, DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
		}
	}

	/// <summary>
	/// はい・いいえとして読んだ値。数値が入っていない場合は <c>null</c>
	/// </summary>
	public bool? Boolean {
		get {
			return this.Number is { } number ? number != 0 : null;
		}
	}

	/// <summary>
	/// 文字の値を作成します。
	/// </summary>
	/// <param name="text">文字</param>
	/// <returns>値</returns>
	public static CustomPropertyValue FromText(string text) {
		return new(text, null, null);
	}

	/// <summary>
	/// 数値の値を作成します。
	/// </summary>
	/// <param name="number">数値</param>
	/// <returns>値</returns>
	public static CustomPropertyValue FromNumber(double number) {
		return new(null, number, null);
	}

	/// <summary>
	/// 日付の値を作成します。
	/// </summary>
	/// <param name="date">日付</param>
	/// <returns>値</returns>
	public static CustomPropertyValue FromDate(DateOnly date) {
		return new(date.ToString(DateFormat, CultureInfo.InvariantCulture), null, null);
	}

	/// <summary>
	/// はい・いいえの値を作成します。
	/// </summary>
	/// <param name="value">はいなら <c>true</c></param>
	/// <returns>値</returns>
	public static CustomPropertyValue FromBoolean(bool value) {
		return new(null, value ? 1 : 0, null);
	}

	/// <summary>
	/// 選択肢の値を作成します。
	/// </summary>
	/// <param name="choiceId">選択肢ID</param>
	/// <returns>値</returns>
	public static CustomPropertyValue FromChoice(int choiceId) {
		return new(null, null, choiceId);
	}

	/// <summary>
	/// 同じ値かどうかを判定します。DB の列の照合順序に合わせ、英字の大文字と小文字は区別しません。
	/// </summary>
	/// <param name="other">比較する値</param>
	/// <returns>同じ値なら <c>true</c></returns>
	public bool Equals(CustomPropertyValue? other) {
		return other is not null
			&& SqliteNoCaseComparer.Instance.Equals(this.Text, other.Text)
			&& Nullable.Equals(this.Number, other.Number)
			&& this.ChoiceId == other.ChoiceId;
	}

	/// <inheritdoc />
	public override int GetHashCode() {
		return HashCode.Combine(this.Text is null ? 0 : SqliteNoCaseComparer.Instance.GetHashCode(this.Text), this.Number, this.ChoiceId);
	}
}