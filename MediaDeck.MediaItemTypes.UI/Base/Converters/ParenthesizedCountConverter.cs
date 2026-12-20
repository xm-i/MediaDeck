using CommunityToolkit.Mvvm.DependencyInjection;

using MediaDeck.Composition.Interfaces;

using Microsoft.UI.Xaml.Data;

namespace MediaDeck.MediaItemTypes.UI.Base.Converters;

/// <summary>
/// 件数を括弧で囲んだ表示用の文字列（<c>(12)</c>、中国語・日本語では <c>（12）</c>）に変換するコンバーター。
/// </summary>
/// <remarks>
/// 括弧の種類と、名前との間の空白は言語ごとにリソース（<see cref="StringProviderFormatExtensions"/>）で切り替える。
/// </remarks>
public class ParenthesizedCountConverter : IValueConverter {
	/// <summary>
	/// 名前の直後に続けて表示するかどうか。<see langword="true"/> の場合、半角括弧の言語では前に空白を入れる（例: <c>タグ名 (12)</c>）。
	/// </summary>
	public bool IsSuffix {
		get;
		set;
	}

	/// <summary>
	/// 件数を括弧で囲んだ文字列に変換します。
	/// </summary>
	/// <param name="value">件数、または表示済みの件数の文字列。</param>
	/// <param name="targetType">変換先の型。</param>
	/// <param name="parameter">使用しない。</param>
	/// <param name="language">使用しない。</param>
	/// <returns>表示用の文字列。</returns>
	public object Convert(object value, Type targetType, object parameter, string language) {
		var provider = Ioc.Default.GetService<IStringProvider>();
		if (provider is null) {
			return this.IsSuffix ? $" ({value})" : $"({value})";
		}
		return this.IsSuffix ? provider.FormatCountSuffix(value) : provider.FormatParenthesizedCount(value);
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