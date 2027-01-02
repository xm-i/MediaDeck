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
using Windows.Foundation;
using Windows.System;

namespace MediaDeck.Views.Panes.DetailPanes;

/// <summary>
/// タグ詳細表示および Flyout 編集を行うビュー。
/// </summary>
public sealed partial class TagsDetail {
	/// <summary>
	/// 編集 Flyout 表示中にクリックを透過させる要素の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty OverlayPassThroughElementProperty =
		DependencyProperty.Register(
			nameof(OverlayPassThroughElement),
			typeof(DependencyObject),
			typeof(TagsDetail),
			new PropertyMetadata(null, OnOverlayPassThroughElementChanged));

	/// <summary>
	/// 編集 Flyout 表示中にクリックを透過させる要素を取得または設定します。
	/// </summary>
	public DependencyObject? OverlayPassThroughElement {
		get {
			return (DependencyObject?)this.GetValue(OverlayPassThroughElementProperty);
		}

		set {
			this.SetValue(OverlayPassThroughElementProperty, value);
		}
	}

	/// <summary>
	/// タグ編集 Flyout が閉じたときに発生します。
	/// </summary>
	public event EventHandler<EditFlyoutClosedEventArgs>? EditFlyoutClosed;

	private readonly CompositeDisposable _vmSubscriptions = new();
	private bool _isOpeningNewTagDialog;
	private bool _isOpeningTagManager;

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
			this.HideEditFlyout();
			this._vmSubscriptions.Clear();
		};
	}

	/// <summary>
	/// 開いているタグ編集 Flyout を閉じます。
	/// </summary>
	public void HideEditFlyout() {
		if (this.EditTagsFlyout.IsOpen) {
			this.EditTagsFlyout.Hide();
		}
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(TagsDetailViewModel? oldViewModel, TagsDetailViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);

		this.HideEditFlyout();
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
			this._isOpeningTagManager = true;
			try {
				this.HideEditFlyout();
			} finally {
				this._isOpeningTagManager = false;
			}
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

		var wasFlyoutOpen = this.EditTagsFlyout.IsOpen;
		var pendingText = this.ViewModel.Text.Value;
		this._isOpeningNewTagDialog = true;
		try {
			// ContentDialog と Flyout が同時に開いたままにならないよう、先に編集 Flyout を閉じる
			this.HideEditFlyout();

			var dialog = Ioc.Default.GetRequiredService<NewTagDialog>();
			dialog.XamlRoot = this.XamlRoot;
			dialog.ViewModel.TagName.Value = context.TagName;
			var defaultCategory = dialog.ViewModel.TagCategories.FirstOrDefault();
			dialog.ViewModel.SelectedCategory.Value = context.SelectedCategory ?? defaultCategory;

			var result = await ContentDialogGuard.ShowAsync(dialog);
			// ダイアログは作成完了を待ってから閉じるため、ここでは作成済みのタグを参照できる
			if (this.ViewModel is { } currentVm) {
				if (result == ContentDialogResult.Primary && dialog.CreatedTag is { } createdTag) {
					// タグ作成済み。ViewModel に紐付けのみ依頼
					await currentVm.OnNewTagCreated(createdTag);
				} else {
					currentVm.Text.Value = pendingText;
				}
			}
		} finally {
			this._isOpeningNewTagDialog = false;
		}

		if (wasFlyoutOpen
			&& this.IsLoaded
			&& this.XamlRoot is not null
			&& this.EditTagsButton.Visibility == Visibility.Visible
			&& this.ViewModel?.TargetFiles.Value is { Length: > 0 }) {
			this.EditTagsFlyout.ShowAt(this.EditTagsButton);
		}
	}

	/// <summary>
	/// タグ編集 Flyout を開く直前に、クリック透過要素を反映します。
	/// </summary>
	/// <param name="sender">イベント発生元の Flyout。</param>
	/// <param name="e">イベント引数。</param>
	private void EditTagsFlyout_Opening(object? sender, object e) {
		this.EditTagsFlyout.OverlayInputPassThroughElement = this.OverlayPassThroughElement;
	}

	/// <summary>
	/// タグ編集 Flyout が開いたときに、タグ入力欄へフォーカスを移します。
	/// </summary>
	/// <param name="sender">イベント発生元の Flyout。</param>
	/// <param name="e">イベント引数。</param>
	private void EditTagsFlyout_Opened(object? sender, object e) {
		FlyoutFocusHelper.FocusElement(this.TagSuggestBox, () => this.EditTagsFlyout.IsOpen);
	}

	/// <summary>
	/// タグ編集 Flyout が閉じたときに、未確定入力をリセットし、親へ閉鎖を通知します。
	/// </summary>
	/// <param name="sender">イベント発生元の Flyout。</param>
	/// <param name="e">イベント引数。</param>
	private void EditTagsFlyout_Closed(object? sender, object e) {
		if (this._isOpeningNewTagDialog) {
			return;
		}
		this.ViewModel?.ClearInput();
		if (!this._isOpeningTagManager) {
			this.EditFlyoutClosed?.Invoke(this, new EditFlyoutClosedEventArgs(this.EditTagsContent, this.EditTagsButton));
		}
	}

	/// <summary>
	/// クリック透過要素が変更されたときにタグ編集 Flyout へ反映します。
	/// </summary>
	/// <param name="d">対象コントロール。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnOverlayPassThroughElementChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is TagsDetail detail) {
			detail.EditTagsFlyout.OverlayInputPassThroughElement = detail.OverlayPassThroughElement;
		}
	}

	/// <summary>
	/// 候補が出ていないときに Esc を押したら、編集 Flyout を閉じます。
	/// <see cref="AutoSuggestBox"/> は候補が出ていなくても Esc を処理済みにするため、Flyout の標準の閉じる操作まで届きません。
	/// 候補が出ているときは、標準の動作で候補だけを閉じます。
	/// </summary>
	/// <param name="sender">イベント発生元の AutoSuggestBox。</param>
	/// <param name="e">イベント引数。</param>
	private void TagSuggestBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		// 候補を閉じた Esc の押しっぱなしで、続けて Flyout まで閉じないようにする
		if (e.Key != VirtualKey.Escape || e.KeyStatus.WasKeyDown || this.TagSuggestBox.IsSuggestionListOpen) {
			return;
		}
		e.Handled = true;
		this.HideEditFlyout();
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
		this.DispatcherQueue?.TryEnqueue(() => {
			if (this.EditTagsFlyout.IsOpen) {
				this.TagSuggestBox.Focus(FocusState.Programmatic);
			}
		});
	}

	/// <summary>
	/// 編集 Flyout 内のタグチップの削除ボタンが押されたときに、タグを外して入力欄へフォーカスを戻します。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void RemoveTagChipButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: TagDetailItemViewModel item }) {
			this.ViewModel?.RemoveTagCommand.Execute(item.TagPair);
			this.DispatcherQueue?.TryEnqueue(() => {
				if (this.EditTagsFlyout.IsOpen) {
					this.TagSuggestBox.Focus(FocusState.Programmatic);
				}
			});
		}
	}

	/// <summary>
	/// タグチップがダブルタップされたときに、そのタグが付与されたファイルを検索します。Ctrl を押しながらのときは、今の条件に足します。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void TagChip_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		if (sender is FrameworkElement { DataContext: TagDetailItemViewModel item } chip) {
			this.SearchTag(item, chip, e.GetPosition);
		}
	}

	/// <summary>
	/// タグチップにフォーカスがあるときの Enter キーと Ctrl+Enter キーで、ダブルタップと同じ検索を実行します。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="e">イベント引数。</param>
	private void TagChip_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (KeyboardInputHelper.HandleValueSearchKey(e) && sender is FrameworkElement { DataContext: TagDetailItemViewModel item } chip) {
			this.SearchTag(item, chip, null);
		}
	}

	/// <summary>
	/// Ctrl キーの状態に合わせて、タグだけで検索するか、今の条件に足します。
	/// </summary>
	/// <param name="item">検索するタグ。</param>
	/// <param name="anchor">足す行を選ぶメニューの表示基準となる要素。</param>
	/// <param name="getPosition">足す行を選ぶメニューの位置を取得する処理。キーボード操作のように位置がない場合は <c>null</c>。</param>
	private void SearchTag(TagDetailItemViewModel item, FrameworkElement anchor, Func<UIElement, Point>? getPosition) {
		if (this.ViewModel is { } vm) {
			ValueSearchHelper.Apply(anchor, getPosition, vm.SearchConditionManagerViewModel, addTo => vm.SearchByTag(item.Tag, addTo));
		}
	}

	/// <summary>
	/// タグチップ上でコンテキストメニューが要求されたときに、検索の項目を入れて、アタッチされたメニューを表示します。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <param name="args">イベント引数。</param>
	private void TagChip_ContextRequested(UIElement sender, ContextRequestedEventArgs args) {
		if (sender is not FrameworkElement element || FlyoutBase.GetAttachedFlyout(element) is not MenuFlyout flyout) {
			return;
		}
		if (this.ViewModel is { } vm && element.DataContext is TagDetailItemViewModel item) {
			ValueSearchHelper.SetMenuItems(flyout, vm.SearchConditionManagerViewModel, addTo => vm.SearchByTag(item.Tag, addTo));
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