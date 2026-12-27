using Microsoft.UI.Xaml.Data;

namespace MediaDeck.MediaItemTypes.UI.Base.Converters;

/// <summary>
/// double のプロパティを <c>NumberBox.Value</c> と双方向にバインドするための Converter。
/// </summary>
/// <remarks>
/// NumberBox は入力欄を空にすると <see cref="double.NaN"/> を返す。そのまま書き戻すと、同じプロパティにバインドした
/// スライダーなどに渡ってしまうため、空欄は 0 に置き換える。
/// </remarks>
public class NumberBoxDoubleConverter : IValueConverter {
	/// <inheritdoc />
	public object Convert(object value, Type targetType, object parameter, string language) {
		return value;
	}

	/// <inheritdoc />
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		return value is double number && !double.IsNaN(number) ? number : 0d;
	}
}