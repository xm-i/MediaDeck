using MediaDeck.Composition.Enum;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;

namespace MediaDeck.Views.Resources.Converters;

/// <summary>
/// ログレベル (<see cref="AppLogLevel"/>) をログコンソールでの文字色のブラシに変換するコンバーター。
/// エラー以上は赤、警告は黄、それ以外は控えめな色にして、問題のある行を見つけやすくする。
/// </summary>
public class AppLogLevelToBrushConverter : IValueConverter {
	private static readonly SolidColorBrush _errorFallbackBrush = new(Colors.IndianRed);
	private static readonly SolidColorBrush _warningFallbackBrush = new(Colors.Goldenrod);
	private static readonly SolidColorBrush _defaultFallbackBrush = new(Colors.Gray);

	/// <summary>
	/// <see cref="AppLogLevel"/> の値に応じたブラシを返します。
	/// </summary>
	/// <param name="value">変換対象の <see cref="AppLogLevel"/></param>
	/// <param name="targetType">ターゲットの型</param>
	/// <param name="parameter">コンバーターパラメータ</param>
	/// <param name="language">言語情報</param>
	/// <returns>対応するブラシ</returns>
	public object Convert(object value, Type targetType, object parameter, string language) {
		return value switch {
			AppLogLevel.Error or AppLogLevel.Fatal => GetBrush("SystemFillColorCriticalBrush", _errorFallbackBrush),
			AppLogLevel.Warning => GetBrush("SystemFillColorCautionBrush", _warningFallbackBrush),
			_ => GetBrush("TextFillColorSecondaryBrush", _defaultFallbackBrush)
		};
	}

	/// <summary>
	/// アプリのリソースからブラシを取得します。取得できない場合は代わりのブラシを返します。
	/// </summary>
	/// <param name="key">リソースのキー</param>
	/// <param name="fallback">取得できない場合のブラシ</param>
	/// <returns>ブラシ</returns>
	private static Brush GetBrush(string key, Brush fallback) {
		if (Application.Current?.Resources.TryGetValue(key, out var resource) == true && resource is Brush brush) {
			return brush;
		}

		return fallback;
	}

	/// <summary>
	/// 値の逆変換を行います（未サポート）。
	/// </summary>
	/// <param name="value">変換対象の値</param>
	/// <param name="targetType">ターゲットの型</param>
	/// <param name="parameter">コンバーターパラメータ</param>
	/// <param name="language">言語情報</param>
	/// <returns>常に例外をスローします</returns>
	public object ConvertBack(object value, Type targetType, object parameter, string language) {
		throw new NotImplementedException();
	}
}