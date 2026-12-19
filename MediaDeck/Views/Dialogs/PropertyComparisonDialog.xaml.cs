using System.Globalization;
using CommunityToolkit.WinUI;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Dialogs;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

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
		this.Closed += (_, _) => {
			this.ViewModel.Dispose();
			this._disposable.Dispose();
		};
	}

	/// <summary>
	/// 対象プロパティの記述情報を受け取ってダイアログを初期化します。
	/// </summary>
	/// <param name="descriptor">プロパティ記述情報。</param>
	public void Initialize(MediaItemPropertyDescriptor descriptor) {
		this.ViewModel.Initialize(descriptor);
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

	private void ValueControl_Loaded(object sender, RoutedEventArgs e) {
		if (sender is Control control) {
			control.Focus(FocusState.Programmatic);
		}
	}
}