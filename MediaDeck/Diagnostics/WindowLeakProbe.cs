using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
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
	public static bool StartIfRequested(WindowService windowService) {
		var variant = Environment.GetEnvironmentVariable("MEDIADECK_LEAK_PROBE");
		if (string.IsNullOrEmpty(variant)) {
			return false;
		}
		Run(windowService, variant);
		return true;
	}

	private static async void Run(WindowService windowService, string variant) {
		var path = Path.Combine(FilePathConstants.BaseDirectory, "leak-probe.log");
		try {
			await Task.Delay(3000);
			var count = variant.EndsWith("+x100", StringComparison.Ordinal) ? 100 : variant.EndsWith("+x60", StringComparison.Ordinal) ? 60 : 30;
			for (var i = 0; i <= count; i++) {
				if (i is 5 or 10 or 20 or 30 or 60 or 100) {
					await CollectAsync();
					File.AppendAllText(path, Describe(variant, i) + Environment.NewLine);
				}
				Open(variant, windowService);
				await Task.Delay(500);
				if (variant.Contains("+resetwait")) {
					Current(windowService).ExtendsContentIntoTitleBar = false;
					await Task.Delay(150);
				}
				Close(variant, windowService);
				await Task.Delay(200);
			}
		} catch (Exception ex) {
			File.AppendAllText(path, $"{variant} FAILED {ex}{Environment.NewLine}");
		}
		if (_elements.Count > 0) {
			await CollectAsync();
			var alive = _elements.GroupBy(x => x.Type).Select(x => (x.Key, Alive: x.Count(y => y.Reference.IsAlive), Total: x.Count())).Where(x => x.Alive > 0).OrderByDescending(x => x.Alive).Take(25);
			File.AppendAllText(path, $"{variant} ALIVE {string.Join(", ", alive.Select(x => $"{x.Key}={x.Alive}/{x.Total}"))}{Environment.NewLine}");
		}
		foreach (var error in _errors.Distinct()) {
			File.AppendAllText(path, $"{variant} ERROR {error}{Environment.NewLine}");
		}
		using var current = Process.GetCurrentProcess();
		current.Kill();
	}

	private static Window? _current;
	private static readonly List<(string Type, System.WeakReference Reference)> _elements = [];

	private static UIElement CreateControl(string name) {
		return name switch {
			"combobox" => new ComboBox { ItemsSource = new[] { "a", "b", "c" }, SelectedIndex = 0 },
			"numberbox" => new NumberBox { Value = 1, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact },
			"textbox" => new TextBox { Text = "a" },
			"toggle" => new ToggleSwitch(),
			"button" => new Button { Content = "a" },
			"tooltip" => WithToolTip(),
			"fonticon" => new FontIcon { Glyph = "\uE72C" },
			"navigation" => new NavigationView { MenuItems = { new NavigationViewItem { Content = "a" } }, Height = 60 },
			"scroll" => new ScrollViewer { Height = 40, Content = new Border { Height = 400 } },
			"scrollshadow" => WithShadow(),
			_ => throw new InvalidOperationException(name),
		};
	}

	private static Button WithToolTip() {
		var button = new Button { Content = "a" };
		ToolTipService.SetToolTip(button, "tip");
		return button;
	}

	private static ScrollViewer WithShadow() {
		var viewer = new ScrollViewer { Height = 40, Content = new Border { Height = 400 } };
		MediaDeck.Views.Helpers.ScrollEdgeShadow.SetIsEnabled(viewer, true);
		return viewer;
	}

	private static void Walk(DependencyObject element) {
		_elements.Add((element.GetType().Name, new System.WeakReference(element)));
		for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++) {
			Walk(VisualTreeHelper.GetChild(element, i));
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Open(string variant, WindowService windowService) {
		Window window;
		if (variant.StartsWith("bare", StringComparison.Ordinal)) {
			window = new Window { Content = new Grid { Children = { new TextBlock { Text = "probe" } } } };
			if (variant.Contains("+control:")) {
				var panel = new StackPanel();
				for (var i = 0; i < 10; i++) {
					panel.Children.Add(CreateControl(variant.Split("+control:")[1].Split('+')[0]));
				}
				window.Content = new Grid { Children = { panel } };
			}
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
			if (variant.Contains("+awtitlebar")) {
				window.AppWindow.TitleBar.ExtendsContentIntoTitleBar = true;
			}
			if (variant.Contains("+collapsed")) {
				window.AppWindow.TitleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Collapsed;
			}
			if (variant.Contains("+late")) {
				((Grid)window.Content).Loaded += (_, _) => Try("late", () => window.ExtendsContentIntoTitleBar = true);
			}
			window.Activate();
		} else if (variant.StartsWith("win:", StringComparison.Ordinal)) {
			var type = typeof(WindowLeakProbe).Assembly.GetTypes().Single(x => x.Name == variant.Split(':', '+')[1]);
			var open = typeof(WindowService).GetMethods().Single(x => x.Name == nameof(WindowService.ActivateCentered) && x.GetParameters()[0].ParameterType == typeof(Window));
			open.MakeGenericMethod(type).Invoke(windowService, [null, null]);
			window = (Window)typeof(WindowService).GetMethod(nameof(WindowService.GetOpenSubWindow))!.MakeGenericMethod(type).Invoke(windowService, null)!;
			if (type.GetProperty("ViewModel")?.GetValue(window) is { } viewModel) {
				_viewModels.Add(new System.WeakReference(viewModel));
			}
		} else if (variant.StartsWith("config", StringComparison.Ordinal)) {
			windowService.ActivateCentered<ConfigWindow>((Window?)null);
			var config = windowService.GetOpenSubWindow<ConfigWindow>()!;
			_viewModels.Add(new System.WeakReference(config.ViewModel));
			window = config;
		} else {
			windowService.ActivateCentered<StatisticsWindow>((Window?)null);
			var statistics = windowService.GetOpenSubWindow<StatisticsWindow>()!;
			_viewModels.Add(new System.WeakReference(statistics.ViewModel));
			// 端の三角が揺れる（スクロールできる）大きさにする
			statistics.AppWindow.Resize(new SizeInt32(600, 400));
			window = statistics;
		}
		_current = window;
		_windows.Add(new System.WeakReference(window));
		_contents.Add(new System.WeakReference(window.Content));
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static void Close(string variant, WindowService windowService) {
		var window = Current(windowService);
		_current = null;
		var appWindow = window.AppWindow;
		if (variant.Contains("+resetbefore")) {
			Try("resetbefore", () => window.ExtendsContentIntoTitleBar = false);
		}
		if (variant.EndsWith("+default", StringComparison.Ordinal)) {
			Try("default", () => appWindow.TitleBar.ResetToDefault());
		}
		if (variant.Contains("+hide")) {
			Try("hide", () => appWindow.Hide());
		}
		if (variant.Contains("+defaultclosed")) {
			window.Closed += static (sender, _) => Try("defaultclosed", () => ((Window)sender).AppWindow.TitleBar.ResetToDefault());
		}
		if (variant.Contains("+walk")) {
			Walk(window.Content);
		}
		if (variant.Contains("+wmclose")) {
			PostMessage(WinRT.Interop.WindowNative.GetWindowHandle(window), 0x0010, 0, 0);
			return;
		}
		if (variant.Contains("+resetclosed")) {
			window.Closed += static (sender, _) => Try("resetclosed", () => ((Window)sender).ExtendsContentIntoTitleBar = false);
		}
		if (variant.Contains("+nullcontent")) {
			window.Closed += static (sender, _) => {
				var closed = (Window)sender;
				Try("content", () => closed.Content = null);
				Try("backdrop", () => closed.SystemBackdrop = null);
			};
		}
		window.Close();
		if (variant.Contains("+destroy")) {
			Try("destroy", () => appWindow.Destroy());
		}
	}

	[MethodImpl(MethodImplOptions.NoInlining)]
	private static Window Current(WindowService windowService) {
		return _current!;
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

	[LibraryImport("user32.dll", EntryPoint = "PostMessageW")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static partial bool PostMessage(nint window, uint message, nint wParam, nint lParam);
}