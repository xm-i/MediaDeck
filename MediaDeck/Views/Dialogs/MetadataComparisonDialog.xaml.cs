using MediaDeck.Composition.Enum;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Dialogs;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Dialogs;

/// <summary>
/// <c>meta.</c> 検索候補が選択された際に表示される、メタデータのキー・演算子・値を入力するダイアログ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class MetadataComparisonDialog : ContentDialog {
	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// <see cref="MetadataComparisonDialog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">ダイアログ ViewModel。</param>
	/// <param name="configStore">設定ストア。</param>
	public MetadataComparisonDialog(MetadataComparisonDialogViewModel viewModel, IConfigStore configStore) {
		this.ViewModel = viewModel;
		this.InitializeComponent();

		ThemeHelper.BindTheme(this, configStore, this._disposable);

		this.PrimaryButtonClick += this.OnPrimaryButtonClick;
		this.Closed += (_, _) => {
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

	/// <summary>ダイアログの ViewModel を取得します。</summary>
	public MetadataComparisonDialogViewModel ViewModel {
		get;
	}

	/// <summary>確定後のキー名。</summary>
	public string ConfirmedKey {
		get {
			return this.ViewModel.ConfirmedKey;
		}
	}

	/// <summary>確定後の比較演算子。</summary>
	public SearchTypeComparison SelectedOperator {
		get {
			return this.ViewModel.ConfirmedOperator;
		}
	}

	/// <summary>確定後の検索値。</summary>
	public string SelectedValue {
		get {
			return this.ViewModel.ConfirmedValue;
		}
	}

	/// <summary>
	/// ダイアログを初期化し、キー一覧の読み込みを開始します。
	/// </summary>
	public void Initialize() {
		_ = this.ViewModel.LoadKeysAsync();
	}

	private void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) {
		if (!this.ViewModel.TryConfirm(out var errorMessage)) {
			args.Cancel = true;
			this.ErrorText.Text = errorMessage ?? string.Empty;
			this.ErrorText.Visibility = Visibility.Visible;
		}
	}

	private void KeySuggestBox_Loaded(object sender, RoutedEventArgs e) {
		if (sender is Control control) {
			control.Focus(FocusState.Programmatic);
		}
	}
}