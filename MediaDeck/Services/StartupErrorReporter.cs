using System.IO;
using System.Runtime.InteropServices;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Database.Migrations;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Startup;
using MediaDeck.Composition.Stores;
using Microsoft.UI.Xaml;
using WinRT.Interop;

namespace MediaDeck.Services;

/// <summary>
/// 起動処理の失敗をユーザーに通知するためのヘルパーです。
/// 起動途中ではメインウィンドウや通知サービスが使えない可能性があるため、Win32 のメッセージボックスで表示します。
/// </summary>
internal static partial class StartupErrorReporter {
	/// <summary>
	/// MB_OK: OK ボタンのみを表示します。
	/// </summary>
	private const uint MessageBoxOk = 0x00000000;

	/// <summary>
	/// MB_ICONERROR: エラーアイコンを表示します。
	/// </summary>
	private const uint MessageBoxIconError = 0x00000010;

	/// <summary>
	/// MB_SETFOREGROUND: メッセージボックスを前面に表示します。
	/// </summary>
	private const uint MessageBoxSetForeground = 0x00010000;

	/// <summary>
	/// 起動失敗の内容をモーダルなメッセージボックスで表示します。表示に失敗しても例外は送出しません。
	/// </summary>
	/// <param name="exception">起動処理で発生した例外。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="owner">メッセージボックスのオーナーウィンドウ。<c>null</c> の場合はオーナーなしで表示します。</param>
	/// <param name="guidance">例外の種類から決まる文言の代わりに表示する、対処方法の案内。<c>null</c> の場合は例外の種類から決めます。</param>
	public static void Show(Exception exception, IStringProvider stringProvider, Window? owner, string? guidance = null) {
		try {
			var title = stringProvider.GetString("App_StartupError_Title");
			var message = BuildMessage(exception, stringProvider, guidance);
			var ownerHandle = owner != null ? WindowNative.GetWindowHandle(owner) : 0;
			_ = MessageBox(ownerHandle, message, title, MessageBoxOk | MessageBoxIconError | MessageBoxSetForeground);
		} catch {
			// 起動失敗の通知処理自体の失敗でさらに例外を重ねないよう握りつぶす（原因はすでにログ出力済み）
		}
	}

	/// <summary>
	/// 例外の種類に応じたユーザー向けメッセージを組み立てます。
	/// </summary>
	/// <param name="exception">起動処理で発生した例外。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="guidance">例外の種類から決まる文言の代わりに表示する案内。</param>
	/// <returns>メッセージボックスに表示する本文。</returns>
	private static string BuildMessage(Exception exception, IStringProvider stringProvider, string? guidance) {
		if (exception is BaseDirectoryUnavailableException unavailable) {
			// ログも同じ保存先に置くため、ログフォルダは案内しない
			return stringProvider.GetString("App_StartupError_BaseDirectoryUnavailable", unavailable.BaseDirectory);
		}
		var detail = guidance ?? exception switch {
			DatabaseVersionTooNewException tooNew => stringProvider.GetString("App_StartupError_DatabaseTooNew", tooNew.DatabaseVersion, tooNew.SupportedVersion),
			StoreFileUnreadableException unreadable => stringProvider.GetString("App_StartupError_StoreFileUnreadable", unreadable.FilePath),
			_ => stringProvider.GetString("App_StartupError_Message", stringProvider.GetErrorMessage(exception))
		};
		var logHint = stringProvider.GetString("App_StartupError_LogHint", Path.Combine(FilePathConstants.BaseDirectory, "log"));
		return $"{detail}\n\n{logHint}";
	}

	// LibraryImport は A/W サフィックスを自動補完しないため、Unicode 版の実際のエクスポート名を明示する
	/// <summary>
	/// Win32 のメッセージボックスを表示します。
	/// </summary>
	/// <param name="hWnd">オーナーウィンドウのハンドル。</param>
	/// <param name="text">本文。</param>
	/// <param name="caption">タイトル。</param>
	/// <param name="type">ボタン・アイコン等のフラグ。</param>
	/// <returns>押されたボタンの ID。</returns>
	[LibraryImport("user32.dll", EntryPoint = "MessageBoxW", StringMarshalling = StringMarshalling.Utf16)]
	private static partial int MessageBox(nint hWnd, string text, string caption, uint type);
}