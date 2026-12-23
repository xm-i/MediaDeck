using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Constants;
using MediaDeck.Services;
using Microsoft.UI.Xaml;

namespace MediaDeck.Diagnostics;

/// <summary>
/// 一時的な確認コード（#385）。サブウィンドウを開いたままメインウィンドウを閉じたときに、例外なく閉じられるかを記録します。
/// </summary>
public static partial class OwnerCloseProbe {
	private static readonly string[] _names = ["StatisticsWindow", "ConfigWindow", "SortManagerWindow", "GroupManagerWindow", "FilterManagerWindow", "TagManagerWindow", "FolderManagerWindow", "AboutWindow", "FeedbackWindow", "LicenseWindow", "LogConsoleWindow", "DuplicateDetectorWindow", "MaintenanceWindow", "WebViewerWindow", "ThumbnailPickerWindow", "BulkThumbnailRegenerationWindow"];

	/// <summary>
	/// 環境変数で指定されているときだけ確認を始めます。
	/// </summary>
	public static async void StartIfRequested() {
		var variant = Environment.GetEnvironmentVariable("MEDIADECK_OWNER_PROBE");
		if (string.IsNullOrEmpty(variant)) {
			return;
		}
		var path = Path.Combine(FilePathConstants.BaseDirectory, "owner-probe.log");
		void Log(string text) {
			File.AppendAllText(path, $"{DateTime.Now:HH:mm:ss.fff} {variant} {text}{Environment.NewLine}");
		}
		try {
			await Task.Delay(4000);
			var manager = Ioc.Default.GetRequiredService<WindowManager>();
			var service = Ioc.Default.GetRequiredService<WindowService>();
			if (variant == "second") {
				manager.CreateAndShowWindow();
				await Task.Delay(3000);
			}
			var owner = manager.Windows[^1];
			var window = owner.Window!;
			var opened = 0;
			var closed = 0;
			foreach (var name in _names) {
				var type = typeof(OwnerCloseProbe).Assembly.GetTypes().Single(x => x.Name == name);
				var open = typeof(WindowService).GetMethods().Single(x => x.Name == nameof(WindowService.ActivateCentered) && x.GetParameters()[0].ParameterType == typeof(Window));
				open.MakeGenericMethod(type).Invoke(service, [window, null]);
				var child = (Window)typeof(WindowService).GetMethod(nameof(WindowService.GetOpenSubWindow))!.MakeGenericMethod(type).Invoke(service, null)!;
				opened++;
				child.Closed += (_, _) => Log($"closed {name} {++closed}/{opened}");
				await Task.Delay(300);
			}
			await Task.Delay(1500);
			Log($"opened {opened} windows={manager.WindowCount}");
			if (variant == "second") {
				manager.CloseWindow(owner);
				await Task.Delay(3000);
				Log($"after close: closed {closed}/{opened} windows={manager.WindowCount}");
				window = manager.Windows[0].Window!;
				// 残ったメインウィンドウでサブウィンドウを開き直せることも確かめる
				service.ActivateCentered<Views.Tools.StatisticsWindow>(window);
				await Task.Delay(1000);
				Log($"reopened {service.GetOpenSubWindow<Views.Tools.StatisticsWindow>() is not null}");
			}
			Log("closing main");
			PostMessage(WinRT.Interop.WindowNative.GetWindowHandle(window), 0x0010, 0, 0);
		} catch (Exception ex) {
			Log($"FAILED {ex}");
		}
	}

	[LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);
}