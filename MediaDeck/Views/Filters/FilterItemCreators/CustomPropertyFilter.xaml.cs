using System.Windows.Input;

using MediaDeck.ViewModels.Filters.FilterItemCreators;
using MediaDeck.Views.Helpers;

using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

using Windows.System;

namespace MediaDeck.Views.Filters.FilterItemCreators;

/// <summary>
/// カスタムプロパティフィルター入力用コントロール。
/// </summary>
public partial class CustomPropertyFilter {
	/// <summary>
	/// <see cref="CustomPropertyFilter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertyFilter() {
		this.InitializeComponent();
	}

	private void AutoSuggestBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) {
		// 矢印キーでの候補選択によるテキスト変更では候補を絞り込まない
		if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput) {
			this.ViewModel?.Input.Value?.UpdateValueFilter(sender.Text);
			SuggestionListHelper.ScrollToTop(sender);
		}
	}

	private void AutoSuggestBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) {
		if (this.ViewModel?.Input.Value is { } input) {
			input.InputText.Value = args.QueryText;
			this.AddFilter();
		}
	}

	private void NumberTextBox_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key == VirtualKey.Enter) {
			e.Handled = this.AddFilter();
		}
	}

	/// <summary>
	/// 入力内容が正しければ、フィルター項目を追加します。
	/// </summary>
	/// <returns>追加した場合は <see langword="true"/>。</returns>
	private bool AddFilter() {
		if (this.ViewModel?.AddFilterCommand is not ICommand command || !command.CanExecute(null)) {
			return false;
		}
		command.Execute(null);
		return true;
	}
}

/// <summary>
/// <see cref="CustomPropertyFilter"/> の基底クラス。
/// </summary>
public class CustomPropertyFilterControlBase : UserControlBase<CustomPropertyFilterCreatorViewModel>;