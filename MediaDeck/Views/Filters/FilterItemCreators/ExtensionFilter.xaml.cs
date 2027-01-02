using System.Windows.Input;

using MediaDeck.ViewModels.Filters.FilterItemCreators;

using Microsoft.UI.Xaml.Input;

using Windows.System;

namespace MediaDeck.Views.Filters.FilterItemCreators;

/// <summary>
/// 拡張子フィルター入力用コントロール。
/// </summary>
public partial class ExtensionFilter {
	/// <summary>
	/// <see cref="ExtensionFilter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ExtensionFilter() {
		this.InitializeComponent();
	}

	private void ExtensionsTextBox_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key == VirtualKey.Enter &&
			this.ViewModel?.AddFilterCommand is ICommand command &&
			command.CanExecute(null)) {
			command.Execute(null);
			e.Handled = true;
		}
	}
}

/// <summary>
/// <see cref="ExtensionFilter"/> の基底クラス。
/// </summary>
public class ExtensionFilterControlBase : UserControlBase<ExtensionFilterCreatorViewModel>;