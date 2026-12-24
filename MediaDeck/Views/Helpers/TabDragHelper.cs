using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.WinUI;
using MediaDeck.Common.Utilities;
using MediaDeck.Services;
using MediaDeck.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Graphics;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// メインウィンドウのタブをドラッグして、別のウィンドウへ移動したり、新しいウィンドウに切り離したりする操作を提供するヘルパークラス。
/// 同じウィンドウ内での並べ替えは <see cref="TabView"/> が標準で処理する。
/// </summary>
/// <remarks>
/// <see cref="TabView.CanTearOutTabs"/> は、タブをクリックするたびに新しいウィンドウが作られてちらつくなどの不具合があるため使わない
/// （microsoft/microsoft-ui-xaml#10154、#10155、#11170）。
/// </remarks>
internal sealed partial class TabDragHelper : IDisposable {
	/// <summary>
	/// タブ行からこの距離（DIP）以上離れたところに落とした場合だけ、新しいウィンドウに切り離す。
	/// 並べ替え中に少しはみ出しただけで切り離されるのを防ぐ。
	/// </summary>
	private const double TearOffDistance = 16;

	/// <summary>
	/// ドラッグ中のタブ。ドラッグ元と移動先のウィンドウで共有する。UI スレッドからのみアクセスする。
	/// </summary>
	private static TabDragSession? _currentDrag;

	private readonly Window _window;
	private readonly TabView _tabView;
	private readonly FrameworkElement _tabRow;
	private readonly FrameworkElement _insertIndicator;
	private readonly TranslateTransform _indicatorTransform;
	private readonly MainWindowViewModel _viewModel;
	private readonly WindowManager _windowManager;

	/// <summary>
	/// <see cref="TabDragHelper"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="window">対象のウィンドウ。</param>
	/// <param name="tabView">対象の <see cref="TabView"/>。</param>
	/// <param name="tabRow">タブ行の全幅を覆う要素（タイトルバー）。</param>
	/// <param name="insertIndicator">挿入位置を示すインジケーター要素。</param>
	/// <param name="indicatorTransform">インジケーターの X 座標を制御する <see cref="TranslateTransform"/>。</param>
	/// <param name="viewModel">対象のウィンドウの ViewModel。</param>
	/// <param name="windowManager">ウィンドウの管理サービス。</param>
	public TabDragHelper(
		Window window,
		TabView tabView,
		FrameworkElement tabRow,
		FrameworkElement insertIndicator,
		TranslateTransform indicatorTransform,
		MainWindowViewModel viewModel,
		WindowManager windowManager) {
		this._window = window;
		this._tabView = tabView;
		this._tabRow = tabRow;
		this._insertIndicator = insertIndicator;
		this._indicatorTransform = indicatorTransform;
		this._viewModel = viewModel;
		this._windowManager = windowManager;

		this._tabView.CanDragTabs = true;
		this._tabView.TabDragStarting += this.OnTabDragStarting;
		this._tabView.TabDragCompleted += this.OnTabDragCompleted;
	}

	/// <inheritdoc />
	public void Dispose() {
		this._tabView.TabDragStarting -= this.OnTabDragStarting;
		this._tabView.TabDragCompleted -= this.OnTabDragCompleted;
	}

	/// <summary>
	/// ドラッグを始めたタブを記録し、タブ一覧の外でも受け取れるようにします。
	/// </summary>
	private void OnTabDragStarting(TabView sender, TabViewTabDragStartingEventArgs args) {
		if (args.Item is not TabViewModel tab) {
			args.Cancel = true;
			return;
		}

		args.Data.RequestedOperation = DataPackageOperation.Move;
		_currentDrag?.Dispose();
		_currentDrag = new TabDragSession(tab.TabState.TabId, this.GetGrabOffset(args.Tab));
		// ドラッグ元のタブ一覧だけは覆わず、TabView に並べ替えを任せる
		_currentDrag.CatchWindow = new DropCatchWindow(
			this.GetTabListScreenBounds,
			this.CanDropAt,
			HideCurrentIndicator,
			point => _currentDrag?.DropPoint = point);
	}

	/// <summary>
	/// ドラッグ中のタブを、タブ一覧の外の位置に落とせるかどうかを判定します。別のウィンドウのタブ行の上なら、挿入位置も示します。
	/// </summary>
	/// <param name="screenPoint">画面上の位置（物理ピクセル）。</param>
	/// <returns>落とすと、タブを移動または切り離せる場合は <c>true</c>。</returns>
	private bool CanDropAt(PointInt32 screenPoint) {
		HideCurrentIndicator();
		if (this.FindTargetAt(screenPoint) is { } target) {
			target.Helper.ShowIndicator(target.InsertIndex);
			return true;
		}
		return this.CanTearOffAt(screenPoint);
	}

	/// <summary>
	/// ドラッグの終了後に、落とされた場所に応じてタブを移動または切り離します。
	/// </summary>
	private void OnTabDragCompleted(TabView sender, TabViewTabDragCompletedEventArgs args) {
		HideCurrentIndicator();
		var drag = _currentDrag;
		_currentDrag = null;
		drag?.Dispose();
		// 並べ替えた場合、落とせない場所に落とした場合、Esc で中止した場合は、受け取り用のウィンドウに落とされない
		if (drag?.DropPoint is not { } dropPoint) {
			return;
		}

		// タブがなくなったドラッグ元のウィンドウは閉じるため、TabView 側のドラッグの後始末が済んでから移す
		this._tabView.DispatcherQueue.TryEnqueue(async () => await UiActionHelper.RunSafelyAsync(() => {
			if (this.FindTargetAt(dropPoint) is { } target) {
				this.MoveToWindow(drag.TabId, target.Helper._viewModel.WindowId, target.InsertIndex);
			} else {
				this.TearOff(drag, dropPoint);
			}
			return Task.CompletedTask;
		}, "タブのドラッグ"));
	}

	/// <summary>
	/// 画面上の位置に、別のウィンドウのタブ行が見えている場合に、そのウィンドウと挿入位置を取得します。
	/// </summary>
	/// <param name="screenPoint">画面上の位置（物理ピクセル）。</param>
	/// <returns>移動先のウィンドウのヘルパーと挿入位置。別のウィンドウのタブ行ではない場合は <c>null</c>。</returns>
	private (TabDragHelper Helper, int InsertIndex)? FindTargetAt(PointInt32 screenPoint) {
		if (this._windowManager.FindMainWindowAt(screenPoint)?.TabDragHelper is not { } helper
			|| helper == this
			|| helper.ToWindowPoint(screenPoint) is not { } point
			|| !helper.IsInTabRow(point)) {
			return null;
		}
		return (helper, TabDropCalculator.GetInsertIndex(point.X, helper.GetTabBounds()));
	}

	/// <summary>
	/// タブを別のウィンドウへ移動し、移動先を前面に出します。
	/// </summary>
	/// <param name="tabId">移動するタブの ID。</param>
	/// <param name="targetWindowId">移動先のウィンドウ ID。</param>
	/// <param name="insertIndex">移動先での挿入位置。</param>
	private void MoveToWindow(Guid tabId, Guid targetWindowId, int insertIndex) {
		if (this._viewModel.MoveTabToWindow(tabId, targetWindowId, insertIndex)) {
			this._windowManager.ActivateWindow(targetWindowId);
		}
	}

	/// <summary>
	/// タブを新しいウィンドウに切り離します。このウィンドウのタブが 1 つだけの場合と、タブ行の近くに落とした場合は何もしません。
	/// </summary>
	/// <param name="drag">終了したドラッグ。</param>
	/// <param name="dropPoint">落とされた画面上の位置（物理ピクセル）。</param>
	private void TearOff(TabDragSession drag, PointInt32 dropPoint) {
		if (!this.CanTearOffAt(dropPoint) || this._viewModel.Tabs.FirstOrDefault(x => x.TabState.TabId == drag.TabId) is not { } tab) {
			return;
		}

		var placement = this._windowManager.CreatePlacementAtPointer(this._viewModel.WindowId, dropPoint, drag.GrabOffset);
		this._viewModel.DetachTab(tab);
		this._windowManager.MoveTabToNewWindow(drag.TabId, this._viewModel.WindowId, placement);
	}

	/// <summary>
	/// 画面上の位置に落としたときに、タブを新しいウィンドウに切り離せるかどうかを判定します。
	/// </summary>
	/// <param name="screenPoint">画面上の位置（物理ピクセル）。</param>
	/// <returns>切り離せる場合は <c>true</c>。このウィンドウのタブが 1 つだけの場合と、タブ行の近くの場合は <c>false</c>。</returns>
	private bool CanTearOffAt(PointInt32 screenPoint) {
		return ((IReadOnlyCollection<TabViewModel>)this._viewModel.Tabs).Count > 1
			&& this.ToWindowPoint(screenPoint) is { } point
			&& !this.IsInTabRow(point, TearOffDistance);
	}

	/// <summary>
	/// 切り離したウィンドウでも同じ位置をつかんでいるように見せるため、ウィンドウの左上からつかんだ位置までの距離（DIP）を求めます。
	/// 切り離したタブは先頭に来るため、先頭のタブをつかんだ場合の位置に直します。
	/// </summary>
	/// <param name="tab">つかんだタブ。</param>
	/// <returns>ウィンドウの左上からつかんだ位置までの距離（DIP）。</returns>
	private Point GetGrabOffset(TabViewItem tab) {
		var scale = this._window.Content.XamlRoot.RasterizationScale;
		var origin = this._window.AppWindow.Position;
		var pointer = ScreenPointerHelper.GetPosition() ?? origin;
		var firstTabLeft = this.GetTabBounds().Select(x => x.Left).FirstOrDefault();
		var tabLeft = tab.TransformToVisual(null).TransformPoint(new Point(0, 0)).X;
		return new Point(((pointer.X - origin.X) / scale) - (tabLeft - firstTabLeft), (pointer.Y - origin.Y) / scale);
	}

	/// <summary>
	/// タブ一覧の画面上の範囲（物理ピクセル）を取得します。
	/// </summary>
	/// <returns>タブ一覧の範囲。表示されていない場合は <c>null</c>。</returns>
	private RectInt32? GetTabListScreenBounds() {
		if (this._tabView.FindDescendant("TabListView") is not { ActualWidth: > 0, ActualHeight: > 0 } tabList || this._window.Content?.XamlRoot is not { } xamlRoot) {
			return null;
		}
		var bounds = tabList.TransformToVisual(null).TransformBounds(new Rect(0, 0, tabList.ActualWidth, tabList.ActualHeight));
		return xamlRoot.CoordinateConverter.ConvertLocalToScreen(bounds);
	}

	/// <summary>
	/// 各タブの左端の位置と幅（ウィンドウ内の座標、DIP）を、左から順に取得します。
	/// </summary>
	/// <returns>各タブの左端の位置と幅。</returns>
	private List<(double Left, double Width)> GetTabBounds() {
		var bounds = new List<(double Left, double Width)>();
		var count = ((IReadOnlyCollection<TabViewModel>)this._viewModel.Tabs).Count;
		for (var i = 0; i < count; i++) {
			if (this._tabView.ContainerFromIndex(i) is TabViewItem item) {
				bounds.Add((item.TransformToVisual(null).TransformPoint(new Point(0, 0)).X, item.ActualWidth));
			}
		}
		return bounds;
	}

	/// <summary>
	/// 画面上の位置（物理ピクセル）を、ウィンドウ内の位置（DIP）に変換します。
	/// </summary>
	/// <param name="screenPoint">画面上の位置。</param>
	/// <returns>ウィンドウ内の位置。ウィンドウの内容が表示されていない場合は <c>null</c>。</returns>
	private Point? ToWindowPoint(PointInt32 screenPoint) {
		return this._window.Content?.XamlRoot?.CoordinateConverter.ConvertScreenToLocal(screenPoint);
	}

	/// <summary>
	/// ウィンドウ内の位置がタブ行にあるかどうかを判定します。
	/// </summary>
	/// <param name="point">ウィンドウ内の位置（DIP）。</param>
	/// <param name="tolerance">タブ行の外側でも、中にあるとみなす距離（DIP）。</param>
	/// <returns>タブ行にある場合は <c>true</c>。</returns>
	private bool IsInTabRow(Point point, double tolerance = 0) {
		return TabDropCalculator.IsInTabRow(point.X, point.Y, this._tabRow.ActualWidth, this._tabRow.ActualHeight, tolerance);
	}

	/// <summary>
	/// 挿入位置にインジケーターを表示します。
	/// </summary>
	/// <param name="insertIndex">挿入位置。</param>
	private void ShowIndicator(int insertIndex) {
		var tabs = this.GetTabBounds();
		if (tabs.Count == 0) {
			return;
		}
		this._indicatorTransform.X = insertIndex < tabs.Count ? tabs[insertIndex].Left : tabs[^1].Left + tabs[^1].Width;
		this._insertIndicator.Height = this._tabRow.ActualHeight;
		this._insertIndicator.Visibility = Visibility.Visible;
		_currentDrag?.IndicatorOwner = this;
	}

	/// <summary>
	/// 表示中の挿入位置のインジケーターを、どのウィンドウのものでも隠します。
	/// </summary>
	private static void HideCurrentIndicator() {
		_currentDrag?.IndicatorOwner?.HideIndicator();
	}

	/// <summary>
	/// インジケーターを隠します。
	/// </summary>
	private void HideIndicator() {
		this._insertIndicator.Visibility = Visibility.Collapsed;
	}

	/// <summary>
	/// ドラッグ中のタブの情報。
	/// </summary>
	/// <param name="tabId">ドラッグ中のタブの ID。</param>
	/// <param name="grabOffset">ウィンドウの左上からつかんだ位置までの距離（DIP）。</param>
	private sealed partial class TabDragSession(Guid tabId, Point grabOffset) : IDisposable {
		/// <summary>
		/// ドラッグ中のタブの ID を取得します。
		/// </summary>
		public Guid TabId {
			get;
		} = tabId;

		/// <summary>
		/// ウィンドウの左上からつかんだ位置までの距離（DIP）を取得します。
		/// </summary>
		public Point GrabOffset {
			get;
		} = grabOffset;

		/// <summary>
		/// 最後に挿入位置のインジケーターを表示したウィンドウのヘルパーを取得または設定します。
		/// </summary>
		public TabDragHelper? IndicatorOwner {
			get;
			set;
		}

		/// <summary>
		/// タブ一覧の外で受け取るためのウィンドウを取得または設定します。
		/// </summary>
		public DropCatchWindow? CatchWindow {
			get;
			set;
		}

		/// <summary>
		/// 受け取り用のウィンドウに落とされた場合の、画面上の位置（物理ピクセル）を取得または設定します。
		/// </summary>
		public PointInt32? DropPoint {
			get;
			set;
		}

		/// <inheritdoc />
		public void Dispose() {
			this.CatchWindow?.Dispose();
			this.CatchWindow = null;
		}
	}
}