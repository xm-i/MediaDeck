using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// アイコンだけの部品の名称を、マウスカーソルを乗せたらすぐにツールチップで出すための添付プロパティ。
/// </summary>
/// <remarks>
/// WinUI の標準のツールチップは開くまでに待ち時間があり、その長さは変えられないため、カーソルが乗ったときに自分で開く。
/// 表示する文字は、標準と同じ <c>ToolTipService.ToolTip</c> で指定する。
/// <c>IconButtonStyle</c> などアイコンだけのボタンのスタイルで有効にしているため、スタイルを使わない部品にだけ直接付ける。
/// 標準のツールチップは、マウスで乗せている間だけ見えないようにして残す。外すと、ファイルのカードのように
/// 外側の部品にもツールチップがあるとき、待ち時間のあとに外側のものが重なって出る。
/// タッチの長押しとキーボードのフォーカスでは、標準のツールチップが出る。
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
	/// 文字から作った標準のツールチップを、部品ごとに保持する添付プロパティ。文字が変わったときに使い回す。
	/// </summary>
	private static readonly DependencyProperty StandardToolTipProperty =
		DependencyProperty.RegisterAttached(
			"StandardToolTip",
			typeof(ToolTip),
			typeof(QuickToolTip),
			new PropertyMetadata(null));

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
	/// 有効になったときに、カーソルの出入りとツールチップの文字の監視を始めます。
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
		element.RegisterPropertyChangedCallback(ToolTipService.ToolTipProperty, (sender, _) => WrapText((FrameworkElement)sender));
		WrapText(element);
	}

	/// <summary>
	/// ツールチップが文字で指定されているときに、見えないようにできるツールチップの部品に置き換えます。
	/// カーソルが乗ってから置き換えると、標準の待ち時間の計測から外れるため、文字が決まったときに行います。
	/// </summary>
	/// <param name="element">対象の部品。</param>
	private static void WrapText(FrameworkElement element) {
		if (ToolTipService.GetToolTip(element) is not string { Length: > 0 } text) {
			return;
		}
		var toolTip = (ToolTip?)element.GetValue(StandardToolTipProperty);
		// 読み上げ用の名前を指定していない部品は、これまでどおりツールチップの文字で読み上げる
		var name = AutomationProperties.GetName(element);
		if (string.IsNullOrEmpty(name) || Equals(name, toolTip?.Content)) {
			AutomationProperties.SetName(element, text);
		}
		if (toolTip is null) {
			toolTip = new ToolTip();
			element.SetValue(StandardToolTipProperty, toolTip);
		}
		toolTip.Content = text;
		ToolTipService.SetToolTip(element, toolTip);
	}

	/// <summary>
	/// カーソルが乗ったときに、ツールチップを開きます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnPointerEntered(object sender, PointerRoutedEventArgs e) {
		if (sender is not FrameworkElement element || ToolTipService.GetToolTip(element) is not ToolTip { Content: string text } standard) {
			return;
		}
		Close();
		if (e.Pointer.PointerDeviceType == PointerDeviceType.Touch) {
			standard.Visibility = Visibility.Visible;
			return;
		}
		standard.Visibility = Visibility.Collapsed;
		var toolTip = new ToolTip {
			Content = text,
			PlacementTarget = element,
			Placement = element.ReadLocalValue(ToolTipService.PlacementProperty) is PlacementMode placement ? placement : PlacementMode.Top,
			XamlRoot = element.XamlRoot,
		};
		toolTip.IsOpen = true;
		_openedToolTip = toolTip;
		_openedElement = element;
		StartCloseTimer();
	}

	/// <summary>
	/// カーソルが外れたときに、ツールチップを閉じ、標準のツールチップを見えるように戻します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnPointerExited(object sender, PointerRoutedEventArgs e) {
		if (sender is not FrameworkElement element) {
			return;
		}
		if (ReferenceEquals(_openedElement, element)) {
			Close();
		}
		(ToolTipService.GetToolTip(element) as ToolTip)?.Visibility = Visibility.Visible;
	}

	/// <summary>
	/// 部品が画面から外れたときに、その部品のツールチップが残らないように閉じます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnUnloaded(object sender, RoutedEventArgs e) {
		if (ReferenceEquals(_openedElement, sender)) {
			Close();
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