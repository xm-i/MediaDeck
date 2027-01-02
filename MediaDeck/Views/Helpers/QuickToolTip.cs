using System.Collections.Generic;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Serilog;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// アイコンだけの部品の名称を、マウスカーソルを乗せたらすぐにツールチップで出すための添付プロパティ。
/// </summary>
/// <remarks>
/// WinUI の標準のツールチップは開くまでに待ち時間があり、その長さは変えられないため、カーソルが乗ったときに自分で開く。
/// 表示する文字は、標準と同じ <c>ToolTipService.ToolTip</c> で指定する。
/// <c>IconButtonStyle</c> などアイコンだけのボタンのスタイルで有効にしているため、スタイルを使わない部品にだけ直接付ける。
/// 自分で開くと、ファイルのカードのように外側の部品にもツールチップがあるとき、待ち時間のあとに外側のものが重なって出るため、
/// カーソルが乗っている間は外側のツールチップを見えないようにする。
/// 開くのは <c>ToolTipService</c> で部品に付けたツールチップに限る。部品に付けていないツールチップを開こうとすると、WinUI が例外を返す。
/// 表示切り替えのアイコンのように <c>FontIcon</c> に付けたツールチップは、部品ごとに最初の 1 回だけ、同じ例外で開けない。
/// 作り直せば開けるため、開けなかったときは、その場で作り直して開き直す。
/// タッチの長押しとキーボードのフォーカスで出るツールチップは、標準の動作のままにする。
/// </remarks>
public static class QuickToolTip {
	/// <summary>
	/// ツールチップをすぐに出すかどうかを示す添付プロパティ。一度有効にしたら、無効には戻さない。
	/// </summary>
	public static readonly DependencyProperty IsEnabledProperty =
		DependencyProperty.RegisterAttached(
			"IsEnabled",
			typeof(bool),
			typeof(QuickToolTip),
			new PropertyMetadata(false, OnIsEnabledChanged));

	/// <summary>
	/// 開いてから自動で閉じるまでの時間。標準のツールチップに合わせる。
	/// </summary>
	private static readonly TimeSpan _showDuration = TimeSpan.FromSeconds(5);

	/// <summary>
	/// 押されたときの処理。ボタンは押下を処理済みにするため、処理済みのイベントも受け取れるように登録する。
	/// </summary>
	private static readonly PointerEventHandler _pointerPressedHandler = (_, _) => Close();

	/// <summary>
	/// 自動で閉じるためのタイマー。最初に開くときに作る。
	/// </summary>
	private static DispatcherTimer? _closeTimer;

	/// <summary>
	/// 今開いているツールチップ。カーソルは 1 つなので、同時に開くのは 1 つだけ。
	/// </summary>
	private static ToolTip? _openedToolTip;

	/// <summary>
	/// 今開いているツールチップの部品。
	/// </summary>
	private static FrameworkElement? _openedElement;

	/// <summary>
	/// カーソルが乗っている間だけ見えないようにしている、外側の部品のツールチップと、元に戻すときの表示の状態。
	/// </summary>
	private static readonly Dictionary<ToolTip, Visibility> _hiddenToolTips = [];

	/// <summary>
	/// ツールチップをすぐに出すかどうかを取得します。
	/// </summary>
	/// <param name="element">対象の部品。</param>
	/// <returns>すぐに出す場合は <c>true</c>。</returns>
	public static bool GetIsEnabled(DependencyObject element) {
		return (bool)element.GetValue(IsEnabledProperty);
	}

	/// <summary>
	/// ツールチップをすぐに出すかどうかを設定します。
	/// </summary>
	/// <param name="element">対象の部品。</param>
	/// <param name="value">すぐに出す場合は <c>true</c>。</param>
	public static void SetIsEnabled(DependencyObject element, bool value) {
		element.SetValue(IsEnabledProperty, value);
	}

	/// <summary>
	/// ツールチップの表示の状態を変えます。内側の部品にカーソルが乗っていて見えないようにしている間は、カーソルが外れたときに反映します。
	/// </summary>
	/// <param name="toolTip">対象のツールチップ。</param>
	/// <param name="visibility">表示の状態。</param>
	public static void SetVisibility(ToolTip toolTip, Visibility visibility) {
		if (_hiddenToolTips.ContainsKey(toolTip)) {
			_hiddenToolTips[toolTip] = visibility;
			return;
		}
		toolTip.Visibility = visibility;
	}

	/// <summary>
	/// 有効になったときに、カーソルの出入りの監視を始めます。
	/// </summary>
	/// <param name="d">対象の部品。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is not FrameworkElement element || e.NewValue is not true) {
			return;
		}
		element.PointerEntered += OnPointerEntered;
		element.PointerExited += OnPointerExited;
		element.PointerCanceled += OnPointerExited;
		element.AddHandler(UIElement.PointerPressedEvent, _pointerPressedHandler, true);
		element.Unloaded += OnUnloaded;
	}

	/// <summary>
	/// カーソルが乗ったときに、ツールチップを開きます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnPointerEntered(object sender, PointerRoutedEventArgs e) {
		if (sender is not FrameworkElement element || e.Pointer.PointerDeviceType == PointerDeviceType.Touch) {
			return;
		}
		Close();
		RestoreOuterToolTips();
		if (GetOrCreateToolTip(element) is not { } toolTip) {
			return;
		}
		HideOuterToolTips(element);
		if (Open(element, toolTip) is not { } openedToolTip) {
			return;
		}
		_openedToolTip = openedToolTip;
		_openedElement = element;
		StartCloseTimer();
	}

	/// <summary>
	/// 部品のツールチップを開きます。開けなかったときは、作り直して 1 回だけ開き直します。それでも開けないときは、アプリは落とさずに記録だけを残します。
	/// </summary>
	/// <param name="element">対象の部品。</param>
	/// <param name="toolTip">部品に付けたツールチップ。</param>
	/// <returns>開いたツールチップ。開けなかった場合は <c>null</c>。</returns>
	private static ToolTip? Open(FrameworkElement element, ToolTip toolTip) {
		var error = TryOpen(toolTip);
		if (error is null) {
			return toolTip;
		}
		if (toolTip.Content is string text) {
			// 開けなかったツールチップは使い回さず、文字に戻して作り直す
			ToolTipService.SetToolTip(element, text);
			if (GetOrCreateToolTip(element) is { } recreated) {
				error = TryOpen(recreated);
				if (error is null) {
					return recreated;
				}
				// 次にカーソルが乗ったときに、もう一度作り直す
				ToolTipService.SetToolTip(element, text);
			}
		}
		Log.Warning(
			error,
			"アイコンの名称のツールチップを開けませんでした。Element={Element}, Name={Name}, ToolTip={ToolTip}, IsLoaded={IsLoaded}, HasXamlRoot={HasXamlRoot}",
			element.GetType().Name,
			element.Name,
			toolTip.Content,
			element.IsLoaded,
			element.XamlRoot is not null);
		return null;
	}

	/// <summary>
	/// ツールチップを開くことを試みます。
	/// </summary>
	/// <param name="toolTip">部品に付けたツールチップ。</param>
	/// <returns>開けなかったときに WinUI が返した例外。開けた場合は <c>null</c>。</returns>
	private static Exception? TryOpen(ToolTip toolTip) {
		try {
			toolTip.IsOpen = true;
			return null;
		} catch (Exception ex) {
			return ex;
		}
	}

	/// <summary>
	/// カーソルが外れたときに、ツールチップを閉じ、外側のツールチップを見えるように戻します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnPointerExited(object sender, PointerRoutedEventArgs e) {
		Close();
		RestoreOuterToolTips();
	}

	/// <summary>
	/// 部品のツールチップを取得します。文字だけが指定されているときは、自分で開けるようにツールチップの部品に置き換えます。
	/// </summary>
	/// <param name="element">対象の部品。</param>
	/// <returns>ツールチップ。表示するものがなければ <c>null</c>。</returns>
	private static ToolTip? GetOrCreateToolTip(FrameworkElement element) {
		switch (ToolTipService.GetToolTip(element)) {
			case ToolTip toolTip:
				return toolTip;
			case string { Length: > 0 } text:
				var created = new ToolTip { Content = text };
				if (element.ReadLocalValue(ToolTipService.PlacementProperty) != DependencyProperty.UnsetValue) {
					created.Placement = ToolTipService.GetPlacement(element);
				}
				// 読み上げ用の名前を指定していない部品は、置き換えたあとも同じ文字で読み上げる
				if (string.IsNullOrEmpty(AutomationProperties.GetName(element))) {
					AutomationProperties.SetName(element, text);
				}
				// 文字がバインドで変わると文字列に戻るため、次にカーソルが乗ったときに作り直される
				ToolTipService.SetToolTip(element, created);
				return created;
			default:
				return null;
		}
	}

	/// <summary>
	/// 外側の部品のツールチップを、重なって出ないように見えなくします。
	/// </summary>
	/// <param name="element">カーソルが乗っている部品。</param>
	private static void HideOuterToolTips(FrameworkElement element) {
		for (var parent = VisualTreeHelper.GetParent(element); parent is not null; parent = VisualTreeHelper.GetParent(parent)) {
			if (ToolTipService.GetToolTip(parent) is ToolTip toolTip && _hiddenToolTips.TryAdd(toolTip, toolTip.Visibility)) {
				toolTip.Visibility = Visibility.Collapsed;
			}
		}
	}

	/// <summary>
	/// 見えないようにした外側のツールチップを、元に戻します。
	/// </summary>
	private static void RestoreOuterToolTips() {
		foreach (var (toolTip, visibility) in _hiddenToolTips) {
			toolTip.Visibility = visibility;
		}
		_hiddenToolTips.Clear();
	}

	/// <summary>
	/// 部品が画面から外れたときに、その部品のツールチップが残らないように閉じます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnUnloaded(object sender, RoutedEventArgs e) {
		if (ReferenceEquals(_openedElement, sender)) {
			Close();
			RestoreOuterToolTips();
		}
	}

	/// <summary>
	/// 自動で閉じるまでの時間を計り始めます。カーソルが外れたことが伝わらなかったときも、ツールチップが残り続けないようにします。
	/// </summary>
	private static void StartCloseTimer() {
		if (_closeTimer is null) {
			_closeTimer = new DispatcherTimer { Interval = _showDuration };
			_closeTimer.Tick += (_, _) => Close();
		}
		_closeTimer.Start();
	}

	/// <summary>
	/// 開いているツールチップを閉じます。
	/// </summary>
	private static void Close() {
		if (_openedToolTip is not { } toolTip) {
			return;
		}
		_openedToolTip = null;
		_openedElement = null;
		_closeTimer?.Stop();
		toolTip.IsOpen = false;
	}
}