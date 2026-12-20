using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Core.Stores.State;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// ウィンドウの大きさを設定するヘルパークラス。
/// 最小サイズを設定しないと、ウィンドウを極端に小さくしたときにレイアウトが崩れて操作できなくなるため、
/// 初期サイズと合わせて最小サイズを設定する。
/// </summary>
public static class WindowSizeHelper {
	/// <summary>
	/// サブウィンドウの最小の幅（ピクセル）。
	/// </summary>
	public const int DefaultMinimumWidth = 480;

	/// <summary>
	/// サブウィンドウの最小の高さ（ピクセル）。
	/// </summary>
	public const int DefaultMinimumHeight = 360;

	/// <summary>
	/// ウィンドウの初期サイズを設定し、最小サイズを既定値（初期サイズより大きい場合は初期サイズ）に設定します。
	/// 前回閉じたときの大きさが保存されている場合はその大きさにし、以降は大きさが変わるたびにウィンドウの種類ごとに保存します。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="width">初期の幅（ピクセル）</param>
	/// <param name="height">初期の高さ（ピクセル）</param>
	public static void SetInitialSize(Window window, int width, int height) {
		window.AppWindow.Resize(new(width, height));
		SetMinimumSize(window, Math.Min(DefaultMinimumWidth, width), Math.Min(DefaultMinimumHeight, height));

		// サブウィンドウは親ウィンドウの中央に開くため、大きさだけを復元する
		var placement = Ioc.Default.GetRequiredService<IStateStore>().RootState.AppState.GetOrCreateSubWindowPlacement(window.GetType().Name);
		WindowPlacementHelper.RestoreSize(window, placement);
		WindowPlacementHelper.Track(window, placement);
	}

	/// <summary>
	/// ウィンドウの最小サイズを設定します。サイズを変更できるウィンドウ以外では何もしません。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="minimumWidth">最小の幅（ピクセル）</param>
	/// <param name="minimumHeight">最小の高さ（ピクセル）</param>
	public static void SetMinimumSize(Window window, int minimumWidth, int minimumHeight) {
		if (window.AppWindow.Presenter is OverlappedPresenter presenter) {
			presenter.PreferredMinimumWidth = minimumWidth;
			presenter.PreferredMinimumHeight = minimumHeight;
		}
	}
}