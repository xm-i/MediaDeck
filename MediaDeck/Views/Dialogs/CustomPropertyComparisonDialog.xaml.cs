using System.Threading.Tasks;
using CommunityToolkit.WinUI;
using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Dialogs;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.Views.Dialogs;

/// <summary>
/// カスタムプロパティの検索条件（演算子と比べる値）を決めるダイアログ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class CustomPropertyComparisonDialog : ContentDialog {
	/// <summary>
	/// ViewModel を取得します。
	/// </summary>
	public CustomPropertyComparisonDialogViewModel ViewModel {
		get;
	}

	private readonly CompositeDisposable _disposable = new();
	private bool _isOpened;

	/// <summary>
	/// <see cref="CustomPropertyComparisonDialog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">ダイアログの ViewModel。</param>
	/// <param name="configStore">テーマを決めるための設定ストア。</param>
	public CustomPropertyComparisonDialog(CustomPropertyComparisonDialogViewModel viewModel, IConfigStore configStore) {
		this.ViewModel = viewModel;
		this.InitializeComponent();

		ThemeHelper.BindTheme(this, configStore, this._disposable);

		this.PrimaryButtonClick += this.OnPrimaryButtonClick;
		this.Opened += (_, _) => {
			this._isOpened = true;
			this.FocusValueInput();
			this.TryOpenSuggestions();
		};
		this.Closed += (_, _) => {
			this._isOpened = false;
			// AutoSuggestBox のポップアップ破棄と競合しないよう、破棄を遅らせる
			var dispatcherQueue = this.DispatcherQueue;
			if (dispatcherQueue is null || !dispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => {
				this.ViewModel.Dispose();
				this._disposable.Dispose();
			})) {
				this.ViewModel.Dispose();
				this._disposable.Dispose();
			}
		};
	}

	/// <summary>
	/// 検索するカスタムプロパティを決めます。表示する前に呼び出してください。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定。</param>
	public void Initialize(CustomPropertyDefinition definition) {
		this.ViewModel.Initialize(definition);
		if (this.ViewModel.IsTextInput) {
			_ = this.LoadValueSuggestionsAsync();
		}
	}

	/// <summary>
	/// 確定した演算子を取得します。
	/// </summary>
	public CustomPropertySearchOperator SelectedOperator {
		get {
			return this.ViewModel.ConfirmedOperator;
		}
	}

	/// <summary>
	/// 確定した比べる値を取得します。
	/// </summary>
	public string SelectedValue {
		get {
			return this.ViewModel.ConfirmedValue;
		}
	}

	/// <summary>
	/// 値候補を非同期に読み込み、ダイアログ表示完了後であれば候補一覧を開きます。
	/// </summary>
	private async Task LoadValueSuggestionsAsync() {
		await this.ViewModel.LoadValueSuggestionsAsync();
		this.TryOpenSuggestions();
	}

	private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) {
		if (!this.ViewModel.TryConfirm(out var errorMessage)) {
			args.Cancel = true;
			this.ErrorText.Text = errorMessage ?? string.Empty;
			this.ErrorText.Visibility = Visibility.Visible;
		}
	}

	/// <summary>
	/// 開いてすぐ入力できるように、比べる値の入力欄へフォーカスを移します。
	/// </summary>
	private void FocusValueInput() {
		Control input = this.ViewModel.IsTextInput
			? this.ValueSuggestBox
			: this.ViewModel.IsNumberInput
				? this.ValueNumberTextBox
				: this.ViewModel.IsDateInput ? this.ValueDatePicker : this.ValueComboBox;
		input.Focus(FocusState.Programmatic);
	}

	/// <summary>
	/// 閉じているコンボボックスで Enter を押したときに、一覧を開かず OK ボタンを押します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void ComboBox_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (sender is not ComboBox { IsDropDownOpen: false }
			|| !KeyboardInputHelper.IsPlainEnter(e)) {
			return;
		}
		e.Handled = true;
		this.InvokePrimaryButton();
	}

	/// <summary>
	/// 既定のボタン（OK）を押したことにします。
	/// </summary>
	private void InvokePrimaryButton() {
		if (this.GetTemplateChild("PrimaryButton") is Button primaryButton) {
			new ButtonAutomationPeer(primaryButton).Invoke();
		}
	}

	/// <summary>
	/// 値入力欄がフォーカスを受けたときに、表示完了後であれば候補一覧を開きます。
	/// </summary>
	/// <param name="sender">イベント発生元の入力欄。</param>
	/// <param name="e">イベント引数。</param>
	private void ValueSuggestBox_GotFocus(object sender, RoutedEventArgs e) {
		if (this._isOpened) {
			this.TryOpenSuggestions();
		}
	}

	/// <summary>
	/// 値入力欄のテキスト変更時に、ユーザー直接入力のみ候補を再絞り込みします。
	/// </summary>
	/// <param name="sender">イベント発生元の AutoSuggestBox。</param>
	/// <param name="args">テキスト変更イベント引数。</param>
	private void ValueSuggestBox_TextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) {
		// 矢印キーでの候補選択によるテキスト変更では候補を絞り込まない
		if (args.Reason == AutoSuggestionBoxTextChangeReason.UserInput) {
			this.ViewModel.UpdateValueFilter(sender.Text);
			SuggestionListHelper.ScrollToTop(sender);
		}
	}

	/// <summary>
	/// 値入力欄で Enter が押されたときに、自由入力であれば OK を押したことにします。
	/// 候補を選んだ Enter ではダイアログを閉じません。
	/// </summary>
	/// <param name="sender">イベント発生元の AutoSuggestBox。</param>
	/// <param name="args">クエリ確定イベント引数。</param>
	private void ValueSuggestBox_QuerySubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) {
		if (args.ChosenSuggestion is not null) {
			return;
		}
		this.InvokePrimaryButton();
	}

	/// <summary>
	/// ダイアログ表示完了後かつ入力欄が表示中・未入力・フォーカス中の場合に、候補一覧を開きます。
	/// </summary>
	private void TryOpenSuggestions() {
		if (!this._isOpened
			|| !this.ViewModel.IsTextInput
			|| !this.ViewModel.NeedsValue.Value
			|| this.ViewModel.ValueSuggestions.Value.Count == 0
			|| !string.IsNullOrEmpty(this.ValueSuggestBox.Text)
			|| this.XamlRoot is null) {
			return;
		}
		var focused = FocusManager.GetFocusedElement(this.XamlRoot) as DependencyObject;
		if (!ReferenceEquals(focused, this.ValueSuggestBox) && focused?.FindAscendant<AutoSuggestBox>() != this.ValueSuggestBox) {
			return;
		}
		// 閉じているのに開いたことになっている場合があるため、一度閉じてから開く
		this.ValueSuggestBox.IsSuggestionListOpen = false;
		this.ValueSuggestBox.IsSuggestionListOpen = true;
	}
}