using MediaDeck.Common.Utilities;
using Microsoft.UI.Xaml.Data;

namespace MediaDeck.MediaItemTypes.UI.Base.Converters;

/// <summary>
/// 秒数（double?）を短い時間文字列（h:mm:ss または m:ss）に変換するConverter
/// </summary>
public class DurationToStringConverter : IValueConverter {
	public object Convert(object value, Type targetType, object parameter, string language) {
		if (value is double seconds && double.IsFinite(seconds) && seconds >= 0d) {
			return DurationText.Format(Math.Truncate(seconds));
		}
		return string.Empty;
	}

	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		throw new NotImplementedException();
	}
}