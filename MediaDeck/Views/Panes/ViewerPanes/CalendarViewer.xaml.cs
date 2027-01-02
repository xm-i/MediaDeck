using CommunityToolkit.WinUI;
using MediaDeck.Common.Utilities;
using MediaDeck.ViewModels.Panes.ViewerPanes.Calendar;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// メディアアイテムを日付ごとにまとめて表示するカレンダービュー。
/// </summary>
public sealed partial class CalendarViewer {
	/// <summary>見出しと操作を 1 段に並べ、右側に年月の一覧を出す、最小の幅 (px)</summary>
	private const double MinWideWidth = 720;

	private readonly WheelStepCounter _wheelStepCounter = new();

	/// <summary>
	/// <see cref="CalendarViewer"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CalendarViewer() {
		this.InitializeComponent();
		// アイテムが先に処理したキーも受け取る
		this.List.AddHandler(KeyDownEvent, new KeyEventHandler(this.List_KeyDown), handledEventsToo: true);
		// 作り直した一覧は、先頭の最も古い年から表示されるため、表示中の年月の近くまで動かす
		this.IndexList.RegisterPropertyChangedCallback(ItemsControl.ItemsSourceProperty, (_, _) => this.ScrollIndexToDisplayedPeriod());
	}

	/// <summary>
	/// 幅に合わせて、画面の部品の並べ方を切り替えます。年月の一覧が現れたときは、表示中の年月の行が見えるようにします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void RootGrid_SizeChanged(object sender, SizeChangedEventArgs e) {
		var isWide = e.NewSize.Width >= MinWideWidth;
		VisualStateManager.GoToState(this, isWide ? "Wide" : "Narrow", false);
		if (isWide && e.PreviousSize.Width < MinWideWidth) {
			// 隠れている間はスクロールできないため、配置が終わってから動かす
			this.DispatcherQueue.TryEnqueue(this.ScrollIndexToDisplayedPeriod);
		}
	}

	/// <summary>
	/// 月のマスに読み上げ用の名前を付け、月の外のマスは見えず選べないようにします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void List_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args) {
		if (args.InRecycleQueue || args.Item is not CalendarDayCell cell) {
			return;
		}
		AutomationProperties.SetName(args.ItemContainer, cell.AccessibleName);
		args.ItemContainer.IsEnabled = cell.IsInMonth;
		args.ItemContainer.Opacity = cell.IsInMonth ? 1 : 0;
		AutomationProperties.SetAccessibilityView(args.ItemContainer, cell.IsInMonth ? AccessibilityView.Content : AccessibilityView.Raw);
	}

	/// <summary>
	/// 日の選択を ViewModel に伝えます。
	/// </summary>
	/// <remarks>
	/// 基底クラスの処理は、一覧の項目がファイルであることを前提に、ライブラリの選択中のファイルを置き換えます。
	/// ここでは項目が日のマスで、呼び出すとファイルの選択が外れるため、基底クラスの処理は呼び出しません。
	/// </remarks>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	protected override void List_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		this.ViewModel?.ChangeSelectedCell(
			e.AddedItems.OfType<CalendarDayCell>().FirstOrDefault(),
			e.RemovedItems.OfType<CalendarDayCell>().FirstOrDefault());
	}

	/// <summary>
	/// 日のマスで Enter キーを押したら、その日のファイルを一覧表示します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void List_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key != VirtualKey.Enter || e.KeyStatus.WasKeyDown || e.OriginalSource is not SelectorItem || KeyboardInputHelper.IsModifierKeyDown()) {
			return;
		}
		e.Handled = true;
		this.ViewModel?.ShowInList();
	}

	/// <summary>
	/// 日のマスをダブルクリックしたら、その日のファイルを一覧表示します（1 回目のクリックで、その日が選択されている）。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void DayCell_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		e.Handled = true;
		this.ViewModel?.ShowInList();
	}

	/// <summary>
	/// マスや月のカードの上でホイールを回したら、前後の月（年表示では前後の年）に移ります。下へ回すと次に移ります。
	/// </summary>
	/// <remarks>
	/// ウィンドウが低くてすべてのマスが収まらないときは、回した方向の端に着くまでは、標準の動作でスクロールします。
	/// 一覧のコントロールがスクロールする前の位置で判定できるよう、その内側のパネルでイベントを受け取ります。
	/// 月の外のマスは無効にしていてイベントを受け取らないため、パネルに透明の背景を付けて、マスの隙間も含めて受け取ります。
	/// </remarks>
	/// <param name="sender">イベント発生元（マスまたは月のカードを並べるパネル）。</param>
	/// <param name="e">イベント引数。</param>
	private void CellsPanel_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		var properties = e.GetCurrentPoint(this).Properties;
		var delta = properties.MouseWheelDelta;
		if (delta == 0 || properties.IsHorizontalMouseWheel || KeyboardInputHelper.IsModifierKeyDown()) {
			return;
		}
		if (CanScroll((ItemsWrapGrid)sender, delta)) {
			this._wheelStepCounter.IgnoreUntilPause();
			return;
		}
		e.Handled = true;
		var steps = this._wheelStepCounter.Add(delta);
		if (steps != 0) {
			this.ViewModel?.MoveBy(steps);
		}
	}

	/// <summary>
	/// パネルを、ホイールを回した方向へまだスクロールできるかどうかを判定します。
	/// </summary>
	/// <param name="panel">マスまたは月のカードを並べるパネル。</param>
	/// <param name="delta">ホイールの回転量。上へ回した場合は正の値。</param>
	/// <returns>スクロールできる場合は <c>true</c>。</returns>
	private static bool CanScroll(ItemsWrapGrid panel, int delta) {
		if (panel.FindAscendant<ScrollViewer>() is not { } scrollViewer) {
			return false;
		}
		var distance = ScrollEdgeDistance.FromPixels(scrollViewer.VerticalOffset, scrollViewer.ScrollableHeight);
		return (delta > 0 ? distance.Leading : distance.Trailing) > 0;
	}

	/// <summary>
	/// 月のカードに読み上げ用の名前を付けます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void MonthCards_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args) {
		if (!args.InRecycleQueue && args.Item is CalendarMonthCard card) {
			AutomationProperties.SetName(args.ItemContainer, card.AccessibleName);
		}
	}

	/// <summary>
	/// 選んだ月を月表示で開きます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void MonthCards_ItemClick(object sender, ItemClickEventArgs e) {
		if (e.ClickedItem is CalendarMonthCard card) {
			this.ViewModel?.OpenMonth(card.Month);
		}
	}

	/// <summary>
	/// 年月の一覧の行に、読み上げ用の名前を付けます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void IndexList_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args) {
		if (!args.InRecycleQueue && args.Item is CalendarIndexItem item) {
			AutomationProperties.SetName(args.ItemContainer, item.AccessibleName);
		}
	}

	/// <summary>
	/// 選んだ年または月に移ります。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void IndexList_ItemClick(object sender, ItemClickEventArgs e) {
		if (e.ClickedItem is CalendarIndexItem item) {
			this.ViewModel?.OpenIndexItem(item);
		}
	}

	/// <summary>
	/// 表示中の年月の行が見えるようにスクロールします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void IndexList_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (this.IndexList.SelectedItem is { } item) {
			this.IndexList.ScrollIntoView(item);
		}
	}

	/// <summary>
	/// 年月の一覧を、表示中の年とその下に並ぶ月が見えるようにスクロールします。
	/// </summary>
	/// <remarks>
	/// 表示中の年月の行だけを見えるようにすると、その行が下端に来て、下に続く新しい月が隠れるため、年の行を上端に合わせます。
	/// 表示中の年にファイルがなく、月が並ばないときは、新しいほうの端を表示します。
	/// </remarks>
	private void ScrollIndexToDisplayedPeriod() {
		var items = this.IndexList.Items.OfType<CalendarIndexItem>().ToArray();
		if (items.Length == 0) {
			return;
		}
		// 月が並ぶのは表示中の年だけなので、最初の月の 1 つ前が、表示中の年の行になる
		var monthIndex = Array.FindIndex(items, x => x.IsMonth);
		this.IndexList.ScrollIntoView(monthIndex > 0 ? items[monthIndex - 1] : items[^1], ScrollIntoViewAlignment.Leading);
		// 年の行まで動いてから、表示中の年月の行がまだ見えていないかどうかを求める
		this.IndexList.UpdateLayout();
		if (this.IndexList.SelectedItem is { } item) {
			this.IndexList.ScrollIntoView(item);
		}
	}
}