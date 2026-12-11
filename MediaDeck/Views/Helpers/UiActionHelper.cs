using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using Serilog;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// async void のイベントハンドラーから呼ぶ UI 操作を、例外でアプリを終了させずに実行するためのヘルパークラス。
/// WinUI では async void の中で漏れた例外がプロセスを終了させるため、ここで捕捉してログ出力と利用者への通知を行う。
/// </summary>
public static class UiActionHelper {
	/// <summary>
	/// 指定された UI 操作を実行し、失敗した場合はログ出力と利用者への通知を行います。例外は送出しません。
	/// </summary>
	/// <param name="action">実行する操作。</param>
	/// <param name="operationName">ログに記録する操作名。</param>
	/// <returns>操作が例外なく完了した場合は <c>true</c>。</returns>
	public static async Task<bool> RunSafelyAsync(Func<Task> action, string operationName) {
		try {
			await action();
			return true;
		} catch (OperationCanceledException ex) {
			Log.Debug(ex, "UI 操作がキャンセルされました: {Operation}", operationName);
			return false;
		} catch (Exception ex) {
			Log.Error(ex, "UI 操作に失敗しました: {Operation}", operationName);
			Notify(stringProvider => AppNotification.Error(
				stringProvider.GetString("UiAction_Error_Message"),
				stringProvider.GetString("UiAction_Error_Title")));
			return false;
		}
	}

	/// <summary>
	/// 通知を送信します。通知自体の失敗はログ出力のみとします。
	/// </summary>
	/// <param name="createNotification">文字列プロバイダーから通知を生成する関数。</param>
	internal static void Notify(Func<IStringProvider, AppNotification> createNotification) {
		try {
			var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
			Ioc.Default.GetRequiredService<IAppNotificationService>().Notify(createNotification(stringProvider));
		} catch (Exception ex) {
			Log.Error(ex, "エラーの通知に失敗しました。");
		}
	}
}