using System.Collections.Generic;
using MediaDeck.ViewModels.Preferences.Config.DisplayItems;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Preferences.Config;

/// <summary>
/// 項目を表示する場所 1 つ分の、表示する項目と並び順を設定するビュー。
/// </summary>
public sealed partial class DisplayItemPlaceView {
	private readonly SerialDisposable _reorderDisposable = new();

	/// <summary>
	/// <see cref="DisplayItemPlaceView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DisplayItemPlaceView() {
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// 表示する項目の行の余白を返します。上の項目と同じ行に並ぶ項目は字下げします。
	/// </summary>
	/// <param name="joinsPrevious">上の項目と同じ行に置くかどうか。</param>
	/// <returns>行の余白。</returns>
	public static Thickness ToRowMargin(bool joinsPrevious) {
		return new Thickness(joinsPrevious ? 32 : 0, 0, 0, 0);
	}

	/// <summary>
	/// 表示されたときに、ドラッグで並べ替えられるようにします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this._reorderDisposable.Disposable = new ListViewReorderHelper<DisplayItemRowViewModel>(
			this.SelectedItemListView,
			this.ReorderInsertIndicator,
			this.ReorderInsertIndicatorTransform,
			() => this.ViewModel?.Items as IList<DisplayItemRowViewModel>,
			(oldIndex, newIndex) => this.ViewModel?.MoveItem(oldIndex, newIndex));
	}

	/// <summary>
	/// 表示されなくなったときに、ドラッグの受け付けをやめます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		if (!this.IsUnloadedEventStale) {
			this._reorderDisposable.Disposable = null;
		}
	}
}

/// <summary>
/// <see cref="DisplayItemPlaceView"/> の基底クラス。
/// </summary>
public abstract class DisplayItemPlaceViewUserControl : UserControlBase<DisplayItemPlaceViewModel>;