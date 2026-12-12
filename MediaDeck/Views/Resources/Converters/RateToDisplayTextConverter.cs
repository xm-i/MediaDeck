using MediaDeck.Common.Utilities;

using Microsoft.UI.Xaml.Data;

namespace MediaDeck.Views.Resources.Converters;

/// <summary>
/// レート値を表示用の文字列に変換するコンバーター。未評価（負の値）は「—」として表示します。
/// </summary>
public class RateToDisplayTextConverter : IValueConverter {
	/// <summary>
	/// レート値を表示用の文字列に変換します。
	/// </summary>
	public object Convert(object value, Type targetType, object parameter, string language) {
		return value is int rate ? RateDisplayUtility.ToDisplayText(rate) : RateDisplayUtility.UnratedText;
	}

	/// <summary>
	/// 逆変換はサポートしません。
	/// </summary>
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		throw new NotImplementedException();
	}
}