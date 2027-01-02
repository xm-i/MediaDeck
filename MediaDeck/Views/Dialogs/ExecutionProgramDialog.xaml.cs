using MediaDeck.Core.Stores.Config;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Dialogs;

/// <summary>
/// 外部プログラムを追加・編集するダイアログ。保存を押したかどうかは、ダイアログの結果で返す。
/// </summary>
public sealed partial class ExecutionProgramDialog : ContentDialog {
	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// <see cref="ExecutionProgramDialog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">編集する設定を読み込んだ ViewModel。破棄は呼び出し元で行う。</param>
	/// <param name="configStore">テーマを決めるための設定ストア。</param>
	public ExecutionProgramDialog(DefaultExecutionProgramConfigViewModel viewModel, IConfigStore configStore) {
		this.ViewModel = viewModel;
		this.InitializeComponent();

		ThemeHelper.BindTheme(this, configStore, this._disposable);
		this.Closed += (_, _) => this._disposable.Dispose();
	}

	/// <summary>
	/// ダイアログの ViewModel を取得します。
	/// </summary>
	public DefaultExecutionProgramConfigViewModel ViewModel {
		get;
	}

	/// <summary>
	/// 入力欄をクリックせずにプレースホルダーのボタンを押したときに、元の引数の前ではなく後ろに入るようにします。
	/// </summary>
	/// <param name="sender">イベントの発生元。</param>
	/// <param name="e">イベントデータ。</param>
	private void ArgumentTextBox_Loaded(object sender, RoutedEventArgs e) {
		MoveCaretToEnd((TextBox)sender);
	}

	private void PresetButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: ArgumentPreset preset }) {
			this.ViewModel.ApplyPreset(preset);
			MoveCaretToEnd(this.ArgsTextBox);
			MoveCaretToEnd(this.PositionArgsTextBox);
		}
	}

	private void ArgsPlaceholderButton_Click(object sender, RoutedEventArgs e) {
		InsertPlaceholder(this.ArgsTextBox, sender);
	}

	private void PositionArgsPlaceholderButton_Click(object sender, RoutedEventArgs e) {
		InsertPlaceholder(this.PositionArgsTextBox, sender);
	}

	/// <summary>
	/// 押されたボタンのプレースホルダーを、入力欄のカーソルの位置に入れます。続けて入力できるように、入れた直後にカーソルを置きます。
	/// </summary>
	/// <param name="textBox">入力欄。</param>
	/// <param name="button">押されたボタン。</param>
	private static void InsertPlaceholder(TextBox textBox, object button) {
		if (button is not FrameworkElement { Tag: string placeholder }) {
			return;
		}
		var (text, caretIndex) = DefaultExecutionProgramConfigViewModel.InsertPlaceholder(textBox.Text, textBox.SelectionStart, textBox.SelectionLength, placeholder);
		textBox.Text = text;
		textBox.Focus(FocusState.Programmatic);
		textBox.Select(caretIndex, 0);
	}

	private static void MoveCaretToEnd(TextBox textBox) {
		textBox.Select(textBox.Text.Length, 0);
	}
}