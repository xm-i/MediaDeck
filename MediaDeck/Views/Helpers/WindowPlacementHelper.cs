using MediaDeck.Composition.Stores.State.Model;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// ウィンドウの位置と大きさを保存・復元するヘルパークラス。
/// 位置と大きさは通常表示（最大化・最小化していないとき）の値だけを保存し、最大化していたかどうかは別に保存する。
/// </summary>
public static class WindowPlacementHelper {
	/// <summary>
	/// 位置を復元するときに画面内に入っている必要がある、ウィンドウ上端からの高さ（物理ピクセル）。
	/// タイトルバーが画面外にあるとウィンドウを動かせなくなるため、この範囲がどの画面にも入らない場合は位置を復元しない。
	/// </summary>
	private const int TitleBarHeight = 32;

	/// <summary>
	/// 保存されている位置・大きさ・最大化状態をウィンドウに復元します。ウィンドウを表示する前に呼び出します。
	/// 保存された位置が接続されているどの画面にも入らない場合（モニターを外した場合など）は、大きさだけを復元します。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="placement">保存されている状態</param>
	public static void Restore(Window window, WindowPlacementStateModel placement) {
		if (!placement.HasSize) {
			return;
		}

		var appWindow = window.AppWindow;
		var titleBarRect = new RectInt32(placement.X, placement.Y, placement.Width, Math.Min(placement.Height, TitleBarHeight));
		if (DisplayArea.GetFromRect(titleBarRect, DisplayAreaFallback.None) is { } displayArea) {
			var size = FitToWorkArea(placement, displayArea);
			appWindow.MoveAndResize(new RectInt32(placement.X, placement.Y, size.Width, size.Height));
		} else {
			RestoreSize(window, placement);
		}

		if (placement.IsMaximized && appWindow.Presenter is OverlappedPresenter { IsMaximizable: true } presenter) {
			presenter.Maximize();
		}
	}

	/// <summary>
	/// 保存されている大きさだけをウィンドウに復元します（位置と最大化状態は復元しません）。
	/// 画面より大きい場合は、ウィンドウがある画面の作業領域に収まる大きさにします。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="placement">保存されている状態</param>
	public static void RestoreSize(Window window, WindowPlacementStateModel placement) {
		if (!placement.HasSize) {
			return;
		}

		var appWindow = window.AppWindow;
		var displayArea = DisplayArea.GetFromWindowId(appWindow.Id, DisplayAreaFallback.Nearest);
		appWindow.Resize(displayArea is null ? new SizeInt32(placement.Width, placement.Height) : FitToWorkArea(placement, displayArea));
	}

	/// <summary>
	/// ウィンドウの位置・大きさ・最大化状態が変わるたびに、保存先の状態を更新するようにします。ウィンドウが閉じられると更新をやめます。
	/// 最小化中は更新せず、最小化する前の状態を残します。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="placement">保存先の状態</param>
	public static void Track(Window window, WindowPlacementStateModel placement) {
		var appWindow = window.AppWindow;

		void OnChanged(AppWindow sender, AppWindowChangedEventArgs args) {
			if (args.DidSizeChange || args.DidPositionChange || args.DidPresenterChange) {
				Save(sender, placement);
			}
		}

		appWindow.Changed += OnChanged;
		window.Closed += (_, _) => appWindow.Changed -= OnChanged;
	}

	/// <summary>
	/// ウィンドウの現在の状態を保存先に書き込みます。
	/// </summary>
	/// <param name="appWindow">対象のウィンドウ</param>
	/// <param name="placement">保存先の状態</param>
	private static void Save(AppWindow appWindow, WindowPlacementStateModel placement) {
		if (appWindow.Presenter is not OverlappedPresenter presenter) {
			return;
		}

		switch (presenter.State) {
			case OverlappedPresenterState.Restored:
				var position = appWindow.Position;
				var size = appWindow.Size;
				placement.X = position.X;
				placement.Y = position.Y;
				placement.Width = size.Width;
				placement.Height = size.Height;
				placement.IsMaximized = false;
				break;
			case OverlappedPresenterState.Maximized:
				// 最大化中の位置と大きさは画面全体になるため保存せず、元に戻したときの大きさを残す
				placement.IsMaximized = true;
				break;
		}
	}

	/// <summary>
	/// 保存されている大きさを、画面の作業領域に収まる大きさにします。
	/// </summary>
	/// <param name="placement">保存されている状態</param>
	/// <param name="displayArea">対象の画面</param>
	/// <returns>作業領域に収まる大きさ</returns>
	private static SizeInt32 FitToWorkArea(WindowPlacementStateModel placement, DisplayArea displayArea) {
		var workArea = displayArea.WorkArea;
		return new SizeInt32(Math.Min(placement.Width, workArea.Width), Math.Min(placement.Height, workArea.Height));
	}
}