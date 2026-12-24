using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Stores.State.Model;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Foundation;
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
		if (DisplayArea.GetFromRect(titleBarRect, DisplayAreaFallback.None) is not null) {
			// 保存時の拡大率はウィンドウの大部分があるディスプレイのものなので、復元先も同じ基準で選ぶ
			var displayArea = DisplayArea.GetFromRect(new RectInt32(placement.X, placement.Y, placement.Width, placement.Height), DisplayAreaFallback.Nearest);
			var size = GetSizeFor(placement, displayArea);
			var bounds = new RectInt32(placement.X, placement.Y, size.Width, size.Height);
			// 拡大率が変わって大きくなった場合だけ、画面からはみ出さない位置にずらす（それ以外は保存した位置をそのまま使う）
			var isEnlarged = size.Width > placement.Width || size.Height > placement.Height;
			DisplayScaleHelper.MoveAndResize(appWindow, isEnlarged ? DisplayScaleHelper.ClampToWorkArea(bounds, displayArea) : bounds);
		} else {
			RestoreSize(window, placement);
		}

		if (placement.IsMaximized && appWindow.Presenter is OverlappedPresenter { IsMaximizable: true } presenter) {
			presenter.Maximize();
		}
	}

	/// <summary>
	/// 保存されている大きさだけをウィンドウに復元します（位置と最大化状態は復元しません）。
	/// 保存時と拡大率が違う場合は同じ大きさに見えるように換算し、画面より大きい場合は、ウィンドウがある画面の作業領域に収まる大きさにします。
	/// </summary>
	/// <param name="window">対象のウィンドウ</param>
	/// <param name="placement">保存されている状態</param>
	public static void RestoreSize(Window window, WindowPlacementStateModel placement) {
		if (!placement.HasSize) {
			return;
		}

		window.AppWindow.Resize(GetSizeFor(placement, DisplayScaleHelper.GetDisplayArea(window.AppWindow)));
	}

	/// <summary>
	/// 元のウィンドウと同じ大きさで、ポインターの位置に新しいウィンドウを開くための配置を作ります。元のウィンドウが最大化されている場合は、最大化する前の大きさにします。
	/// タイトルバーがタスクバーなどに隠れて動かせなくならないよう、縦方向だけは作業領域に収めます。
	/// </summary>
	/// <param name="sourceWindow">大きさの基準にするウィンドウ</param>
	/// <param name="sourcePlacement">大きさの基準にするウィンドウの保存されている状態</param>
	/// <param name="pointer">画面上のポインターの位置（物理ピクセル）</param>
	/// <param name="pointerOffset">新しいウィンドウの左上からポインターまでの距離（DIP）</param>
	/// <returns>新しいウィンドウの配置</returns>
	public static WindowPlacementStateModel CreateAtPointer(Window sourceWindow, WindowPlacementStateModel sourcePlacement, PointInt32 pointer, Point pointerOffset) {
		var displayArea = DisplayArea.GetFromPoint(pointer, DisplayAreaFallback.Nearest);
		var scale = DisplayScaleHelper.GetScale(displayArea);
		var size = sourcePlacement.HasSize ? new SizeInt32(sourcePlacement.Width, sourcePlacement.Height) : sourceWindow.AppWindow.Size;
		var top = pointer.Y - (int)Math.Round(pointerOffset.Y * scale);
		return new WindowPlacementStateModel {
			X = pointer.X - (int)Math.Round(pointerOffset.X * scale),
			Y = WindowSizeCalculator.ClampPosition(top, WindowSizeCalculator.ToPhysical(TitleBarHeight, scale), displayArea.WorkArea.Y, displayArea.WorkArea.Height),
			Width = size.Width,
			Height = size.Height,
			Scale = sourcePlacement.HasSize ? sourcePlacement.Scale : DisplayScaleHelper.GetScale(DisplayScaleHelper.GetDisplayArea(sourceWindow.AppWindow))
		};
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
				placement.Scale = DisplayScaleHelper.GetScale(DisplayScaleHelper.GetDisplayArea(appWindow));
				placement.IsMaximized = false;
				break;
			case OverlappedPresenterState.Maximized:
				// 最大化中の位置と大きさは画面全体になるため保存せず、元に戻したときの大きさを残す
				placement.IsMaximized = true;
				break;
		}
	}

	/// <summary>
	/// 保存されている大きさを、復元先の画面の拡大率に換算し、作業領域に収まる大きさにします。
	/// 拡大率が保存されていない場合は換算せず、保存されている大きさをそのまま使います。
	/// </summary>
	/// <param name="placement">保存されている状態</param>
	/// <param name="displayArea">復元先の画面</param>
	/// <returns>復元する大きさ（物理ピクセル）</returns>
	private static SizeInt32 GetSizeFor(WindowPlacementStateModel placement, DisplayArea displayArea) {
		var scale = DisplayScaleHelper.GetScale(displayArea);
		var savedScale = placement.HasScale ? placement.Scale : scale;
		return DisplayScaleHelper.FitToWorkArea(
			WindowSizeCalculator.ConvertScale(placement.Width, savedScale, scale),
			WindowSizeCalculator.ConvertScale(placement.Height, savedScale, scale),
			displayArea);
	}
}