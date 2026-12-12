using System.Globalization;

using Microsoft.UI.Xaml.Data;

namespace MediaDeck.Views.Resources.Converters;

/// <summary>
/// 件数などの整数を、現在のカルチャの桁区切り付き文字列（例: 14,061）に変換するコンバーター。
/// </summary>
public class NumberToGroupedStringConverter : IValueConverter {
	/// <summary>
	/// 整数を桁区切り付きの文字列に変換します。
	/// </summary>
	/// <param name="value">変換する値。</param>
	/// <param name="targetType">変換先の型。</param>
	/// <param name="parameter">未使用。</param>
	/// <param name="language">未使用。</param>
	/// <returns>桁区切り付きの文字列。整数でない場合は値の文字列表現。</returns>
	public object Convert(object value, Type targetType, object parameter, string language) {
		return value switch {
			int i => i.ToString("N0", CultureInfo.CurrentCulture),
			long l => l.ToString("N0", CultureInfo.CurrentCulture),
			_ => value?.ToString() ?? string.Empty
		};
	}

	/// <summary>
	/// 逆変換はサポートしません。
	/// </summary>
	/// <param name="value">変換する値。</param>
	/// <param name="targetType">変換先の型。</param>
	/// <param name="parameter">未使用。</param>
	/// <param name="language">未使用。</param>
	/// <returns>なし。</returns>
	/// <exception cref="NotImplementedException">常にスローされます。</exception>
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		throw new NotImplementedException();
	}
}