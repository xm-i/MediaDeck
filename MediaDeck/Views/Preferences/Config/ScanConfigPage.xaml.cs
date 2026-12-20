using MediaDeck.ViewModels.Preferences.Config;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MediaDeck.Views.Preferences.Config;

/// <summary>
/// スキャン設定ページ。
/// </summary>
public sealed partial class ScanConfigPage : ScanConfigPageBase {
	/// <summary>
	/// <see cref="ScanConfigPage"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ScanConfigPage() {
		this.InitializeComponent();
	}

	private void ExtensionTextBox_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key == VirtualKey.Enter && this.ViewModel is not null) {
			this.ViewModel.AddExtensionCommand.Execute(Unit.Default);
			e.Handled = true;
		}
	}
}

/// <summary>
/// ScanConfigPage の基底クラス。PageBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class ScanConfigPageBase : PageBase<ScanConfigPageViewModel>;