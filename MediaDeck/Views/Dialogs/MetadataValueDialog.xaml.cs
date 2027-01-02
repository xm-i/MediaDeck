using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Dialogs;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Dialogs;

/// <summary>
/// メタデータ 1 項目の全文を表示するダイアログ。
/// </summary>
public sealed partial class MetadataValueDialog : ContentDialog {
	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// <see cref="MetadataValueDialog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">表示する項目の ViewModel。破棄は呼び出し元で行う。</param>
	/// <param name="configStore">テーマを決めるための設定ストア。</param>
	public MetadataValueDialog(MetadataValueDialogViewModel viewModel, IConfigStore configStore) {
		this.ViewModel = viewModel;
		this.InitializeComponent();

		ThemeHelper.BindTheme(this, configStore, this._disposable);
		this.Closed += (_, _) => this._disposable.Dispose();
	}

	/// <summary>
	/// ダイアログの ViewModel を取得します。
	/// </summary>
	public MetadataValueDialogViewModel ViewModel {
		get;
	}

	/// <summary>
	/// 全文をコピーします。続けて本文を読めるように、ダイアログは開いたままにします。
	/// </summary>
	/// <param name="sender">イベント発生元のダイアログ。</param>
	/// <param name="args">イベント引数。</param>
	private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) {
		args.Cancel = true;
		this.ViewModel.CopyCommand.Execute(Unit.Default);
	}

	/// <summary>
	/// 折り返すかどうかを、本文の折り返し方に変換します。
	/// </summary>
	/// <param name="isWordWrapEnabled">折り返すかどうか。</param>
	/// <returns>本文の折り返し方。</returns>
	public static TextWrapping ToTextWrapping(bool isWordWrapEnabled) {
		return isWordWrapEnabled ? TextWrapping.Wrap : TextWrapping.NoWrap;
	}

	/// <summary>
	/// 折り返すかどうかを、横スクロールバーの出し方に変換します。横にスクロールできるままだと、本文が折り返されないため。
	/// </summary>
	/// <param name="isWordWrapEnabled">折り返すかどうか。</param>
	/// <returns>横スクロールバーの出し方。</returns>
	public static ScrollBarVisibility ToHorizontalScrollBarVisibility(bool isWordWrapEnabled) {
		return isWordWrapEnabled ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
	}
}