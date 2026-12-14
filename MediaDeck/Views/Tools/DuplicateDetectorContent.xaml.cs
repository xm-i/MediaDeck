using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Serilog;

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

	private async void OnMoveToRecycleBinClick(object sender, RoutedEventArgs e) {
		if (sender is not FrameworkElement { DataContext: DuplicateFileItemViewModel fileItem } || this.ViewModel is not { } vm) {
			return;
		}
		try {
			if (await this.ConfirmMoveToRecycleBinAsync()) {
				await vm.MoveToRecycleBinAsync(fileItem);
			}
		} catch (Exception ex) {
			Log.Error(ex, "重複検出画面でのごみ箱への移動に失敗しました。");
		}
	}

	/// <summary>
	/// ごみ箱への移動の確認ダイアログを表示します。取り消せない操作なので、既定のボタンはキャンセルにします。
	/// </summary>
	/// <returns>移動が選ばれた場合は <c>true</c>。</returns>
	private async Task<bool> ConfirmMoveToRecycleBinAsync() {
		if (this.XamlRoot is null) {
			return false;
		}
		var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		var dialog = new ContentDialog {
			XamlRoot = this.XamlRoot,
			Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style,
			Title = stringProvider.GetString("Viewer_RecycleFileDialog_TitleSingle"),
			Content = stringProvider.GetString("Viewer_RecycleFileDialog_Content"),
			PrimaryButtonText = stringProvider.GetString("DialogButton_MoveToRecycleBin"),
			CloseButtonText = stringProvider.GetString("DialogButton_Cancel"),
			DefaultButton = ContentDialogButton.Close,
		};
		using var disposable = new CompositeDisposable();
		ThemeHelper.BindTheme(dialog, Ioc.Default.GetRequiredService<IConfigStore>(), disposable);
		return await ContentDialogGuard.ShowAsync(dialog) == ContentDialogResult.Primary;
	}
}

/// <summary>
/// DuplicateDetectorContent の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class DuplicateDetectorContentUserControl : UserControlBase<DuplicateDetectorViewModel>;