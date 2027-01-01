using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.WinUI;
using CommunityToolkit.WinUI.Controls;

using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.CustomProperties;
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
	/// 行の検索欄に表示する検索条件の一覧の添付プロパティ。
	/// </summary>
	/// <remarks>
	/// TokenizingTextBox は、渡された一覧を自前の一覧で包み直して ItemsSource に入れ直す。そのため ItemsSource に直接
	/// x:Bind すると、バインドが評価し直されるたびに（同じ一覧でも）中身が作り直される。行のデータコンテキストの変更通知は
	/// 検索欄の配置を計算している途中にも届くため、作り直しが「Child collection must not be modified during measure or arrange.」で
	/// 途中まで進んで失敗し、次に検索欄の配置が計算されたとき（ウィンドウの幅を縮めたときや、狭い幅でツールバーを下の行へ移したときなど）に
	/// 「Element is already the child of another element.」でアプリが終了する。
	/// このプロパティは渡された一覧をそのまま覚えているので、一覧が実際に変わったときだけ ItemsSource を設定する。
	/// </remarks>
	public static readonly DependencyProperty TokenItemsProperty =
		DependencyProperty.RegisterAttached(
			"TokenItems",
			typeof(object),
			typeof(SearchConditionManagerView),
			new PropertyMetadata(null, OnTokenItemsChanged));

	/// <summary>
	/// 行の検索欄に表示する検索条件の一覧を取得します。
	/// </summary>
	/// <param name="element">行の検索欄。</param>
	/// <returns>検索条件の一覧。</returns>
	public static object? GetTokenItems(DependencyObject element) {
		return element.GetValue(TokenItemsProperty);
	}

	/// <summary>
	/// 行の検索欄に表示する検索条件の一覧を設定します。
	/// </summary>
	/// <param name="element">行の検索欄。</param>
	/// <param name="value">検索条件の一覧。</param>
	public static void SetTokenItems(DependencyObject element, object? value) {
		element.SetValue(TokenItemsProperty, value);
	}

	/// <summary>
	/// <see cref="TokenItemsProperty"/> の変更時に、検索欄の ItemsSource を差し替えます。
	/// </summary>
	/// <param name="d">行の検索欄。</param>
	/// <param name="e">変更内容。</param>
	private static void OnTokenItemsChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is TokenizingTextBox box) {
			box.ItemsSource = e.NewValue;
		}
	}

	private readonly IStringProvider _stringProvider;
	private bool _isDialogOpen;

	/// <summary>
	/// <see cref="SearchConditionManagerView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public SearchConditionManagerView() {
		this.InitializeComponent();
		this._stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		// キーボードの戻る・進むキーは XAML の文字列からは VirtualKey に変換できないため、ここで追加する
		var goBackAccelerator = new KeyboardAccelerator { Key = VirtualKey.GoBack };
		goBackAccelerator.Invoked += this.GoBackAccelerator_Invoked;
		this.RootGrid.KeyboardAccelerators.Add(goBackAccelerator);

		var goForwardAccelerator = new KeyboardAccelerator { Key = VirtualKey.GoForward };
		goForwardAccelerator.Invoked += this.GoForwardAccelerator_Invoked;
		this.RootGrid.KeyboardAccelerators.Add(goForwardAccelerator);
	}

	/// <summary>
	/// 行の検索欄が表示されたときに、サジェスト候補とレイアウト崩れの回避策をつなぎます。
	/// </summary>
	/// <param name="sender">行の検索欄。</param>
	/// <param name="e">イベント引数。</param>
	private void TokenizingTextBox_Loaded(object sender, RoutedEventArgs e) {
		if (sender is not TokenizingTextBox box || this.ViewModel == null) {
			return;
		}
		box.SuggestedItemsSource = this.ViewModel.FilteredSearchConditionCandidates;
		if (!this._hookedBoxes.TryGetValue(box, out _)) {
			this._hookedBoxes.Add(box, new object());
			box.Items.VectorChanged += (_, args) => FixPlaceholderLayout(box, args);
			// 入力欄がクリックを処理済みにするため、処理済みのものも受け取る
			box.AddHandler(TappedEvent, new TappedEventHandler(this.TokenizingTextBox_Tapped), true);
		}
		if (ReferenceEquals(box.DataContext, this._rowToFocus)) {
			this._rowToFocus = null;
			this.FocusInput(box);
		}
	}

	/// <summary>イベントをつないだ行の検索欄（行の再利用で二重につながないため）</summary>
	private readonly ConditionalWeakTable<TokenizingTextBox, object> _hookedBoxes = new();

	/// <summary>表示されたらフォーカスする行（「＋ OR」で追加した行）</summary>
	private SearchConditionRowViewModel? _rowToFocus;

	/// <summary>
	/// トークンが外されたときに、入力欄のレイアウト崩れを防ぎます。
	/// </summary>
	/// <remarks>
	/// トークンを外して入力欄だけになりプレースホルダーが表示されると、入力欄の内部レイアウトが更新されず、
	/// 入力欄の中の部品が右端からずれることがある（WinUI 側の不具合）。ツールキットの TokenizingTextBox は
	/// 自身でトークンを削除したときだけこの回避策を実行するが、本アプリは削除をキャンセルして ViewModel 経由で
	/// 外しているため実行されない。そこで同じ回避策（プレースホルダーの表示を一度切り替える）をここで行う。
	/// </remarks>
	/// <param name="box">行の検索欄。</param>
	/// <param name="args">変更内容。</param>
	private static void FixPlaceholderLayout(TokenizingTextBox box, IVectorChangedEventArgs args) {
		if (args.CollectionChange is not (CollectionChange.ItemRemoved or CollectionChange.Reset)) {
			return;
		}
		var placeholder = box.FindDescendants()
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
	/// 検索欄の入力用テキストボックスにフォーカスします。何も入力していなければ、最近使った条件を候補に出します。
	/// </summary>
	/// <param name="box">行の検索欄。</param>
	/// <returns>フォーカスできた場合は true。</returns>
	private bool FocusInput(TokenizingTextBox box) {
		// TokenizingTextBox は末尾の項目が新しい条件を入力するテキストボックスになっている
		var inputBox = box.FindDescendants().OfType<TextBox>().LastOrDefault();
		if (inputBox?.Focus(FocusState.Keyboard) != true) {
			return false;
		}
		this.ShowRecentConditions(box, inputBox);
		return true;
	}

	/// <summary>
	/// 検索欄のクリック: 何も入力していなければ、最近使った条件を候補に出します。
	/// </summary>
	/// <param name="sender">行の検索欄。</param>
	/// <param name="e">イベント引数。</param>
	private void TokenizingTextBox_Tapped(object sender, TappedRoutedEventArgs e) {
		if (sender is TokenizingTextBox box
			&& e.OriginalSource is DependencyObject source
			&& (source as TextBox ?? source.FindAscendant<TextBox>()) is { } inputBox) {
			this.ShowRecentConditions(box, inputBox);
		}
	}

	/// <summary>
	/// 何も入力していなければ、最近使った条件を候補に出します。
	/// </summary>
	/// <param name="box">行の検索欄。</param>
	/// <param name="inputBox">検索欄の中の、入力用テキストボックス。</param>
	private void ShowRecentConditions(TokenizingTextBox box, TextBox inputBox) {
		if (this.ViewModel is not { } viewModel
			|| !string.IsNullOrEmpty(inputBox.Text)
			|| inputBox.FindAscendant<AutoSuggestBox>() is not { } suggestBox) {
			return;
		}
		// 候補の出る入力欄は TokenizingTextBox の中で作られ、XAML から指定できないため、候補を出す前に付ける
		ScrollEdgeShadow.SetIsEnabled(suggestBox, true);
		viewModel.RefreshSearchTokenCandidates(string.Empty, GetRow(box));
		if (viewModel.FilteredSearchConditionCandidates.Count > 0) {
			suggestBox.IsSuggestionListOpen = true;
		}
	}

	/// <summary>
	/// Ctrl+F: 先頭の行の検索欄にフォーカスします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void FocusSearchAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		var firstBox = this.FindDescendants().OfType<TokenizingTextBox>().FirstOrDefault();
		if (firstBox != null && this.FocusInput(firstBox)) {
			args.Handled = true;
		}
	}

	/// <summary>
	/// 戻る・進むのキーボードショートカットを今受け付けてよいかどうかを判定します。
	/// アンロード中、または全画面表示・ダイアログ・メニュー等のポップアップ表示中は対象外とします。
	/// </summary>
	/// <returns>ショートカットを受け付けてよい場合は <c>true</c>。</returns>
	private bool CanHandleNavigationShortcut() {
		if (!this.IsLoaded || this.XamlRoot is not { } xamlRoot) {
			return false;
		}
		foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(xamlRoot)) {
			if (popup.Child is not ToolTip) {
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// Alt+← / 戻るキー: 検索条件の履歴を 1 つ戻ります。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void GoBackAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		if (!this.CanHandleNavigationShortcut()) {
			return;
		}
		if (this.ViewModel?.GoBackCommand is { } command && command.CanExecute()) {
			command.Execute(Unit.Default);
			args.Handled = true;
		}
	}

	/// <summary>
	/// Alt+→ / 進むキー: 検索条件の履歴を 1 つ進みます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void GoForwardAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		if (!this.CanHandleNavigationShortcut()) {
			return;
		}
		if (this.ViewModel?.GoForwardCommand is { } command && command.CanExecute()) {
			command.Execute(Unit.Default);
			args.Handled = true;
		}
	}

	/// <summary>
	/// 「＋ OR」: 行を追加し、その行の検索欄にフォーカスします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void AddOrRowButton_Click(object sender, RoutedEventArgs e) {
		if (this.ViewModel == null) {
			return;
		}
		var row = this.ViewModel.AddOrRow();
		var box = this.FindDescendants().OfType<TokenizingTextBox>().FirstOrDefault(x => ReferenceEquals(x.DataContext, row));
		if (box == null || !this.FocusInput(box)) {
			// まだ表示されていない行は、表示されたときにフォーカスする
			this._rowToFocus = row;
		}
	}

	/// <summary>
	/// 行の削除ボタン: その行を条件ごと削除します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void RemoveRowButton_Click(object sender, RoutedEventArgs e) {
		if ((sender as FrameworkElement)?.DataContext is SearchConditionRowViewModel row) {
			this.ViewModel?.RemoveRow(row);
		}
	}

	/// <summary>
	/// トークンが表示されたときに、右クリックメニューを本アプリのメニュー（除外の切り替え・削除）に差し替えます。
	/// </summary>
	/// <remarks>
	/// ツールキットの TokenizingTextBox は、トークンの入れ物（TokenizingTextBoxItem）ごとに英語固定の「Remove / Select all」の
	/// メニューを ContextFlyout に設定し、右クリック（RightTapped）でそれを開く。トークンの中身で ContextRequested を処理しても
	/// その後にツールキットのメニューが開いてしまうため、入れ物の ContextFlyout そのものを差し替える。
	/// トークンの並びは仮想化しない WrapPanel のため入れ物は再利用されず、表示時に差し替えれば足りる。
	/// </remarks>
	/// <param name="sender">トークンの中身。</param>
	/// <param name="e">イベント引数。</param>
	private void Token_Loaded(object sender, RoutedEventArgs e) {
		if ((sender as FrameworkElement)?.FindAscendant<TokenizingTextBoxItem>() is not { } container) {
			return;
		}
		var flyout = new MenuFlyout();
		// 除外を切り替えると条件が置き換わるため、メニューは開くたびにその時点の条件から作る
		flyout.Opening += (_, _) => this.BuildTokenMenu(flyout, container);
		container.ContextFlyout = flyout;
	}

	/// <summary>
	/// トークンの右クリックメニューの項目を作ります。除外に切り替えられる条件なら除外の切り替えを、どの条件にも削除を出します。
	/// </summary>
	/// <param name="flyout">トークンの右クリックメニュー。</param>
	/// <param name="container">トークンの入れ物。</param>
	private void BuildTokenMenu(MenuFlyout flyout, TokenizingTextBoxItem container) {
		flyout.Items.Clear();
		if (container.Content is not SearchConditionViewModel condition) {
			return;
		}
		if (condition.CanToggleExcluded) {
			var toggleItem = new MenuFlyoutItem {
				Text = condition.ToggleExcludedText,
				Icon = new FontIcon { Glyph = "\uE738" },
			};
			toggleItem.Click += (_, _) => this.ViewModel?.ToggleExcluded(condition);
			flyout.Items.Add(toggleItem);
		}
		var removeItem = new MenuFlyoutItem {
			Text = this._stringProvider.GetString("SearchToken_Remove"),
			Icon = new FontIcon { Glyph = "\uE711" },
		};
		removeItem.Click += (_, _) => {
			// キーボードでの削除と同じく、選択からも外しておく（TokenizingTextBox_TokenItemRemoving を参照）
			container.FindAscendant<TokenizingTextBox>()?.SelectedItems.Remove(condition);
			this.ViewModel?.RemoveCondition(condition);
		};
		flyout.Items.Add(removeItem);
	}

	/// <summary>
	/// イベント発生元の行の検索欄から、その行を取得します。
	/// </summary>
	/// <param name="sender">行の検索欄。</param>
	/// <returns>行。見つからなければ null。</returns>
	private static SearchConditionRowViewModel? GetRow(object? sender) {
		return (sender as FrameworkElement)?.DataContext as SearchConditionRowViewModel;
	}

	private void TokenizingTextBox_TokenItemAdding(TokenizingTextBox sender, TokenItemAddingEventArgs args) {
		args.Cancel = true;
		if (!string.IsNullOrWhiteSpace(args.TokenText)) {
			this.ViewModel?.AddWordCondition(args.TokenText, GetRow(sender));
		}
		this.ViewModel?.ClearSearchTokenCandidates();
	}

	/// <summary>
	/// トークンの削除: 検索欄からは直接消さず、ViewModel 経由で検索条件から外します。
	/// </summary>
	/// <remarks>
	/// Backspace・Delete・Ctrl+X での削除は、ツールキットが「選択中のトークンがなくなるまで削除を繰り返す」ため、
	/// 削除をキャンセルしたトークンが選択されたままだと無限に繰り返して固まる。そこで選択からも外しておく。
	/// トークンの間の入力欄（検索条件ではない項目）はツールキット自身に消させる。
	/// </remarks>
	/// <param name="sender">行の検索欄。</param>
	/// <param name="args">イベント引数。</param>
	private void TokenizingTextBox_TokenItemRemoving(TokenizingTextBox sender, TokenItemRemovingEventArgs args) {
		if (args.Item is not SearchConditionViewModel condition) {
			return;
		}
		args.Cancel = true;
		sender.SelectedItems.Remove(condition);
		this.ViewModel?.RemoveCondition(condition);
	}

	/// <summary>
	/// 入力の変更: 候補を絞り込みます。日本語・中国語の IME で入力される区切り（「、」「，」など）は、
	/// 半角の「,」と同じように区切りまでの単語を条件にします（ツールキットの区切りは 1 種類しか指定できないため）。
	/// </summary>
	/// <param name="sender">入力中の検索欄。</param>
	/// <param name="args">イベント引数。</param>
	private void TokenizingTextBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) {
		if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput || this.ViewModel is not { } viewModel) {
			return;
		}
		ScrollEdgeShadow.SetIsEnabled(sender, true);
		// sender は TokenizingTextBox の中の入力欄なので、親の TokenizingTextBox から行を取得する
		var row = GetRow(sender.FindAscendant<TokenizingTextBox>());
		if (viewModel.TryAddDelimitedWordConditions(sender.Text, row, out var remainder)) {
			sender.Text = remainder;
			if (string.IsNullOrEmpty(remainder)) {
				// 続けて入力している途中なので、最近使った条件は出さない
				viewModel.ClearSearchTokenCandidates();
				return;
			}
		}
		viewModel.RefreshSearchTokenCandidates(sender.Text, row);
		// 候補は前の一覧に足し引きして更新しているため、上に足された候補が隠れないように先頭へ戻す
		SuggestionListHelper.ScrollToTop(sender);
	}

	private void TokenizingTextBox_TokenItemAdded(TokenizingTextBox sender, object args) {
		this.ViewModel?.ClearSearchTokenCandidates();
		// サジェストから prop. スタブが選択された場合は、未確定のスタブを除去してから
		// 比較ダイアログを表示し、確定された PropertySearchCondition を追加する。
		if (this.ViewModel?.TryGetUnconfiguredPropertyDescriptor(args, out var stub, out var descriptor) == true) {
			_ = this.ShowPropertyComparisonDialogAsync(stub, descriptor);
			return;
		}
		if (this.ViewModel?.TryGetUnconfiguredCustomPropertyStub(args, out var customPropertyStub, out var definition) == true) {
			_ = this.ShowCustomPropertyComparisonDialogAsync(customPropertyStub, definition);
			return;
		}
		if (this.ViewModel?.TryGetUnconfiguredMetadataStub(args, out var metadataStub) == true) {
			_ = this.ShowMetadataComparisonDialogAsync(metadataStub);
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

	/// <summary>
	/// カスタムプロパティ検索条件の比較ダイアログを非同期に表示し、ユーザーの確定内容で条件を更新します。
	/// </summary>
	/// <param name="stub">サジェストから追加された未確定条件スタブ。</param>
	/// <param name="definition">対象のカスタムプロパティの設定。</param>
	private async Task ShowCustomPropertyComparisonDialogAsync(CustomPropertySearchCondition stub, CustomPropertyDefinition definition) {
		try {
			var dialog = Ioc.Default.GetRequiredService<CustomPropertyComparisonDialog>();
			dialog.XamlRoot = this.XamlRoot;
			dialog.Initialize(definition);
			var result = await ContentDialogGuard.ShowAsync(dialog);
			if (result != ContentDialogResult.Primary) {
				this.ViewModel?.RemoveCondition(stub);
				return;
			}
			this.ViewModel?.ConfigureCustomPropertyCondition(stub, dialog.SelectedOperator, dialog.SelectedValue);
		} catch (Exception ex) {
			Log.Error(ex, "カスタムプロパティの比較ダイアログの表示中にエラーが発生しました。");
		}
	}

	/// <summary>
	/// メタデータ検索条件の比較ダイアログを非同期に表示し、ユーザーの確定内容で条件を更新します。
	/// </summary>
	/// <param name="stub">サジェストから追加された未確定条件スタブ。</param>
	private async Task ShowMetadataComparisonDialogAsync(ISearchCondition stub) {
		try {
			var dialog = Ioc.Default.GetRequiredService<MetadataComparisonDialog>();
			dialog.XamlRoot = this.XamlRoot;
			dialog.Initialize();
			var result = await ContentDialogGuard.ShowAsync(dialog);
			if (result != ContentDialogResult.Primary) {
				this.ViewModel?.RemoveCondition(stub);
				return;
			}
			this.ViewModel?.ConfigureMetadataCondition(stub, dialog.ConfirmedKey, dialog.SelectedOperator, dialog.SelectedValue);
		} catch (Exception ex) {
			Log.Error(ex, "メタデータ検索ダイアログの表示中にエラーが発生しました。");
		}
	}

	private void TokenizingTextBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) {
		this.ViewModel?.RefreshCommand.Execute(Unit.Default);
	}

	/// <summary>
	/// 検索ボタン: 入力中でまだ条件になっていない単語を各行の条件に加えてから、全部の行の条件で検索し直します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void SearchButton_Click(object sender, RoutedEventArgs e) {
		if (this.ViewModel is not { } viewModel) {
			return;
		}
		foreach (var box in this.FindDescendants().OfType<TokenizingTextBox>().ToArray()) {
			var text = box.Text;
			if (string.IsNullOrWhiteSpace(text)) {
				continue;
			}
			box.Text = string.Empty;
			viewModel.AddWordCondition(text, GetRow(box));
		}
		viewModel.RefreshCommand.Execute(Unit.Default);
	}

	/// <summary>
	/// 行が先頭かどうかに応じて、左端の検索ボタンと右端の保存ボタンの分の余白を含めた検索欄のパディングを返します。
	/// 2 行目以降は、左端に何も置かないが、条件の位置を先頭の行とそろえる。
	/// </summary>
	/// <param name="isFirst">先頭の行かどうか。</param>
	/// <returns>検索欄に適用するパディング。</returns>
	public static Thickness GetTextBoxPadding(bool isFirst) {
		return isFirst ? new Thickness(36, 2, 36, 2) : new Thickness(36, 2, 4, 2);
	}

	/// <summary>
	/// お気に入りだけを表示する切り替えのハートを返します。表示しているあいだは塗りつぶします。
	/// </summary>
	/// <param name="isFavoritesOnly">お気に入りだけを表示しているかどうか。</param>
	/// <returns>アイコンのグリフ。</returns>
	public static string GetFavoriteGlyph(bool isFavoritesOnly) {
		return isFavoritesOnly ? "\uEB52" : "\uEB51";
	}

	/// <summary>
	/// 現在の検索条件をスマートアルバムとして保存するボタンのクリックを処理します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private async void SaveAsSmartAlbumButton_Click(object sender, RoutedEventArgs e) {
		await UiActionHelper.RunSafelyAsync(this.SaveAsSmartAlbumAsync, "スマートアルバムの保存");
	}

	/// <summary>
	/// スマートアルバム作成ダイアログを表示し、現在の検索条件を保存します。
	/// </summary>
	private async Task SaveAsSmartAlbumAsync() {
		if (this.ViewModel is not { HasSearchConditionsToSave.Value: true } vm || this.XamlRoot is null || this._isDialogOpen) {
			return;
		}
		this._isDialogOpen = true;
		try {
			await SmartAlbumDialogHelper.ShowCreateDialogAsync(
				this.XamlRoot,
				this._stringProvider,
				vm.SaveCurrentSearchAsSmartAlbumAsync);
		} finally {
			this._isDialogOpen = false;
		}
	}
}

/// <summary>
/// 検索条件マネージャ View の基底コントロール。
/// </summary>
public abstract class SearchConditionManagerViewUserControl : UserControlBase<SearchConditionManagerViewModel>;