using System.IO;
using System.Threading.Tasks;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Stores.Config;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Serilog;

namespace MediaDeck.Views.Dialogs;

/// <summary>
/// メディアアイテムの実ファイルの名前を変更するダイアログ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class RenameFileDialog : ContentDialog {
	private readonly CompositeDisposable _disposable = new();
	private readonly IStringProvider _stringProvider;
	private Func<string, Task<FileRenameResult>>? _renameFunc;

	/// <summary>
	/// <see cref="RenameFileDialog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="configStore">設定ストア。</param>
	/// <param name="stringProvider">ローカライズ文字列プロバイダ。</param>
	public RenameFileDialog(IConfigStore configStore, IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this.FileName = new BindableReactiveProperty<string>(string.Empty).AddTo(this._disposable);
		this.ErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this._disposable);

		this.InitializeComponent();

		this.FileName
			.Subscribe(_ => this.ErrorMessage.Value = string.Empty)
			.AddTo(this._disposable);

		ThemeHelper.BindTheme(this, configStore, this._disposable);
		this.Closed += (_, _) => this._disposable.Dispose();
	}

	/// <summary>
	/// 入力中のファイル名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> FileName {
		get;
	}

	/// <summary>
	/// エラーメッセージを取得します。
	/// </summary>
	public BindableReactiveProperty<string> ErrorMessage {
		get;
	}

	/// <summary>
	/// 現在のファイル名と名前変更の実行処理を指定してダイアログを初期化します。
	/// </summary>
	/// <param name="currentFileName">変更前のファイル名。</param>
	/// <param name="renameFunc">確定時に新しいファイル名を受け取って名前を変更するコールバック。</param>
	public void Initialize(string currentFileName, Func<string, Task<FileRenameResult>> renameFunc) {
		this._renameFunc = renameFunc;
		this.FileName.Value = currentFileName;
		this.ErrorMessage.Value = string.Empty;
	}

	private async void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) {
		var fileName = (this.FileName.Value ?? string.Empty).Trim();
		var validation = FileRelocator.ValidateFileName(fileName);
		if (validation != FileNameValidationResult.Valid) {
			this.ErrorMessage.Value = this.GetValidationMessage(validation);
			args.Cancel = true;
			return;
		}
		if (this._renameFunc is not { } renameFunc) {
			args.Cancel = true;
			return;
		}

		var deferral = args.GetDeferral();
		try {
			FileRenameResult result;
			try {
				result = await renameFunc(fileName);
			} catch (Exception ex) {
				// async void のため例外を外へ漏らさず、ダイアログを開いたままにして再試行またはキャンセルできるようにする
				Log.Error(ex, "ファイル名の変更に失敗しました。NewName={NewName}", fileName);
				this.ErrorMessage.Value = this._stringProvider.GetString("UiAction_Error_Message");
				args.Cancel = true;
				return;
			}
			if (result is FileRenameResult.Success or FileRenameResult.Unchanged) {
				this.ErrorMessage.Value = string.Empty;
				return;
			}
			this.ErrorMessage.Value = result switch {
				FileRenameResult.AlreadyExists => this._stringProvider.GetString("RenameFileDialog_Error_AlreadyExists"),
				FileRenameResult.AlreadyRegistered => this._stringProvider.GetString("RenameFileDialog_Error_AlreadyRegistered"),
				FileRenameResult.SourceNotFound => this._stringProvider.GetString("RenameFileDialog_Error_SourceNotFound"),
				FileRenameResult.InvalidName => this._stringProvider.GetString("RenameFileDialog_Error_InvalidCharacters"),
				_ => this._stringProvider.GetString("RenameFileDialog_Error_Failed"),
			};
			args.Cancel = true;
		} finally {
			deferral.Complete();
		}
	}

	/// <summary>
	/// ファイル名の判定結果に対応するエラーメッセージを取得します。
	/// </summary>
	/// <param name="validation">判定結果。</param>
	/// <returns>エラーメッセージ。</returns>
	private string GetValidationMessage(FileNameValidationResult validation) {
		return validation switch {
			FileNameValidationResult.Empty => this._stringProvider.GetString("RenameFileDialog_Error_Empty"),
			FileNameValidationResult.InvalidEnding => this._stringProvider.GetString("RenameFileDialog_Error_InvalidEnding"),
			FileNameValidationResult.Reserved => this._stringProvider.GetString("RenameFileDialog_Error_Reserved"),
			_ => this._stringProvider.GetString("RenameFileDialog_Error_InvalidCharacters"),
		};
	}

	/// <summary>
	/// エクスプローラーと同じく、拡張子を除いた部分を選択した状態で入力を始められるようにします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void FileNameTextBox_Loaded(object sender, RoutedEventArgs e) {
		this.FileNameTextBox.Focus(FocusState.Programmatic);
		var text = this.FileNameTextBox.Text;
		var extension = Path.GetExtension(text);
		var length = text.Length - extension.Length;
		this.FileNameTextBox.Select(0, length > 0 ? length : text.Length);
	}
}