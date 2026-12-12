using System.Globalization;
using Microsoft.UI.Xaml.Data;

namespace MediaDeck.Views.Resources.Converters;

/// <summary>
/// 日時を、現在のカルチャの短い日付と時刻の書式（例: 2025/08/14 14:22）で 1 行の文字列に変換するコンバーター。
/// </summary>
public class DateTimeToShortStringConverter : IValueConverter {
	/// <inheritdoc />
	public object Convert(object value, Type targetType, object parameter, string language) {
		return value is DateTime dateTime && dateTime != default
			? dateTime.ToString("g", CultureInfo.CurrentCulture)
			: string.Empty;
	}

	/// <inheritdoc />
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		throw new NotImplementedException();
	}
}