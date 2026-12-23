using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using MediaDeck.Composition.Constants;
using MediaDeck.Services;
using MediaDeck.Views.Preferences;
using MediaDeck.Views.Tools;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Graphics;

namespace MediaDeck.Diagnostics;

/// <summary>
/// 一時的な計測コード（#385）。サブウィンドウの開閉を繰り返し、閉じたウィンドウが解放されるかを記録します。
/// </summary>
public static partial class WindowLeakProbe {
	private static readonly List<System.WeakReference> _windows = [];
	private static readonly List<System.WeakReference> _contents = [];
	private static readonly List<System.WeakReference> _viewModels = [];
	private static readonly List<string> _errors = [];

	/// <summary>
	/// 環境変数で指定されているときだけ計測を始めます。
	/// </summary>
	public static async void StartIfRequested(WindowService windowService, WindowManager windowManager) {
		var variant = Environment.GetEnvironmentVariable("MEDIADECK_LEAK_PROBE");
		if (string.IsNullOrEmpty(variant)) {
			return;
		}
		var path = Path.Combine(FilePathConstants.BaseDirectory, "leak-probe.log");
		try {
			await Task.Delay(3000);
			windowService.CloseAllSubWindows();
			await Task.Delay(1000);
			var parent = windowManager.Windows[0].Window;
			for (var i = 0; i <= 30; i++) {
				if (i is 5 or 10 or 20 or 30) {
					await CollectAsync();
					File.AppendAllText(path, Describe(variant, i) + Environment.NewLine);
				}
				Open(variant, windowService, parent);
				await Task.Delay(500);
				Close(variant, windowService);
				await Task.Delay(200);
			}
		} catch (Exception ex) {
			File.AppendAllText(path, $"{variant} FAILED {ex}{Environment.NewLine}");
		}
		foreach (var error in _errors.Distinct()) {
			File.AppendAllText(path, $"{variant} ERROR {error}{Environment.NewLine}");
		}
		using var current = Process.GetCurrentProcess();
		current.Kill();
	}

	private static Window? _bare;

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Open(string variant, WindowService windowService, Window parent) {
		Window window;
		if (variant.StartsWith("bare", StringComparison.Ordinal)) {
			window = new Window { Content = new Grid { Children = { new TextBlock { Text = "probe" } } } };
			if (variant.Contains("+closed")) {
				var captured = window;
				window.Closed += (_, _) => GC.KeepAlive(captured);
			}
			if (variant.Contains("+loaded")) {
				var captured = window;
				((Grid)window.Content).Loaded += (_, _) => GC.KeepAlive(captured);
			}
			if (variant.Contains("+activated")) {
				var captured = window;
				window.Activated += (_, _) => GC.KeepAlive(captured);
			}
			if (variant.Contains("+backdrop")) {
				window.SystemBackdrop = new MicaBackdrop();
			}
			if (variant.Contains("+titlebar")) {
				window.ExtendsContentIntoTitleBar = true;
			}
			_bare = window;
			window.Activate();
		} else if (variant.StartsWith("config", StringComparison.Ordinal)) {
			windowService.ActivateCentered<ConfigWindow>(parent);
			var config = windowService.GetOpenSubWindow<ConfigWindow>()!;
			_viewModels.Add(new System.WeakReference(config.ViewModel));
			window = config;
		} else {
			windowService.ActivateCentered<StatisticsWindow>(parent);
			var statistics = windowService.GetOpenSubWindow<StatisticsWindow>()!;
			_viewModels.Add(new System.WeakReference(statistics.ViewModel));
			// 端の三角が揺れる（スクロールできる）大きさにする
			statistics.AppWindow.Resize(new SizeInt32(600, 400));
			window = statistics;
		}
		_windows.Add(new System.WeakReference(window));
		_contents.Add(new System.WeakReference(window.Content));
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Close(string variant, WindowService windowService) {
		var window = _bare ?? (Window?)windowService.GetOpenSubWindow<StatisticsWindow>() ?? windowService.GetOpenSubWindow<ConfigWindow>()!;
		_bare = null;
		if (variant.Contains("+unhook")) {
			Try("unhook", () => UnhookBindings(window));
		}
		if (variant.Contains("+nullcontent")) {
			window.Closed += static (sender, _) => {
				var closed = (Window)sender;
				Try("content", () => closed.Content = null);
				Try("backdrop", () => closed.SystemBackdrop = null);
			};
		}
		window.Close();
	}

	/// <summary>
	/// 自動生成された x:Bind のコードが Activated に登録したハンドラーを外します。
	/// </summary>
	private static void UnhookBindings(Window window) {
		var field = window.GetType().GetField("Bindings", BindingFlags.Instance | BindingFlags.NonPublic) ?? throw new InvalidOperationException("Bindings field not found");
		var bindings = field.GetValue(window) ?? throw new InvalidOperationException("Bindings is null");
		var method = bindings.GetType().GetMethod("Activated", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic) ?? throw new InvalidOperationException("Activated not found: " + bindings.GetType());
		var handler = method.CreateDelegate<Windows.Foundation.TypedEventHandler<object, WindowActivatedEventArgs>>(bindings);
		window.Activated -= handler;
		bindings.GetType().GetMethod("StopTracking")?.Invoke(bindings, null);
	}

	private static void Try(string name, Action action) {
		try {
			action();
		} catch (Exception ex) {
			_errors.Add($"{name}: {ex.GetType().Name} {ex.Message}");
		}
	}

	private static async Task CollectAsync() {
		for (var i = 0; i < 6; i++) {
			GC.Collect();
			GC.WaitForPendingFinalizers();
			await Task.Delay(250);
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static string Describe(string variant, int count) {
		using var process = Process.GetCurrentProcess();
		return FormattableString.Invariant($"{variant,-34} n={count,2} aliveWindow={_windows.Count(x => x.IsAlive),2} aliveContent={_contents.Count(x => x.IsAlive),2} aliveVM={_viewModels.Count(x => x.IsAlive),2} private={process.PrivateMemorySize64 / 1048576.0,7:F1}MB handles={process.HandleCount,5} gdi={GetGuiResources(process.Handle, 0),4} user={GetGuiResources(process.Handle, 1),4} managed={GC.GetTotalMemory(false) / 1048576.0,6:F1}MB");
	}

	[LibraryImport("user32.dll")]
	private static partial uint GetGuiResources(nint process, uint flags);
}