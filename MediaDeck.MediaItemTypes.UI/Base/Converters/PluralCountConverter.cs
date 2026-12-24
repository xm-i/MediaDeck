using System.Globalization;

using CommunityToolkit.Mvvm.DependencyInjection;

using MediaDeck.Composition.Interfaces;

using Microsoft.UI.Xaml.Data;

namespace MediaDeck.MediaItemTypes.UI.Base.Converters;

/// <summary>
/// 件数を、複数形のリソース（<c>ConverterParameter</c> のベースキー。既定は <c>Common_ItemCountFormat</c>）で表示用の文字列に変換するコンバーター。
/// </summary>
/// <remarks>
/// 件数と「件」「items」などを別のテキストに分けると、語順や複数形、韓国語の空白を言語ごとに直せないため、1 つの書式キーで組み立てる。
/// 書式の <c>{0}</c> には現在のカルチャの桁区切りを入れた件数を渡す。
/// </remarks>
public class PluralCountConverter : IValueConverter {
	/// <summary>
	/// ベースキーを省略したときに使う、汎用の件数の書式キー。
	/// </summary>
	public const string DefaultBaseKey = "Common_ItemCountFormat";

	/// <summary>
	/// 件数を表示用の文字列に変換します。
	/// </summary>
	/// <param name="value">件数（<see cref="int"/> または <see cref="long"/>）。</param>
	/// <param name="targetType">変換先の型。</param>
	/// <param name="parameter">複数形のベースキー。</param>
	/// <param name="language">使用しない。</param>
	/// <returns>表示用の文字列。</returns>
	public object Convert(object value, Type targetType, object parameter, string language) {
		var count = value switch {
			int i => i,
			long l => l,
			_ => (long?)null,
		};
		if (count is not { } c) {
			return value?.ToString() ?? string.Empty;
		}
		var baseKey = parameter as string is { Length: > 0 } key ? key : DefaultBaseKey;
		var formatted = c.ToString("N0", CultureInfo.CurrentCulture);
		var provider = Ioc.Default.GetService<IStringProvider>();
		return provider?.GetPluralString(baseKey, c, formatted) ?? formatted;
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