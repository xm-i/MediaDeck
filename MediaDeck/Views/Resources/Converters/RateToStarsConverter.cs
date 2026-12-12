using Microsoft.UI.Xaml.Data;

namespace MediaDeck.Views.Resources.Converters;

/// <summary>
/// 評価値を星の文字列（例: ★★★）に変換するコンバーター。未評価（1 未満）は「—」にする。
/// </summary>
public class RateToStarsConverter : IValueConverter {
	/// <summary>
	/// 評価の最大値
	/// </summary>
	private const int MaxRate = 5;

	/// <summary>
	/// 未評価のときに表示する文字列
	/// </summary>
	private const string Unrated = "—";

	/// <inheritdoc />
	public object Convert(object value, Type targetType, object parameter, string language) {
		var rate = value switch {
			int i => i,
			double d => (int)Math.Round(d),
			_ => 0,
		};
		return rate < 1 ? Unrated : new string('★', Math.Min(rate, MaxRate));
	}

	/// <inheritdoc />
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		throw new NotImplementedException();
	}
}