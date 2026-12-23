using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.DetailPanes;
using MediaDeck.ViewModels.Tags;
using MediaDeck.Views.Helpers;
using MediaDeck.Views.Tags;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.Views.Panes.DetailPanes;

/// <summary>
/// タグ詳細表示および編集を行うビュー。
/// </summary>
public sealed partial class TagsDetail {
	private readonly CompositeDisposable _vmSubscriptions = new();

	/// <summary>
	/// <see cref="TagsDetail"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TagsDetail() {
		this.InitializeComponent();
		this.Loaded += (_, _) => this.SubscribeViewModel(this.ViewModel);
		this.Unloaded += (_, _) => {
			if (this.IsUnloadedEventStale) {
				return;
			}
			this._vmSubscriptions.Clear();
		};
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(TagsDetailViewModel? oldViewModel, TagsDetailViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);

		this._vmSubscriptions.Clear();
		if (this.IsLoaded && newViewModel != null) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	private void SubscribeViewModel(TagsDetailViewModel? vm) {
		this._vmSubscriptions.Clear();
		if (vm is null) {
			return;
		}

		vm.NewTagRequested.SubscribeAwait(async (context, ct) => {
			await this.ShowNewTagDialogAsync(context);
		}, AwaitOperation.Drop).AddTo(this._vmSubscriptions);

		vm.OpenTagManagerRequested.Subscribe(tag => {
			var windowService = Ioc.Default.GetRequiredService<IWindowService>();
			windowService.ActivateCentered<TagManagerWindow>(this, window => {
				window.ViewModel.SelectTag(tag.Model.TagId);
			});
		}).AddTo(this._vmSubscriptions);
	}

	private async Task ShowNewTagDialogAsync(NewTagRequestedContext context) {
		if (this.XamlRoot == null || this.ViewModel == null) {
			return;
		}

		var dialog = Ioc.Default.GetRequiredService<NewTagDialog>();
		dialog.XamlRoot = this.XamlRoot;
		dialog.ViewModel.TagName.Value = context.TagName;
		var defaultCategory = dialog.ViewModel.TagCategories.FirstOrDefault();
		dialog.ViewModel.SelectedCategory.Value = context.SelectedCategory ?? defaultCategory;

		var result = await ContentDialogGuard.ShowAsync(dialog);
		// ダイアログは作成完了を待ってから閉じるため、ここでは作成済みのタグを参照できる
		if (result == ContentDialogResult.Primary && dialog.CreatedTag is { } createdTag && this.ViewModel is { } viewModel) {
			// タグ作成済み。ViewModel に紐付けのみ依頼
			await viewModel.OnNewTagCreated(createdTag);
		}
	}

	private void AutoSuggestBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) {
		if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput) {
			this.ViewModel?.RefreshFilteredTagCandidatesCommand.Execute(Unit.Default);
		}
	}

	/// <summary>
	/// Enter キーまたは検索ボタンでタグを追加します。候補を選んでいればそのタグを、選んでいなければ入力した名前のタグを追加します。
	/// 以前は PreviewKeyDown でも入力名での追加を実行していたため、候補を選んで Enter を押すと 2 つのコマンドが両方実行されていた。
	/// </summary>
	/// <param name="sender">イベント発生元の AutoSuggestBox。</param>
	/// <param name="args">イベント引数。</param>
	private void AutoSuggestBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) {
		if (args.ChosenSuggestion is TagViewModel tagViewModel) {
			this.ViewModel?.AddSpecificTagCommand.Execute(tagViewModel);
		} else {
			this.ViewModel?.AddTagCommand.Execute(Unit.Default);
		}
	}

	/// <summary>
	/// タグチップがダブルタップされたときに、そのタグが付与されたファイルを検索します。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void TagChip_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		if (sender is not FrameworkElement { DataContext: TagDetailItemViewModel item }) {
			return;
		}
		this.ViewModel?.SearchTaggedFilesCommand.Execute(item.TagPair);
	}

	/// <summary>
	/// タグチップ上でコンテキストメニューが要求されたときに、アタッチされたメニューを表示します。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="args">イベント引数。</param>
	private void TagChip_ContextRequested(UIElement sender, ContextRequestedEventArgs args) {
		if (sender is not FrameworkElement element || FlyoutBase.GetAttachedFlyout(element) is not { } flyout) {
			return;
		}

		if (args.TryGetPosition(element, out var point)) {
			flyout.ShowAt(element, new FlyoutShowOptions { Position = point });
		} else {
			flyout.ShowAt(element);
		}

		args.Handled = true;
	}

	/// <summary>
	/// コンテキストメニューからタグ名コピーが選択されたときの処理。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void CopyTagNameMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: TagDetailItemViewModel item }) {
			this.ViewModel?.CopyTagNameCommand.Execute(item.TagPair);
		}
	}

	/// <summary>
	/// コンテキストメニューからタグ管理を開くが選択されたときの処理。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void OpenTagManagerMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: TagDetailItemViewModel item }) {
			this.ViewModel?.OpenTagManagerCommand.Execute(item.TagPair);
		}
	}

	/// <summary>
	/// コンテキストメニューからタグ削除が選択されたときの処理。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void RemoveTagMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: TagDetailItemViewModel item }) {
			this.ViewModel?.RemoveTagCommand.Execute(item.TagPair);
		}
	}
}

/// <summary>
/// TagsDetail の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class TagsDetailUserControl : UserControlBase<TagsDetailViewModel>;