using CommunityToolkit.Mvvm.DependencyInjection;

using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files.SearchConditions;

using Microsoft.UI.Xaml.Data;

namespace MediaDeck.Views.Resources.Converters;

/// <summary>
/// メタデータのキーを、表示言語の名前に変換するコンバーター（<see cref="MetadataKeyDisplayHelper"/>）。
/// </summary>
public class MetadataKeyToDisplayNameConverter : IValueConverter {
	private IStringProvider? _stringProvider;

	/// <summary>
	/// 文字列プロバイダーを取得します。
	/// </summary>
	private IStringProvider StringProvider {
		get {
			return this._stringProvider ??= Ioc.Default.GetRequiredService<IStringProvider>();
		}
	}

	/// <summary>
	/// メタデータのキーを表示名に変換します。
	/// </summary>
	/// <param name="value">メタデータのキー</param>
	/// <param name="targetType">変換先型（string）</param>
	/// <param name="parameter">変換パラメータ（不使用）</param>
	/// <param name="language">言語（不使用）</param>
	/// <returns>表示名</returns>
	public object Convert(object? value, Type targetType, object parameter, string language) {
		return MetadataKeyDisplayHelper.GetDisplayName(value as string, this.StringProvider);
	}

	/// <summary>
	/// 逆変換はサポートしません。
	/// </summary>
	/// <param name="value">値</param>
	/// <param name="targetType">変換先型</param>
	/// <param name="parameter">変換パラメータ</param>
	/// <param name="language">言語</param>
	/// <returns>なし</returns>
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		throw new NotImplementedException();
	}
}