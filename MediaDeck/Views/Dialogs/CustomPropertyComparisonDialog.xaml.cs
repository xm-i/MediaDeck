using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Dialogs;
using MediaDeck.Views.Helpers;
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
		this.Opened += (_, _) => this.FocusValueInput();
		this.Closed += (_, _) => {
			this.ViewModel.Dispose();
			this._disposable.Dispose();
		};
	}

	/// <summary>
	/// 検索するカスタムプロパティを決めます。表示する前に呼び出してください。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定。</param>
	public void Initialize(CustomPropertyDefinition definition) {
		this.ViewModel.Initialize(definition);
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
			? this.ValueTextBox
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
			|| !KeyboardInputHelper.IsPlainEnter(e)
			|| this.GetTemplateChild("PrimaryButton") is not Button primaryButton) {
			return;
		}
		e.Handled = true;
		new ButtonAutomationPeer(primaryButton).Invoke();
	}
}