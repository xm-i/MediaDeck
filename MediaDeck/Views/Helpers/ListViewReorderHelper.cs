using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// 読み取り専用同期ビューをバインドした <see cref="ListView"/> に対して、
/// ドラッグ＆ドロップによる並び替えと挿入位置インジケーター表示を提供するヘルパークラス。
/// </summary>
/// <typeparam name="TItem">リスト項目の型。</typeparam>
internal sealed class ListViewReorderHelper<TItem> : IDisposable where TItem : class {
	private readonly ListView _listView;
	private readonly UIElement _insertIndicator;
	private readonly TranslateTransform _indicatorTransform;
	private readonly Func<IList<TItem>?> _getItems;
	private readonly Action<int, int> _moveAction;
	private TItem? _draggingItem;
	private bool _isDisposed;

	/// <summary>
	/// <see cref="ListViewReorderHelper{TItem}"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="listView">対象の <see cref="ListView"/>。</param>
	/// <param name="insertIndicator">挿入位置を示すインジケーター要素。</param>
	/// <param name="indicatorTransform">インジケーターの Y 座標を制御する <see cref="TranslateTransform"/>。</param>
	/// <param name="getItems">現在のリスト項目集合を取得するデリゲート。</param>
	/// <param name="moveAction">ドロップ確定時に移動を実行するデリゲート。</param>
	public ListViewReorderHelper(
		ListView listView,
		UIElement insertIndicator,
		TranslateTransform indicatorTransform,
		Func<IList<TItem>?> getItems,
		Action<int, int> moveAction) {
		this._listView = listView;
		this._insertIndicator = insertIndicator;
		this._indicatorTransform = indicatorTransform;
		this._getItems = getItems;
		this._moveAction = moveAction;

		this._listView.CanDragItems = true;
		this._listView.AllowDrop = true;
		this._listView.DragItemsStarting += this.OnDragItemsStarting;
		this._listView.DragOver += this.OnDragOver;
		this._listView.DragLeave += this.OnDragLeave;
		this._listView.Drop += this.OnDrop;
		this._listView.DragItemsCompleted += this.OnDragItemsCompleted;
	}

	/// <inheritdoc />
	public void Dispose() {
		if (this._isDisposed) {
			return;
		}
		this._isDisposed = true;
		this.HideIndicator();
		this._draggingItem = null;
		this._listView.DragItemsStarting -= this.OnDragItemsStarting;
		this._listView.DragOver -= this.OnDragOver;
		this._listView.DragLeave -= this.OnDragLeave;
		this._listView.Drop -= this.OnDrop;
		this._listView.DragItemsCompleted -= this.OnDragItemsCompleted;
	}

	private void OnDragItemsStarting(object sender, DragItemsStartingEventArgs e) {
		if (e.Items.FirstOrDefault() is not TItem item) {
			e.Cancel = true;
			return;
		}
		this._draggingItem = item;
		e.Data.RequestedOperation = DataPackageOperation.Move;
	}

	private void OnDragOver(object sender, DragEventArgs e) {
		if (this._draggingItem is null) {
			e.AcceptedOperation = DataPackageOperation.None;
			this.HideIndicator();
			return;
		}

		var items = this._getItems();
		if (items is null || items.Count <= 1) {
			e.AcceptedOperation = DataPackageOperation.None;
			this.HideIndicator();
			return;
		}

		e.AcceptedOperation = DataPackageOperation.Move;
		e.Handled = true;
		e.DragUIOverride.IsCaptionVisible = false;
		e.DragUIOverride.IsGlyphVisible = false;

		var position = e.GetPosition(this._listView);
		var (_, indicatorY) = this.CalculateDropTarget(position, items.Count);
		this._indicatorTransform.Y = Math.Clamp(indicatorY, 0d, Math.Max(0d, this._listView.ActualHeight - 2d));
		this._insertIndicator.Visibility = Visibility.Visible;
	}

	private void OnDragLeave(object sender, DragEventArgs e) {
		this.HideIndicator();
	}

	private void OnDragItemsCompleted(ListViewBase sender, DragItemsCompletedEventArgs args) {
		this.HideIndicator();
		this._draggingItem = null;
	}

	private void OnDrop(object sender, DragEventArgs e) {
		this.HideIndicator();
		var dragging = this._draggingItem;
		this._draggingItem = null;
		if (dragging is null) {
			return;
		}

		var items = this._getItems();
		if (items is null || items.Count <= 1) {
			return;
		}

		var oldIndex = FindIndexByReference(items, dragging);
		if (oldIndex < 0) {
			return;
		}

		e.Handled = true;
		var position = e.GetPosition(this._listView);
		var (insertBeforeIndex, _) = this.CalculateDropTarget(position, items.Count);
		if (insertBeforeIndex == oldIndex || insertBeforeIndex == oldIndex + 1) {
			return;
		}

		var newIndex = insertBeforeIndex > oldIndex ? insertBeforeIndex - 1 : insertBeforeIndex;
		newIndex = Math.Clamp(newIndex, 0, items.Count - 1);
		this._moveAction(oldIndex, newIndex);
	}

	private (int InsertBeforeIndex, double IndicatorY) CalculateDropTarget(Point position, int itemCount) {
		var lastBottomY = 0d;
		var lastValidIndex = -1;

		for (var i = 0; i < itemCount; i++) {
			if (this._listView.ContainerFromIndex(i) is not FrameworkElement container || container.ActualHeight <= 0) {
				continue;
			}
			var transform = container.TransformToVisual(this._listView);
			var topLeft = transform.TransformPoint(new Point(0, 0));
			var height = container.ActualHeight;
			var midY = topLeft.Y + (height / 2d);
			lastBottomY = topLeft.Y + height;
			lastValidIndex = i;

			if (position.Y < midY) {
				return (i, topLeft.Y);
			}
		}

		if (lastValidIndex >= 0) {
			return (lastValidIndex + 1, lastBottomY);
		}

		return (itemCount, 0d);
	}

	private void HideIndicator() {
		this._insertIndicator.Visibility = Visibility.Collapsed;
	}

	private static int FindIndexByReference(IList<TItem> items, TItem target) {
		for (var i = 0; i < items.Count; i++) {
			if (ReferenceEquals(items[i], target)) {
				return i;
			}
		}
		return -1;
	}
}