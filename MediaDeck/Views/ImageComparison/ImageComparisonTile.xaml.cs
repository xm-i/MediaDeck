using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using MediaDeck.ViewModels.ImageComparison;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace MediaDeck.Views.ImageComparison;

/// <summary>
/// 並べて比較する画像 1 枚分のタイル。画像と、その下の説明を表示します。
/// </summary>
public sealed partial class ImageComparisonTile : ImageComparisonTileUserControl, ILinkableImagePreview {
	/// <summary>
	/// <see cref="ImageComparisonTile"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ImageComparisonTile() {
		this.InitializeComponent();
		this.Preview.ViewStateChanged += (_, e) => this.ViewStateChanged?.Invoke(this, e);
		// 拡大中は画像のドラッグがクリックを処理済みにするため、処理済みの入力も受け取る
		this.AddHandler(PointerPressedEvent, new PointerEventHandler(this.Tile_PointerPressed), handledEventsToo: true);
	}

	/// <inheritdoc/>
	public event EventHandler<ImageViewStateChangedEventArgs>? ViewStateChanged;

	/// <summary>
	/// 画像を比較から外すボタンが押されたことを通知します。
	/// </summary>
	public event RoutedEventHandler? RemoveRequested;

	/// <inheritdoc/>
	public void ApplyViewState(ImageViewState state) {
		this.Preview.ApplyViewState(state);
	}

	/// <summary>
	/// 画像や説明をクリックしたとき、このタイルにフォーカスを移します。
	/// </summary>
	private void Tile_PointerPressed(object sender, PointerRoutedEventArgs e) {
		if (!this.IsInButton(e.OriginalSource as DependencyObject)) {
			this.Focus(FocusState.Pointer);
			// 処理済みにしないと、離したときにウィンドウ全体を囲む ScrollViewer がフォーカスを取り、キーが比較画面に届かなくなる
			e.Handled = true;
		}
	}

	/// <summary>
	/// タイルの中のボタンに対する操作かどうかを判定します。
	/// </summary>
	/// <param name="source">操作された要素。</param>
	/// <returns>ボタンに対する操作の場合は <c>true</c>。</returns>
	private bool IsInButton(DependencyObject? source) {
		for (var current = source; current is not null && !ReferenceEquals(current, this); current = VisualTreeHelper.GetParent(current)) {
			if (current is ButtonBase) {
				return true;
			}
		}
		return false;
	}

	private void RemoveButton_Click(object sender, RoutedEventArgs e) {
		this.RemoveRequested?.Invoke(this, e);
	}
}

/// <summary>
/// ImageComparisonTile の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class ImageComparisonTileUserControl : UserControlBase<ImageComparisonItemViewModel>;