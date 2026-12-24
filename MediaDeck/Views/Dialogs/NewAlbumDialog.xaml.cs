using System.Threading.Tasks;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Core.Stores.Config;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Serilog;

namespace MediaDeck.Views.Dialogs;

/// <summary>
/// 新規アルバムの名前と親パスを入力するダイアログ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class NewAlbumDialog : ContentDialog {
	private readonly CompositeDisposable _disposable = new();
	private readonly IStringProvider _stringProvider;
	private Func<string, Task<string?>>? _submitAsync;
	private bool _isSubmitting;

	/// <summary>
	/// <see cref="NewAlbumDialog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="configStore">設定ストア。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	public NewAlbumDialog(IConfigStore configStore, IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this.AlbumName = new BindableReactiveProperty<string>(string.Empty).AddTo(this._disposable);
		this.AlbumPath = new BindableReactiveProperty<string>(string.Empty).AddTo(this._disposable);
		this.ErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this._disposable);
		this.CanCreate = new BindableReactiveProperty<bool>(false).AddTo(this._disposable);

		this.InitializeComponent();

		this.AlbumName
			.Merge(this.AlbumPath)
			.Subscribe(_ => this.ErrorMessage.Value = string.Empty)
			.AddTo(this._disposable);
		this.AlbumName
			.Subscribe(name => this.CanCreate.Value = HasValidNameSegments(name))
			.AddTo(this._disposable);

		ThemeHelper.BindTheme(this, configStore, this._disposable);
		this.Closed += (_, _) => this._disposable.Dispose();
	}

	/// <summary>
	/// 入力中のアルバム名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> AlbumName {
		get;
	}

	/// <summary>
	/// 入力中の親アルバムパスを取得します。
	/// </summary>
	public BindableReactiveProperty<string> AlbumPath {
		get;
	}

	/// <summary>
	/// ダイアログ内に表示するエラーメッセージを取得します。
	/// </summary>
	public BindableReactiveProperty<string> ErrorMessage {
		get;
	}

	/// <summary>
	/// 確定ボタンを押せる有効なアルバム名が入力されているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanCreate {
		get;
	}

	/// <summary>
	/// 入力された親パスとアルバム名を正規化・結合したフルパスを取得します。
	/// </summary>
	public string FullAlbumPath {
		get {
			return string.Join(
				AlbumObject.Separator,
				new[] { this.AlbumPath.Value, this.AlbumName.Value }.SelectMany(SplitSegments));
		}
	}

	/// <summary>
	/// 確定ボタン押下時にダイアログ内で実行する非同期の検証・保存処理を設定します。
	/// </summary>
	/// <param name="submitAsync">フルパスを受け取り、失敗時は表示するエラーメッセージ、成功時は <see langword="null"/> を返す処理。</param>
	public void InitializeSubmit(Func<string, Task<string?>> submitAsync) {
		this._submitAsync = submitAsync;
		this.ErrorMessage.Value = string.Empty;
	}

	/// <summary>
	/// アルバム名に有効なパス要素が 1 つ以上含まれるかどうかを判定します。
	/// </summary>
	/// <param name="name">判定対象のアルバム名。</param>
	/// <returns>有効なパス要素が含まれる場合は <see langword="true"/>。</returns>
	private static bool HasValidNameSegments(string? name) {
		return SplitSegments(name).Length > 0;
	}

	/// <summary>
	/// 入力文字列をパス区切り文字で分割し、空要素および前後の空白を取り除きます。
	/// </summary>
	/// <param name="part">分割対象の文字列。</param>
	/// <returns>正規化されたパス要素の配列。</returns>
	private static string[] SplitSegments(string? part) {
		return (part ?? string.Empty)
			.Replace('\\', AlbumObject.Separator)
			.Split(AlbumObject.Separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
	}

	private async void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) {
		if (!HasValidNameSegments(this.AlbumName.Value)) {
			args.Cancel = true;
			return;
		}

		var fullPath = this.FullAlbumPath;
		if (string.IsNullOrWhiteSpace(fullPath)) {
			args.Cancel = true;
			return;
		}

		if (this._submitAsync is not { } submitAsync) {
			return;
		}
		if (this._isSubmitting) {
			args.Cancel = true;
			return;
		}

		this._isSubmitting = true;
		var deferral = args.GetDeferral();
		try {
			string? errorMessage;
			try {
				errorMessage = await submitAsync(fullPath);
			} catch (Exception ex) {
				// async void のため例外を外へ漏らさず、ダイアログを開いたままにして再試行またはキャンセルできるようにする
				Log.Error(ex, "アルバムの作成に失敗しました。FullPath={FullPath}", fullPath);
				this.ErrorMessage.Value = this._stringProvider.GetString("UiAction_Error_Message");
				args.Cancel = true;
				return;
			}
			if (!string.IsNullOrEmpty(errorMessage)) {
				this.ErrorMessage.Value = errorMessage;
				args.Cancel = true;
				return;
			}
			this.ErrorMessage.Value = string.Empty;
		} finally {
			this._isSubmitting = false;
			deferral.Complete();
		}
	}

	private void AlbumNameTextBox_Loaded(object sender, RoutedEventArgs e) {
		this.AlbumNameTextBox.Focus(FocusState.Programmatic);
	}
}