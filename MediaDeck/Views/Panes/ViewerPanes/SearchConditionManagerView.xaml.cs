using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.WinUI;
using CommunityToolkit.WinUI.Controls;

using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Dialogs;

using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Serilog;
using Windows.Foundation.Collections;
using Windows.System;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// 検索条件マネージャの View 実装。
/// </summary>
public sealed partial class SearchConditionManagerView {
	/// <summary>
	/// <see cref="SearchConditionManagerView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public SearchConditionManagerView() {
		this.InitializeComponent();
		this.SearchBox.Items.VectorChanged += this.SearchBoxItems_VectorChanged;
		// キーボードの戻る・進むキーは XAML の文字列からは VirtualKey に変換できないため、ここで追加する
		this.GoBackButton.KeyboardAccelerators.Add(new KeyboardAccelerator { Key = VirtualKey.GoBack });
		this.GoForwardButton.KeyboardAccelerators.Add(new KeyboardAccelerator { Key = VirtualKey.GoForward });
	}

	/// <summary>
	/// トークンが外されたときに、入力欄のレイアウト崩れを防ぎます。
	/// </summary>
	/// <remarks>
	/// トークンを外して入力欄だけになりプレースホルダーが表示されると、入力欄の内部レイアウトが更新されず、
	/// 虫眼鏡アイコンが右端からずれることがある（WinUI 側の不具合）。ツールキットの TokenizingTextBox は
	/// 自身でトークンを削除したときだけこの回避策を実行するが、本アプリは削除をキャンセルして ViewModel 経由で
	/// 外しているため実行されない。そこで同じ回避策（プレースホルダーの表示を一度切り替える）をここで行う。
	/// </remarks>
	/// <param name="sender">トークンのコレクション。</param>
	/// <param name="args">変更内容。</param>
	private void SearchBoxItems_VectorChanged(IObservableVector<object> sender, IVectorChangedEventArgs args) {
		if (args.CollectionChange is not (CollectionChange.ItemRemoved or CollectionChange.Reset)) {
			return;
		}
		var placeholder = this.SearchBox.FindDescendants()
			.OfType<FrameworkElement>()
			.LastOrDefault(x => x.Name == "PlaceholderTextContentPresenter");
		if (placeholder?.Visibility != Visibility.Visible) {
			return;
		}
		placeholder.Visibility = Visibility.Collapsed;

		// 描画が 1 回走った後に表示を戻す（利用者には見えない）
		void OnRendering(object? s, object e) {
			CompositionTarget.Rendering -= OnRendering;
			placeholder.Visibility = Visibility.Visible;
		}
		CompositionTarget.Rendering += OnRendering;
	}

	/// <summary>
	/// Ctrl+F: 検索欄の入力用テキストボックスにフォーカスします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void FocusSearchAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		// TokenizingTextBox は末尾の項目が新しい条件を入力するテキストボックスになっている
		var inputBox = this.SearchBox.FindDescendants().OfType<TextBox>().LastOrDefault();
		if (inputBox?.Focus(FocusState.Keyboard) == true) {
			args.Handled = true;
		}
	}

	private void TokenizingTextBox_TokenItemAdding(TokenizingTextBox sender, TokenItemAddingEventArgs args) {
		args.Cancel = true;
		if (!string.IsNullOrWhiteSpace(args.TokenText)) {
			this.ViewModel?.AddWordCondition(args.TokenText);
		}
	}

	private void TokenizingTextBox_TokenItemRemoving(TokenizingTextBox sender, TokenItemRemovingEventArgs args) {
		args.Cancel = true;
		if (args.Item is not SearchConditionViewModel condition) {
			return;
		}
		this.ViewModel?.RemoveCondition(condition);
	}

	private void TokenizingTextBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) {
		if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) {
			return;
		}
		this.ViewModel?.RefreshSearchTokenCandidates(sender.Text);
	}

	private void TokenizingTextBox_TokenItemAdded(TokenizingTextBox sender, object args) {
		// サジェストから prop. スタブが選択された場合は、未確定のスタブを除去してから
		// 比較ダイアログを表示し、確定された PropertySearchCondition を追加する。
		if (this.ViewModel?.TryGetUnconfiguredPropertyDescriptor(args, out var stub, out var descriptor) == true) {
			_ = this.ShowPropertyComparisonDialogAsync(stub, descriptor);
			return;
		}
		this.ViewModel?.NotifySearchConditionChanged();
	}

	/// <summary>
	/// プロパティ検索条件の比較ダイアログを非同期に表示し、ユーザーの確定内容で条件を更新します。
	/// </summary>
	/// <param name="stub">サジェストから追加された未確定条件スタブ。</param>
	/// <param name="descriptor">対象プロパティの記述子。</param>
	private async Task ShowPropertyComparisonDialogAsync(ISearchCondition stub, MediaItemPropertyDescriptor descriptor) {
		try {
			var dialog = Ioc.Default.GetRequiredService<PropertyComparisonDialog>();
			dialog.XamlRoot = this.XamlRoot;
			dialog.Initialize(descriptor);
			var result = await ContentDialogGuard.ShowAsync(dialog);
			if (result != ContentDialogResult.Primary) {
				this.ViewModel?.RemoveCondition(stub);
				return;
			}
			this.ViewModel?.ConfigurePropertyCondition(stub, descriptor.Name, dialog.SelectedOperator, dialog.SelectedValue);
		} catch (Exception ex) {
			Log.Error(ex, "プロパティ比較ダイアログの表示中にエラーが発生しました。");
		}
	}

	private void TokenizingTextBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) {
		this.ViewModel?.RefreshCommand.Execute(Unit.Default);
	}
}

/// <summary>
/// 検索条件マネージャ View の基底コントロール。
/// </summary>
public abstract class SearchConditionManagerViewUserControl : UserControlBase<SearchConditionManagerViewModel>;