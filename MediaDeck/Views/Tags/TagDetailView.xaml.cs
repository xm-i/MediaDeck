using System.Threading.Tasks;
using MediaDeck.ViewModels.Tags;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using ObservableCollections;

namespace MediaDeck.Views.Tags;

/// <summary>
/// タグ詳細・編集を表示するユーザーコントロール。
/// </summary>
public sealed partial class TagDetailView {
	/// <summary>
	/// タグカテゴリ一覧の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty CategoriesProperty =
		DependencyProperty.Register(
			nameof(Categories),
			typeof(INotifyCollectionChangedSynchronizedViewList<TagCategoryViewModel>),
			typeof(TagDetailView),
			new PropertyMetadata(null));

	/// <summary>
	/// <see cref="TagDetailView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TagDetailView() {
		this.InitializeComponent();
	}

	/// <summary>
	/// タグカテゴリ一覧を取得または設定します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<TagCategoryViewModel>? Categories {
		get {
			return (INotifyCollectionChangedSynchronizedViewList<TagCategoryViewModel>?)this.GetValue(CategoriesProperty);
		}

		set {
			this.SetValue(CategoriesProperty, value);
		}
	}

	/// <summary>
	/// タグの削除が要求されたときに発生するイベント。
	/// </summary>
	public event EventHandler? DeleteTagRequested;

	/// <summary>
	/// 別のタグへの統合が要求されたときに発生するイベント。
	/// </summary>
	public event EventHandler? MergeTagRequested;

	private void MergeTagButton_Click(object sender, RoutedEventArgs e) {
		this.MergeTagRequested?.Invoke(this, EventArgs.Empty);
	}

	private void DeleteTagButton_Click(object sender, RoutedEventArgs e) {
		this.DeleteTagRequested?.Invoke(this, EventArgs.Empty);
	}

	private void ParentTagSuggestBox_GotFocus(object sender, RoutedEventArgs e) {
		// 入力前でも候補を出し、どのタグを親にできるかを見せる
		if (this.ViewModel != null) {
			var text = this.ParentTagSuggestBox.Text == this.ViewModel.ParentTagName.Value ? string.Empty : this.ParentTagSuggestBox.Text;
			this.ParentTagSuggestBox.ItemsSource = this.ViewModel.GetParentTagCandidates(text);
			this.ParentTagSuggestBox.IsSuggestionListOpen = true;
		}
	}

	private void ParentTagSuggestBox_LostFocus(object sender, RoutedEventArgs e) {
		// 選ばずに離れた入力は、現在の親タグの表示に戻す
		this.ParentTagSuggestBox.Text = this.ViewModel?.ParentTagName.Value ?? string.Empty;
	}

	private void ParentTagSuggestBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) {
		if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput && this.ViewModel != null) {
			sender.ItemsSource = this.ViewModel.GetParentTagCandidates(sender.Text);
		}
	}

	private void ParentTagSuggestBox_SuggestionChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args) {
		if (args.SelectedItem is TagCandidate candidate) {
			sender.Text = candidate.TagName;
		}
	}

	private async void ParentTagSuggestBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) {
		var viewModel = this.ViewModel;
		if (viewModel == null) {
			return;
		}
		// 候補を選ばずに Enter した場合は、入力と同じ名前の候補を使う
		var candidate = args.ChosenSuggestion as TagCandidate
			?? viewModel.GetParentTagCandidates(args.QueryText).FirstOrDefault(x => x.TagName == args.QueryText.Trim());
		if (candidate == null) {
			return;
		}
		await UiActionHelper.RunSafelyAsync(() => this.SetParentTagAsync(viewModel, candidate), "親タグの設定");
	}

	private async Task SetParentTagAsync(TagViewModel viewModel, TagCandidate candidate) {
		await viewModel.SetParentTagAsync(candidate.Model);
		this.ParentTagSuggestBox.Text = viewModel.ParentTagName.Value ?? string.Empty;
	}
}

/// <summary>
/// <see cref="TagDetailView"/> の基底ユーザーコントロール。
/// </summary>
public abstract class TagDetailViewUserControl : UserControlBase<TagViewModel>;