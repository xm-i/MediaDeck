using System.Collections.Generic;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using MediaDeck.ViewModels.ImageComparison;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MediaDeck.Views.ImageComparison;

/// <summary>
/// 画像を並べて比較する画面。拡大・移動の連動とキー操作を受け持ちます。
/// </summary>
public sealed partial class ImageComparisonView : ImageComparisonViewUserControl {
	private readonly Dictionary<ImageComparisonItemViewModel, ImageComparisonTile> _tiles = [];
	private ImageViewLink<ImageComparisonItemViewModel> _viewLink = new();

	/// <summary>
	/// <see cref="ImageComparisonView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ImageComparisonView() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 利用者がこの画面の操作で比較を終えたことを通知します。元の画面へフォーカスを戻すために使います。
	/// </summary>
	public event EventHandler? ClosedByUser;

	/// <inheritdoc/>
	protected override void OnViewModelChanged(ImageComparisonViewModel? oldViewModel, ImageComparisonViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this._tiles.Clear();
		this._viewLink = new();
	}

	/// <summary>
	/// 表示されたら、キーですぐに操作できるよう、対象の画像にフォーカスを移します。
	/// </summary>
	private void View_Loaded(object sender, RoutedEventArgs e) {
		// 開くときに使ったメニューが閉じて、フォーカスを戻し終えるのを待つ
		this.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, this.FocusActiveTile);
	}

	/// <summary>
	/// タイルやボタン以外（画像の隙間など）をクリックしたときも、続けてキーで操作できるよう、対象の画像にフォーカスを移します。
	/// </summary>
	private void View_PointerPressed(object sender, PointerRoutedEventArgs e) {
		this.FocusActiveTile();
		// 処理済みにしないと、離したときにウィンドウ全体を囲む ScrollViewer がフォーカスを取る
		e.Handled = true;
	}

	/// <summary>
	/// 表示されたタイルを、ほかの画像と同じ表示位置に合わせます。
	/// </summary>
	private void Tile_Loaded(object sender, RoutedEventArgs e) {
		if (sender is ImageComparisonTile { ViewModel: { } item } tile) {
			this._tiles[item] = tile;
			tile.ApplyViewState(this._viewLink.GetState(item));
		}
	}

	/// <summary>
	/// 表示されなくなったタイルを、連動の対象から外します。
	/// </summary>
	private void Tile_Unloaded(object sender, RoutedEventArgs e) {
		// Unloaded は遅れて届くため、すでに表示へ戻っている場合は外さない
		if (sender is ImageComparisonTile { IsLoaded: false, ViewModel: { } item }) {
			this._tiles.Remove(item);
		}
	}

	/// <summary>
	/// フォーカスを得た画像を、評価やタグ付けの対象にします。
	/// </summary>
	private void Tile_GotFocus(object sender, RoutedEventArgs e) {
		if (sender is ImageComparisonTile { ViewModel: { } item }) {
			this.ViewModel?.Activate(item);
		}
	}

	/// <summary>
	/// 1 枚の画像が拡大・移動されたら、連動中はほかの画像も同じ表示位置に合わせます。
	/// </summary>
	private void Tile_ViewStateChanged(object? sender, ImageViewStateChangedEventArgs e) {
		if (sender is not ImageComparisonTile { ViewModel: { } moved } || this.ViewModel is not { } vm) {
			return;
		}
		var isLinked = vm.IsViewLinked.Value;
		this._viewLink.Move(moved, e.Previous, e.Current, isLinked);
		if (!isLinked) {
			return;
		}
		foreach (var (item, tile) in this._tiles) {
			if (!ReferenceEquals(item, moved)) {
				tile.ApplyViewState(this._viewLink.GetState(item));
			}
		}
	}

	/// <summary>
	/// 画像を比較から外します。ファイルには触れず、比較し直せば元に戻せるため、確認はしません。
	/// 最後の 1 枚になったら、全体が大きく映るように戻します。
	/// </summary>
	private void Tile_RemoveRequested(object sender, RoutedEventArgs e) {
		if (sender is not ImageComparisonTile { ViewModel: { } item } || this.ViewModel is not { } vm) {
			return;
		}
		vm.Remove(item);
		// 続けてキーで操作できるよう、対象の画像か、比較を終えた場合は元の画面にフォーカスを移す
		if (!vm.IsComparing.Value) {
			this.ClosedByUser?.Invoke(this, EventArgs.Empty);
			return;
		}
		if (vm.Items is IReadOnlyCollection<ImageComparisonItemViewModel> { Count: 1 } && vm.ActiveItem.Value is { } last && this._tiles.TryGetValue(last, out var tile)) {
			this._viewLink = new();
			tile.ApplyViewState(this._viewLink.GetState(last));
		}
		this.FocusActiveTile();
	}

	private void CloseButton_Click(object sender, RoutedEventArgs e) {
		this.CloseByUser();
	}

	/// <summary>
	/// Esc で比較を終え、← / → で対象の画像を切り替え、数字キーで対象の画像に評価を付けます。
	/// 押しっぱなしの繰り返し、修飾キーとの組み合わせ、ダイアログやメニューの表示中は対象外です。
	/// </summary>
	private void View_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Handled
			|| e.KeyStatus.WasKeyDown
			|| this.ViewModel is not { } vm
			|| KeyboardInputHelper.IsModifierKeyDown()
			|| KeyboardInputHelper.HasOpenPopup(this.XamlRoot)) {
			return;
		}
		switch (e.Key) {
			case VirtualKey.Escape:
				e.Handled = true;
				this.CloseByUser();
				return;
			case VirtualKey.Left or VirtualKey.Right:
				e.Handled = true;
				vm.MoveActive(e.Key == VirtualKey.Left ? -1 : 1);
				this.FocusActiveTile();
				return;
			default:
				if (RateShortcutViewModel.GetRate((int)e.Key) is { } rate && vm.ApplyRate(rate) is { } feedback) {
					e.Handled = true;
					this.RateFeedback.Show(feedback);
				}
				return;
		}
	}

	/// <summary>
	/// 利用者の操作で比較を終えます。
	/// </summary>
	private void CloseByUser() {
		this.ViewModel?.End();
		this.ClosedByUser?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// 対象の画像のタイルにフォーカスを移します。
	/// </summary>
	private void FocusActiveTile() {
		if (this.ViewModel?.ActiveItem.Value is { } active && this._tiles.TryGetValue(active, out var tile)) {
			tile.Focus(FocusState.Keyboard);
		}
	}
}

/// <summary>
/// ImageComparisonView の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class ImageComparisonViewUserControl : UserControlBase<ImageComparisonViewModel>;