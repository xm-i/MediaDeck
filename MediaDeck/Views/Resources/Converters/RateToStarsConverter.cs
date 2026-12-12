using MediaDeck.Common.Utilities;
using Microsoft.UI.Xaml.Data;

namespace MediaDeck.Views.Resources.Converters;

/// <summary>
/// 評価値を星の文字列（例: ★★★）に変換するコンバーター。未評価は「—」にする。
/// </summary>
public class RateToStarsConverter : IValueConverter {
	/// <inheritdoc />
	public object Convert(object value, Type targetType, object parameter, string language) {
		return value is int rate ? RateDisplayUtility.ToStarsText(rate) : RateDisplayUtility.UnratedText;
	}

	/// <inheritdoc />
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		throw new NotImplementedException();
	}
}