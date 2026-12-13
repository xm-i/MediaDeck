using System.Globalization;

using Microsoft.UI.Xaml.Data;

namespace MediaDeck.MediaItemTypes.UI.Base.Converters;

/// <summary>
/// int のプロパティを <c>NumberBox.Value</c>（double）と双方向にバインドするための Converter。
/// </summary>
/// <remarks>
/// NumberBox は入力欄を空にすると <see cref="double.NaN"/> を返すため、そのまま int に書き戻すと変換例外になる。
/// 空欄や int の範囲外の値は ConverterParameter に指定した値（省略時は 0）に置き換え、小数は四捨五入する。
/// </remarks>
public class NumberBoxIntConverter : IValueConverter {
	/// <inheritdoc />
	public object Convert(object value, Type targetType, object parameter, string language) {
		return value is int i ? (double)i : double.NaN;
	}

	/// <inheritdoc />
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		return ToInt(value as double? ?? double.NaN, parameter);
	}

	/// <summary>
	/// NumberBox の値を int に変換します。
	/// </summary>
	/// <param name="value">NumberBox の値。</param>
	/// <param name="parameter">空欄・範囲外のときに使う値（int または数値の文字列）。</param>
	/// <returns>変換後の値。</returns>
	public static int ToInt(double value, object? parameter) {
		if (double.IsNaN(value) || value < int.MinValue || value > int.MaxValue) {
			return parameter switch {
				int i => i,
				string s when int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed) => parsed,
				_ => 0,
			};
		}
		return (int)Math.Round(value, MidpointRounding.AwayFromZero);
	}
}