using System.Windows.Input;

using MediaDeck.ViewModels.Filters.FilterItemCreators;
using MediaDeck.Views.Helpers;

using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Filters.FilterItemCreators;

/// <summary>
/// 撮影機材フィルター入力用コントロール。
/// </summary>
public partial class CameraFilter {
	/// <summary>
	/// <see cref="CameraFilter"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CameraFilter() {
		this.InitializeComponent();
	}

	private void AutoSuggestBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) {
		// 矢印キーでの候補選択によるテキスト変更では候補を絞り込まない
		if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput) {
			this.ViewModel?.UpdateSuggestions(sender.Text);
			SuggestionListHelper.ScrollToTop(sender);
		}
	}

	private void AutoSuggestBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) {
		if (this.ViewModel is null) {
			return;
		}
		this.ViewModel.Text.Value = args.QueryText;
		if (this.ViewModel.AddFilterCommand is ICommand command && command.CanExecute(null)) {
			command.Execute(null);
		}
	}
}

/// <summary>
/// <see cref="CameraFilter"/> の基底クラス。
/// </summary>
public class CameraFilterControlBase : UserControlBase<CameraFilterCreatorViewModel>;