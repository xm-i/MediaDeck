using System.Windows.Input;

using MediaDeck.ViewModels.Filters.FilterItemCreators;

using Microsoft.UI.Xaml.Input;

using Windows.System;

namespace MediaDeck.Views.Filters.FilterItemCreators;

/// <summary>
/// 説明フィルター入力用コントロール。
/// </summary>
public partial class DescriptionFilter {
	/// <summary>
	/// <see cref="DescriptionFilter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DescriptionFilter() {
		this.InitializeComponent();
	}

	private void DescriptionTextBox_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key == VirtualKey.Enter &&
			this.ViewModel?.AddFilterCommand is ICommand command &&
			command.CanExecute(null)) {
			command.Execute(null);
			e.Handled = true;
		}
	}
}

/// <summary>
/// <see cref="DescriptionFilter"/> の基底クラス。
/// </summary>
public class DescriptionFilterControlBase : UserControlBase<DescriptionFilterCreatorViewModel>;