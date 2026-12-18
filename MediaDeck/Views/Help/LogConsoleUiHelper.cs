using MediaDeck.Composition.Enum;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace MediaDeck.Views.Help;

/// <summary>
/// ログコンソールの <c>x:Bind</c> 関数バインディング用 UI ヘルパー。
/// Window はリソースを持たず、<c>x:Bind</c> でコンバーターを参照できないため、静的関数で変換する。
/// </summary>
public static class LogConsoleUiHelper {
	private static readonly SolidColorBrush _errorFallbackBrush = new(Colors.IndianRed);
	private static readonly SolidColorBrush _warningFallbackBrush = new(Colors.Goldenrod);
	private static readonly SolidColorBrush _defaultFallbackBrush = new(Colors.Gray);

	/// <summary>
	/// ログレベルに応じた文字色のブラシを返します。
	/// エラー以上は赤、警告は黄、それ以外は控えめな色にして、問題のある行を見つけやすくする。
	/// </summary>
	/// <param name="level">ログレベル</param>
	/// <returns>文字色のブラシ</returns>
	public static Brush LevelToBrush(AppLogLevel level) {
		return level switch {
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
}