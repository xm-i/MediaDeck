using MediaDeck.Composition.Enum;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Help;

/// <summary>
/// ログコンソールの <c>x:Bind</c> 関数バインディング用 UI ヘルパー。
/// Window はリソースを持たず、<c>x:Bind</c> でコンバーターを参照できないため、静的関数で変換する。
/// </summary>
public static class LogConsoleUiHelper {
	/// <summary>
	/// ログレベルに応じたレベル表示用の <see cref="Style"/> を返します。
	/// エラー以上は赤、警告は黄、それ以外は控えめな色にして、問題のある行を見つけやすくする。
	/// </summary>
	/// <remarks>
	/// 色はスタイルの <c>ThemeResource</c> で指定する。ブラシをアプリのリソースから直接取り出すと、
	/// ウィンドウのテーマ（RequestedTheme）ではなくアプリ全体（Windows）のテーマの色になり、
	/// ダークモードでも黒い文字になるため。スタイルなら適用先の要素のテーマで色が決まり、テーマの切り替えにも追従する。
	/// </remarks>
	/// <param name="level">ログレベル</param>
	/// <returns>レベル表示用のスタイル。見つからない場合は <see langword="null"/>（既定の文字色になる）</returns>
	public static Style? LevelToStyle(AppLogLevel level) {
		var key = level switch {
			AppLogLevel.Error or AppLogLevel.Fatal => "LogLevelErrorTextBlockStyle",
			AppLogLevel.Warning => "LogLevelWarningTextBlockStyle",
			_ => "LogLevelDefaultTextBlockStyle"
		};
		return GetStyle(key);
	}

	/// <summary>
	/// アプリのリソースからスタイルを取得します。
	/// </summary>
	/// <param name="key">リソースのキー</param>
	/// <returns>スタイル。取得できない場合は <see langword="null"/></returns>
	private static Style? GetStyle(string key) {
		if (Application.Current?.Resources.TryGetValue(key, out var resource) == true && resource is Style style) {
			return style;
		}

		return null;
	}
}