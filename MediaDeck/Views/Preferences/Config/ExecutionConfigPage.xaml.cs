using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Core.Stores.Config;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.ViewModels.Preferences.Config;
using MediaDeck.Views.Dialogs;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Preferences.Config;

/// <summary>
/// 既定の開き方と外部プログラムの設定ページ。
/// </summary>
public sealed partial class ExecutionConfigPage : ExecutionConfigPageBase {
	/// <summary>
	/// <see cref="ExecutionConfigPage"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ExecutionConfigPage() {
		this.InitializeComponent();
	}

	private async void AddButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: ExecutionMediaTypeViewModel mediaType }) {
			await UiActionHelper.RunSafelyAsync(() => mediaType.AddProgramAsync(this.ShowProgramDialogAsync), "外部プログラムの追加");
		}
	}

	private async void EditButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: ExecutionProgramViewModel program }) {
			await UiActionHelper.RunSafelyAsync(() => program.EditAsync(this.ShowProgramDialogAsync), "外部プログラムの編集");
		}
	}

	/// <summary>
	/// 外部プログラムの追加・編集ダイアログを表示します。
	/// </summary>
	/// <param name="viewModel">編集する設定を読み込んだ ViewModel。</param>
	/// <returns>保存を押した場合は <c>true</c>。キャンセルした場合と、ほかのダイアログが開いていて表示できなかった場合は <c>false</c>。</returns>
	private async Task<bool> ShowProgramDialogAsync(IExecutionProgramConfigViewModel viewModel) {
		if (viewModel is not DefaultExecutionProgramConfigViewModel programViewModel) {
			return false;
		}
		var dialog = new ExecutionProgramDialog(programViewModel, Ioc.Default.GetRequiredService<IConfigStore>()) {
			XamlRoot = this.XamlRoot,
		};
		return await ContentDialogGuard.ShowAsync(dialog) == ContentDialogResult.Primary;
	}
}

/// <summary>
/// ExecutionConfigPage の基底クラス。PageBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class ExecutionConfigPageBase : PageBase<ExecutionConfigPageViewModel>;