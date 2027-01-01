using System.Globalization;
using System.Threading.Tasks;
using CommunityToolkit.WinUI;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.Files.SearchConditions;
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
/// <c>prop.&lt;Name&gt;</c> 検索候補が選択された際に表示される、比較演算子と値を入力するダイアログ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class PropertyComparisonDialog : ContentDialog {

	/// <summary>ダイアログの ViewModel を取得します。</summary>
	public PropertyComparisonDialogViewModel ViewModel {
		get;
	}

	private readonly CompositeDisposable _disposable = new();
	private AutoSuggestBox? _valueSuggestBox;
	private bool _isOpened;

	/// <summary>
	/// <see cref="PropertyComparisonDialog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">ダイアログ ViewModel。</param>
	/// <param name="configStore">設定ストア。</param>
	public PropertyComparisonDialog(PropertyComparisonDialogViewModel viewModel, IConfigStore configStore) {
		this.ViewModel = viewModel;
		this.InitializeComponent();

		ThemeHelper.BindTheme(this, configStore, this._disposable);

		this.PrimaryButtonClick += this.OnPrimaryButtonClick;
		this.Opened += (_, _) => {
			this._isOpened = true;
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
	/// 対象プロパティの記述情報を受け取ってダイアログを初期化します。
	/// </summary>
	/// <param name="descriptor">プロパティ記述情報。</param>
	public void Initialize(MediaItemPropertyDescriptor descriptor) {
		this.ViewModel.Initialize(descriptor);
		if (this.ViewModel.SupportsValueSuggestions) {
			_ = this.LoadValueSuggestionsAsync();
		}
	}

	/// <summary>確定後の比較演算子。</summary>
	public SearchTypeComparison SelectedOperator {
		get {
			return this.ViewModel.ConfirmedOperator;
		}
	}

	/// <summary>確定後の入力値。</summary>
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
		this.CommitPendingNumberInput();
		if (!this.ViewModel.TryConfirm(out var errorMessage)) {
			args.Cancel = true;
			this.ShowError(errorMessage ?? string.Empty);
		}
	}

	/// <summary>
	/// NumberBox に入力中でまだ確定していない数値を ViewModel に反映します。
	/// </summary>
	/// <remarks>
	/// NumberBox は Enter やフォーカス移動で入力を確定して Value を更新するが、ダイアログでは Enter が先に
	/// 既定ボタン（OK）の押下として処理されるため、入力中の数値が反映されないまま初期値 0 で確定されていた。
	/// そこで OK の処理の前に、入力欄の文字列を自分で数値に変換して反映する。
	/// </remarks>
	private void CommitPendingNumberInput() {
		var numberBox = this.ContentRoot.FindDescendant<NumberBox>();
		var text = numberBox?.FindDescendant<TextBox>()?.Text;
		if (string.IsNullOrWhiteSpace(text)) {
			return;
		}
		// 地域設定によって "1.5" が桁区切りとして 15 と読まれないよう、ファイルサイズの入力と同じ規則で小数点を判定する
		var normalized = DecimalSeparatorNormalizer.Normalize(text.Trim(), CultureInfo.CurrentCulture);
		if (double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)) {
			this.ViewModel.NumberValue.Value = value;
		}
	}

	private void ShowError(string message) {
		this.ErrorText.Text = message;
		this.ErrorText.Visibility = Visibility.Visible;
	}

	/// <summary>
	/// 閉じているドロップダウンで Enter キーが押されたときに、ほかの入力欄と同じく、OK を押したことにします。
	/// </summary>
	/// <remarks>
	/// ComboBox は閉じていても Enter を自分で処理して一覧を開くため、既定のボタン（OK）が押されない。
	/// 一覧は Space・F4・Alt+↓ で開ける。開いている一覧での Enter は、ComboBox に項目を選ばせる。
	/// </remarks>
	/// <param name="sender">イベント発生元のドロップダウン。</param>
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
	/// ダイアログ表示完了後かつ入力欄が未入力でフォーカスされている場合に、候補一覧を開きます。
	/// </summary>
	private void TryOpenSuggestions() {
		if (!this._isOpened
			|| this._valueSuggestBox is not { } box
			|| this.ViewModel.ValueSuggestions.Value.Count == 0
			|| !string.IsNullOrEmpty(box.Text)
			|| this.XamlRoot is null) {
			return;
		}
		var focused = FocusManager.GetFocusedElement(this.XamlRoot) as DependencyObject;
		if (!ReferenceEquals(focused, box) && focused?.FindAscendant<AutoSuggestBox>() != box) {
			return;
		}
		// 閉じているのに開いたことになっている場合があるため、一度閉じてから開く
		box.IsSuggestionListOpen = false;
		box.IsSuggestionListOpen = true;
	}

	private void ValueControl_Loaded(object sender, RoutedEventArgs e) {
		if (sender is AutoSuggestBox suggestBox) {
			this._valueSuggestBox = suggestBox;
		}
		if (sender is Control control) {
			control.Focus(FocusState.Programmatic);
		}
	}
}