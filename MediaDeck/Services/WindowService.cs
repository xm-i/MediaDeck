using System.Collections.Generic;
using System.Runtime.InteropServices;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Views.Helpers;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using WinRT.Interop;

namespace MediaDeck.Services;

/// <summary>
/// ウィンドウ操作およびサブウィンドウのライフサイクル管理を提供するサービス実装クラス。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IWindowService))]
[Inject(InjectServiceLifetime.Singleton)]
public partial class WindowService(WindowManager windowManager, IServiceProvider serviceProvider, ILogger<WindowService> logger) : ServiceBase, IWindowService {
	private readonly WindowManager _windowManager = windowManager;
	private readonly IServiceProvider _serviceProvider = serviceProvider;
	private readonly ILogger<WindowService> _logger = logger;

	private readonly Dictionary<Type, Window> _openWindows = [];
	private readonly Dictionary<Window, HashSet<Window>> _parentToChildren = [];
	private readonly Dictionary<Window, Window> _childToParent = [];
	private readonly HashSet<Window> _trackedParents = [];

	/// <inheritdoc />
	public void ActivateCenteredOnMainWindow(Window window, Window parentWindow) {
		this.RegisterAndShowSubWindow(window.GetType(), window, parentWindow);
	}

	/// <inheritdoc />
	public bool ActivateCentered<TWindow>(UIElement contextElement, Action<TWindow>? configure = null) where TWindow : Window {
		var parent = this._windowManager.GetWindowFromElement(contextElement);
		if (parent == null) {
			return false;
		}
		return this.ActivateCentered<TWindow>(parent, configure);
	}

	/// <inheritdoc />
	public bool ActivateCentered<TWindow>(Window? parentWindow, Action<TWindow>? configure = null) where TWindow : Window {
		if (parentWindow == null) {
			var windows = this._windowManager.Windows;
			if (windows.Count > 0) {
				parentWindow = windows[0].Window;
			}
		}

		var windowType = typeof(TWindow);
		if (this._openWindows.TryGetValue(windowType, out var existingWindow) && existingWindow is TWindow typedExisting) {
			// 既に開いている場合はパラメータを更新し、必要に応じてオーナーを更新して最前面化
			configure?.Invoke(typedExisting);

			if (parentWindow != null) {
				this.SetOwner(typedExisting, parentWindow);
				this.TrackParentChild(parentWindow, typedExisting);
			}

			RestoreAndActivate(typedExisting);
			return true;
		}

		var newWindow = this.CreateScopedWindow<TWindow>();
		configure?.Invoke(newWindow);
		this.RegisterAndShowSubWindow(windowType, newWindow, parentWindow);
		return true;
	}

	/// <inheritdoc />
	public TWindow? GetOpenSubWindow<TWindow>() where TWindow : Window {
		return this._openWindows.TryGetValue(typeof(TWindow), out var window) && window is TWindow typedWindow
			? typedWindow
			: null;
	}

	/// <inheritdoc />
	public void CloseAllSubWindows() {
		foreach (var window in this._openWindows.Values.ToList()) {
			window.Close();
		}
	}

	/// <summary>
	/// サブウィンドウを専用の DI スコープから生成し、閉じたあとにスコープごと解放します。
	/// ルートの DI コンテナーから直接生成すると、破棄済みの ViewModel がアプリの終了まで参照され続け、開くたびにメモリが増えるため。
	/// </summary>
	/// <typeparam name="TWindow">生成するウィンドウの型。</typeparam>
	/// <returns>生成したウィンドウ。</returns>
	private TWindow CreateScopedWindow<TWindow>() where TWindow : Window {
		var scope = this._serviceProvider.CreateScope();
		try {
			var window = scope.ServiceProvider.GetRequiredService<TWindow>();
			WindowCloseHelper.RunOnClosed(window, () => DisposeScopeAfterClosed(window, scope));
			return window;
		} catch {
			scope.Dispose();
			throw;
		}
	}

	/// <summary>
	/// ウィンドウ自身の終了処理（<see cref="WindowCloseHelper"/> による保存と解放）が済んでから、DI スコープを解放します。
	/// </summary>
	/// <param name="window">閉じられたウィンドウ。</param>
	/// <param name="scope">ウィンドウの DI スコープ。</param>
	private static void DisposeScopeAfterClosed(Window window, IServiceScope scope) {
		// ウィンドウ側の終了処理も同じ優先度で先に予約されているため、それより後に実行される
		var dispatcherQueue = window.DispatcherQueue;
		if (dispatcherQueue is null || !dispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, scope.Dispose)) {
			scope.Dispose();
		}
	}

	/// <summary>
	/// 新規サブウィンドウを登録し、オーナー設定・中央配置を行って表示します。
	/// </summary>
	private void RegisterAndShowSubWindow(Type windowType, Window childWindow, Window? parentWindow) {
		this._openWindows[windowType] = childWindow;

		WindowCloseHelper.RunOnClosed(childWindow, () => this.OnSubWindowClosed(windowType, childWindow));

		HideFromTaskbar(childWindow);

		if (parentWindow != null) {
			this.SetOwner(childWindow, parentWindow);
			this.TrackParentChild(parentWindow, childWindow);
			this.CenterWindowOnMainWindow(parentWindow, childWindow);
		}

		childWindow.Activate();
	}

	/// <summary>
	/// 親ウィンドウと子ウィンドウのリレーションを追跡し、親が閉じられた際の連動クローズを設定します。
	/// </summary>
	private void TrackParentChild(Window parentWindow, Window childWindow) {
		// 既に別の親に紐付いていた場合は旧親から削除
		if (this._childToParent.TryGetValue(childWindow, out var oldParent) && oldParent != parentWindow) {
			if (this._parentToChildren.TryGetValue(oldParent, out var oldChildren)) {
				oldChildren.Remove(childWindow);
			}
		}

		this._childToParent[childWindow] = parentWindow;

		if (!this._parentToChildren.TryGetValue(parentWindow, out var children)) {
			children = [];
			this._parentToChildren[parentWindow] = children;
		}
		children.Add(childWindow);

		if (this._trackedParents.Add(parentWindow)) {
			WindowCloseHelper.RunOnClosed(parentWindow, () => this.OnParentWindowClosed(parentWindow));
		}
	}

	/// <summary>
	/// 親ウィンドウが閉じられた際に、紐づくサブウィンドウを連動して閉じます。
	/// </summary>
	private void OnParentWindowClosed(Window parentWindow) {
		this._trackedParents.Remove(parentWindow);

		if (this._parentToChildren.Remove(parentWindow, out var children)) {
			foreach (var child in children.ToList()) {
				this._childToParent.Remove(child);
				child.Close();
			}
		}
	}

	/// <summary>
	/// サブウィンドウが閉じられた際に管理ディクショナリから除外し、閉じたあとにウィンドウの資源が残らないようにします。
	/// </summary>
	private void OnSubWindowClosed(Type windowType, Window childWindow) {
		this._openWindows.Remove(windowType);

		if (this._childToParent.Remove(childWindow, out var parent)) {
			if (this._parentToChildren.TryGetValue(parent, out var children)) {
				children.Remove(childWindow);
			}
		}

		WindowCloseHelper.ResetTitleBar(childWindow);
		if (!WindowCloseHelper.TryDetachGeneratedBindings(childWindow)) {
			this._logger.LogWarning("x:Bind の自動生成コードの登録を外せないため、閉じたウィンドウがメモリに残ります。WindowType={WindowType}", windowType);
		}
	}

	/// <summary>
	/// 子ウィンドウのオーナーとして親ウィンドウのハンドルを設定します。
	/// </summary>
	private void SetOwner(Window childWindow, Window parentWindow) {
		var childHwnd = WindowNative.GetWindowHandle(childWindow);
		var parentHwnd = WindowNative.GetWindowHandle(parentWindow);

		if (childHwnd != nint.Zero && parentHwnd != nint.Zero) {
			NativeMethods.SetWindowLongPtr(childHwnd, NativeMethods.GWLP_HWNDPARENT, parentHwnd);
		}
	}

	/// <summary>
	/// ウィンドウを親ウィンドウの中央に配置します。画面からはみ出す場合は、収まる位置と大きさにします。
	/// </summary>
	private void CenterWindowOnMainWindow(Window mainWindow, Window childWindow) {
		var mainAppWindow = GetAppWindow(mainWindow);
		var childAppWindow = GetAppWindow(childWindow);

		if (mainAppWindow is null || childAppWindow is null) {
			return;
		}

		// 親が拡大率の違うディスプレイにある場合は、移した先でも同じ大きさに見えるように換算する
		var displayArea = DisplayScaleHelper.GetDisplayArea(mainAppWindow);
		var childScale = DisplayScaleHelper.GetScale(DisplayScaleHelper.GetDisplayArea(childAppWindow));
		var scale = DisplayScaleHelper.GetScale(displayArea);
		var size = DisplayScaleHelper.FitToWorkArea(
			WindowSizeCalculator.ConvertScale(childAppWindow.Size.Width, childScale, scale),
			WindowSizeCalculator.ConvertScale(childAppWindow.Size.Height, childScale, scale),
			displayArea);
		var mainBounds = new RectInt32(mainAppWindow.Position.X, mainAppWindow.Position.Y, mainAppWindow.Size.Width, mainAppWindow.Size.Height);
		DisplayScaleHelper.PlaceAtCenter(childAppWindow, size, mainBounds, displayArea);
	}

	/// <summary>
	/// ウィンドウをタスクバーおよび Alt+Tab スイッチャーから非表示にします。
	/// </summary>
	private static void HideFromTaskbar(Window window) {
		var appWindow = GetAppWindow(window);
		appWindow?.IsShownInSwitchers = false;
	}

	/// <summary>
	/// 最小化されているウィンドウを復元し、フォアグラウンドに最前面化・アクティブ化します。
	/// </summary>
	private static void RestoreAndActivate(Window window) {
		var appWindow = GetAppWindow(window);
		if (appWindow?.Presenter is OverlappedPresenter presenter) {
			if (presenter.State == OverlappedPresenterState.Minimized) {
				presenter.Restore();
			}
		}

		var hWnd = WindowNative.GetWindowHandle(window);
		if (hWnd != nint.Zero) {
			NativeMethods.SetForegroundWindow(hWnd);
		}

		window.Activate();
	}

	/// <summary>
	/// <see cref="Window"/> から <see cref="AppWindow"/> を取得します。
	/// </summary>
	/// <param name="window">対象のウィンドウ。</param>
	/// <returns>対応する <see cref="AppWindow"/>。取得できない場合は null。</returns>
	private static AppWindow? GetAppWindow(Window window) {
		var hWnd = WindowNative.GetWindowHandle(window);
		var windowId = Win32Interop.GetWindowIdFromWindow(hWnd);
		return AppWindow.GetFromWindowId(windowId);
	}

	protected override void Dispose(bool disposing) {
		if (disposing) {
			this.CloseAllSubWindows();
			this._openWindows.Clear();
			this._parentToChildren.Clear();
			this._childToParent.Clear();
			this._trackedParents.Clear();
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// Win32 ウィンドウ操作用の P/Invoke 定義を提供します。
	/// </summary>
	private static partial class NativeMethods {
		// LibraryImport は A/W サフィックスを自動補完しないため、Unicode 版の実際のエクスポート名を明示する
		/// <summary>
		/// 64 ビットプロセス向けに指定されたウィンドウの属性値を変更します。
		/// </summary>
		[LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW", SetLastError = true)]
		private static partial nint SetWindowLongPtr64(nint hWnd, int nIndex, nint dwNewLong);

		/// <summary>
		/// 32 ビットプロセス向けに指定されたウィンドウの属性値を変更します。
		/// </summary>
		[LibraryImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
		private static partial int SetWindowLong32(nint hWnd, int nIndex, int dwNewLong);

		public static nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong) {
			return IntPtr.Size == 8
				? SetWindowLongPtr64(hWnd, nIndex, dwNewLong)
				: SetWindowLong32(hWnd, nIndex, (int)dwNewLong);
		}

		/// <summary>
		/// 指定されたウィンドウをフォアグラウンドに表示します。
		/// </summary>
		[LibraryImport("user32.dll")]
		[return: MarshalAs(UnmanagedType.Bool)]
		public static partial bool SetForegroundWindow(nint hWnd);

		public const int GWLP_HWNDPARENT = -8;
	}
}