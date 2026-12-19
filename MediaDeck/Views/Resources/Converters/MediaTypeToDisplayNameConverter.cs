using CommunityToolkit.Mvvm.DependencyInjection;

using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;

using Microsoft.UI.Xaml.Data;

namespace MediaDeck.Views.Resources.Converters;

/// <summary>
/// <see cref="MediaType"/> を多言語対応された表示名に変換するコンバーター。
/// </summary>
public class MediaTypeToDisplayNameConverter : IValueConverter {
	private IStringProvider? _stringProvider;

	private IStringProvider StringProvider {
		get {
			return this._stringProvider ??= Ioc.Default.GetRequiredService<IStringProvider>();
		}
	}

	/// <summary>
	/// <see cref="MediaType"/> 列挙値を、対応する表示名に変換します。
	/// </summary>
	/// <param name="value">MediaType 列挙値。</param>
	/// <param name="targetType">変換先の型。</param>
	/// <param name="parameter">未使用。</param>
	/// <param name="language">未使用。</param>
	/// <returns>表示名。MediaType でない場合は空文字列。</returns>
	public object Convert(object? value, Type targetType, object parameter, string language) {
		return value is MediaType mediaType
			? this.StringProvider.GetString($"Group_MediaType_{mediaType}")
			: string.Empty;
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