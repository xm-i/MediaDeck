using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Serilog;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// <see cref="ContentDialog"/> を、同じウィンドウで同時に 2 つ表示しないように表示するヘルパークラス。
/// WinUI では 1 つのウィンドウ（XamlRoot）で同時に開ける ContentDialog は 1 つだけで、
/// 2 つ目の ShowAsync は例外になるため、すでに開いている場合は表示せずに <see cref="ContentDialogResult.None"/>（キャンセル扱い）を返す。
/// UI スレッドからのみ呼び出すこと。
/// </summary>
public static class ContentDialogGuard {
	/// <summary>
	/// ダイアログを表示中の XamlRoot。UI スレッドからのみアクセスする。
	/// </summary>
	private static readonly HashSet<XamlRoot> _openXamlRoots = [];

	/// <summary>
	/// 同じウィンドウで他のダイアログが開いていなければ、ダイアログを表示します。
	/// </summary>
	/// <param name="dialog">表示するダイアログ。<see cref="ContentDialog.XamlRoot"/> を設定しておくこと。</param>
	/// <returns>ダイアログの結果。他のダイアログが開いていて表示できなかった場合は <see cref="ContentDialogResult.None"/>。</returns>
	public static async Task<ContentDialogResult> ShowAsync(ContentDialog dialog) {
		var xamlRoot = dialog.XamlRoot;
		if (xamlRoot != null && !_openXamlRoots.Add(xamlRoot)) {
			Log.Information("他のダイアログを表示中のため、ダイアログを表示しませんでした: {DialogType}", dialog.GetType().Name);
			return ContentDialogResult.None;
		}
		try {
			return await dialog.ShowAsync();
		} catch (COMException ex) {
			// このヘルパーを経由しない ContentDialog が開いている場合も、キャンセル扱いにして操作を続けられるようにする
			Log.Warning(ex, "ダイアログを表示できませんでした: {DialogType}", dialog.GetType().Name);
			return ContentDialogResult.None;
		} finally {
			if (xamlRoot != null) {
				_openXamlRoots.Remove(xamlRoot);
			}
		}
	}
}