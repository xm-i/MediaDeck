using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Tools;

/// <summary>
/// 重複ファイル検出コンテンツのビュー。
/// </summary>
public sealed partial class DuplicateDetectorContent : DuplicateDetectorContentUserControl {
	/// <summary>
	/// <see cref="DuplicateDetectorContent"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DuplicateDetectorContent() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 比較カードで強調する値の太さを返します。
	/// </summary>
	/// <param name="highlighted">強調するかどうか</param>
	/// <returns>強調する場合は SemiBold、それ以外は Normal</returns>
	public static Windows.UI.Text.FontWeight ToHighlightFontWeight(bool highlighted) {
		return highlighted ? FontWeights.SemiBold : FontWeights.Normal;
	}

	private async void OnOpenFileClick(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { DataContext: DuplicateFileItemViewModel fileItem }) {
			await FileExecutionHelper.ExecuteSafelyAsync(fileItem.Item.ExecuteFileAsync);
		}
	}

	private void OnShowInExplorerClick(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { DataContext: DuplicateFileItemViewModel fileItem }) {
			DuplicateDetectorViewModel.ShowInExplorer(fileItem.Item.FilePath);
		}
	}
}

/// <summary>
/// DuplicateDetectorContent の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class DuplicateDetectorContentUserControl : UserControlBase<DuplicateDetectorViewModel>;