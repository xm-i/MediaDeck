using CommunityToolkit.Mvvm.DependencyInjection;

using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;

using Microsoft.UI.Xaml.Data;

namespace MediaDeck.MediaItemTypes.UI.Base.Converters;

/// <summary>
/// <see cref="ExecutionType"/> を多言語対応された表示名に変換するコンバーター。
/// </summary>
public class ExecutionTypeToDisplayNameConverter : IValueConverter {
	/// <summary>
	/// <see cref="ExecutionType"/> 列挙値を、対応する表示名に変換します。
	/// </summary>
	/// <param name="value">ExecutionType 列挙値。</param>
	/// <param name="targetType">変換先の型。</param>
	/// <param name="parameter">使用しない。</param>
	/// <param name="language">使用しない。</param>
	/// <returns>表示名。ExecutionType でない場合は空文字列。</returns>
	public object Convert(object? value, Type targetType, object parameter, string language) {
		return value is ExecutionType executionType
			? Ioc.Default.GetRequiredService<IStringProvider>().GetString($"Execution_ExecutionType_{executionType}")
			: string.Empty;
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