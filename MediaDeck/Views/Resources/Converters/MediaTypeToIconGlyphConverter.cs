using MediaDeck.Composition.Enum;
using Microsoft.UI.Xaml.Data;

namespace MediaDeck.Views.Resources.Converters;

/// <summary>
/// <see cref="MediaType"/> を Segoe Fluent Icons のアイコングリフに変換するコンバーター。
/// </summary>
public sealed class MediaTypeToIconGlyphConverter : IValueConverter {
	/// <summary>
	/// <see cref="MediaType"/> 列挙値を、対応するアイコングリフ文字列に変換します。
	/// </summary>
	/// <param name="value">MediaType 列挙値。</param>
	/// <param name="targetType">変換先の型。</param>
	/// <param name="parameter">未使用。</param>
	/// <param name="language">未使用。</param>
	/// <returns>Segoe Fluent Icons のグリフ文字列。</returns>
	public object Convert(object? value, Type targetType, object parameter, string language) {
		return value is MediaType mediaType
			? GetGlyph(mediaType)
			: "\uE8A5";
	}

	/// <summary>
	/// <see cref="MediaType"/> に対応する Segoe Fluent Icons のグリフ文字列を返します。
	/// </summary>
	/// <param name="mediaType">メディアタイプ。</param>
	/// <returns>グリフ文字列。</returns>
	public static string GetGlyph(MediaType mediaType) {
		return mediaType switch {
			MediaType.Image => "\uE91B",
			MediaType.Video => "\uE714",
			MediaType.Pdf => "\uEA90",
			MediaType.Archive => "\uF012",
			MediaType.FolderGroup => "\uE8B7",
			_ => "\uE8A5",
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