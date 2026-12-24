using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Core.Stores.State;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// ウィンドウの大きさを設定するヘルパークラス。
/// 最小サイズを設定しないと、ウィンドウを極端に小さくしたときにレイアウトが崩れて操作できなくなるため、
/// 初期サイズと合わせて最小サイズを設定する。
/// 大きさは XAML と同じく拡大率 100% を基準に指定し、表示先のディスプレイの拡大率に合わせて物理ピクセルに変換する。
/// </summary>
public static class WindowSizeHelper {
	/// <summary>
	/// サブウィンドウの最小の幅（拡大率 100% 基準）。
	/// </summary>
	public const int DefaultMinimumWidth = 480;

	/// <summary>
	/// サブウィンドウの最小の高さ（拡大率 100% 基準）。
	/// </summary>
	public const int DefaultMinimumHeight = 360;

	/// <summary>
	/// ウィンドウの初期サイズを設定し、最小サイズを既定値（初期サイズより大きい場合は初期サイズ）に設定します。
	/// 前回閉じたときの大きさが保存されている場合はその大きさにし、以降は大きさが変わるたびにウィンドウの種類ごとに保存します。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="width">初期の幅（拡大率 100% 基準）</param>
	/// <param name="height">初期の高さ（拡大率 100% 基準）</param>
	public static void SetInitialSize(Window window, int width, int height) {
		var appWindow = window.AppWindow;
		var initialSize = DisplayScaleHelper.ToPhysicalSize(width, height, DisplayScaleHelper.GetDisplayArea(appWindow));
		appWindow.Resize(initialSize);
		SetMinimumSize(window, Math.Min(DefaultMinimumWidth, width), Math.Min(DefaultMinimumHeight, height));

		// サブウィンドウは親ウィンドウの中央に開くため、大きさだけを復元する
		var placement = Ioc.Default.GetRequiredService<IStateStore>().RootState.AppState.GetOrCreateSubWindowPlacement(window.GetType().Name);
		if (placement.CanRestoreSubWindowSize(initialSize.Width, initialSize.Height)) {
			WindowPlacementHelper.RestoreSize(window, placement);
		}
		WindowPlacementHelper.Track(window, placement);
	}

	/// <summary>
	/// ウィンドウの最小サイズを設定します。サイズを変更できるウィンドウ以外では何もしません。
	/// 拡大率の違うディスプレイへ移動したときや拡大率が変わったときは、最小サイズを計算し直します。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="minimumWidth">最小の幅（拡大率 100% 基準）</param>
	/// <param name="minimumHeight">最小の高さ（拡大率 100% 基準）</param>
	public static void SetMinimumSize(Window window, int minimumWidth, int minimumHeight) {
		var appWindow = window.AppWindow;

		void Apply() {
			// 全画面表示中は最小サイズを設定できないため、通常表示に戻ったときに反映する
			if (appWindow.Presenter is not OverlappedPresenter presenter) {
				return;
			}
			var size = DisplayScaleHelper.ToPhysicalSize(minimumWidth, minimumHeight, DisplayScaleHelper.GetDisplayArea(appWindow));
			if (presenter.PreferredMinimumWidth == size.Width && presenter.PreferredMinimumHeight == size.Height) {
				return;
			}
			presenter.PreferredMinimumWidth = size.Width;
			presenter.PreferredMinimumHeight = size.Height;
		}

		void OnChanged(AppWindow sender, AppWindowChangedEventArgs args) {
			if (args.DidPositionChange || args.DidSizeChange || args.DidPresenterChange) {
				Apply();
			}
		}

		Apply();
		appWindow.Changed += OnChanged;
		window.Closed += (_, _) => appWindow.Changed -= OnChanged;
	}
}