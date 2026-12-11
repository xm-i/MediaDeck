using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using Serilog;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// ファイルの実行（ダブルクリックや「開く」）を、例外でアプリを終了させずに行うためのヘルパークラス。
/// async void のイベントハンドラーから呼ばれる処理で例外が漏れると、アプリ全体が終了するため、
/// ここで捕捉してログ出力と利用者への通知を行う。
/// </summary>
public static class FileExecutionHelper {
	/// <summary>
	/// 指定された実行処理を行い、失敗した場合は利用者に通知します。例外は送出しません。
	/// </summary>
	/// <param name="execute">実行処理。</param>
	/// <returns>非同期タスク。</returns>
	public static async Task ExecuteSafelyAsync(Func<Task> execute) {
		try {
			await execute();
		} catch (FileNotFoundException ex) {
			Log.Warning(ex, "実行対象のファイルが見つかりません: {FilePath}", ex.FileName);
			Notify(stringProvider => AppNotification.Warning(
				stringProvider.GetString("Viewer_ExecuteError_FileNotFound", ex.FileName ?? string.Empty),
				stringProvider.GetString("Viewer_ExecuteError_Title")));
		} catch (Exception ex) {
			Log.Error(ex, "ファイルの実行に失敗しました。");
			Notify(stringProvider => AppNotification.Error(
				stringProvider.GetString("Viewer_ExecuteError_Failed"),
				stringProvider.GetString("Viewer_ExecuteError_Title")));
		}
	}

	/// <summary>
	/// 通知を送信します。通知自体の失敗はログ出力のみとします。
	/// </summary>
	/// <param name="createNotification">文字列プロバイダーから通知を生成する関数。</param>
	private static void Notify(Func<IStringProvider, AppNotification> createNotification) {
		try {
			var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
			Ioc.Default.GetRequiredService<IAppNotificationService>().Notify(createNotification(stringProvider));
		} catch (Exception ex) {
			Log.Error(ex, "ファイル実行エラーの通知に失敗しました。");
		}
	}
}