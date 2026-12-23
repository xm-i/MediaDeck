using MediaDeck.Composition.Objects;
using MediaDeck.Views.Resources.Converters;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// グリッドのカードに表示する文字列を組み立てる、XAML の関数バインディング（<c>x:Bind</c>）用のヘルパーです。
/// </summary>
public static class MediaCardTextHelper {
	/// <summary>
	/// 日時と解像度を並べた文字列（例: <c>2025/08/14 14:22  1920×1080</c>）を作ります。
	/// </summary>
	/// <param name="time">日時。</param>
	/// <param name="resolution">解像度。ない場合は <c>null</c>。</param>
	/// <returns>表示用の文字列。</returns>
	public static string TimeAndResolution(DateTime time, ComparableSize? resolution) {
		return $"{DateTimeToShortStringConverter.Format(time)}  {resolution}".Trim();
	}
}