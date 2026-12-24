using MediaDeck.Common.Utilities;

using Microsoft.UI.Xaml.Data;

namespace MediaDeck.Views.Resources.Converters;

/// <summary>
/// バイト数を表示用のファイルサイズの文字列に変換するコンバーター。単位は UI の言語に合わせる。
/// </summary>
public class FileSizeConverter : IValueConverter {
	/// <summary>
	/// バイト数を表示用の文字列に変換します。0 以下や数値でない場合は <c>-</c> を返します。
	/// </summary>
	/// <param name="value">バイト数。</param>
	/// <param name="targetType">変換先の型。</param>
	/// <param name="parameter">使用しない。</param>
	/// <param name="language">使用しない。</param>
	/// <returns>表示用の文字列。</returns>
	public object Convert(object value, Type targetType, object parameter, string language) {
		return value is long size and > 0 ? FileSizeText.Format(size) : "-";
	}

	/// <summary>
	/// 逆変換はサポートしません。
	/// </summary>
	/// <param name="value">変換元の値。</param>
	/// <param name="targetType">変換先の型。</param>
	/// <param name="parameter">使用しない。</param>
	/// <param name="language">使用しない。</param>
	/// <returns>なし。</returns>
	/// <exception cref="NotImplementedException">常に送出します。</exception>
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		throw new NotImplementedException();
	}
}