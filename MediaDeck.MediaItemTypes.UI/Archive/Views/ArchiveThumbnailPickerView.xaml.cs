using MediaDeck.MediaItemTypes.Archive.ViewModels;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.MediaItemTypes.UI.Archive.Views;

public sealed partial class ArchiveThumbnailPickerView : ArchiveThumbnailPickerViewUserControl {
	public ArchiveThumbnailPickerView() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 選んだものが一覧の外にあるとき（ランダムに選んだときなど）、見えるところまでスクロールします。
	/// </summary>
	private void ItemList_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (sender is ListView { SelectedItem: { } selected } list) {
			list.ScrollIntoView(selected);
		}
	}
}

public class ArchiveThumbnailPickerViewUserControl : UserControlBase<ArchiveThumbnailPickerViewModel> {
}