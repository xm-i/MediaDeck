using System.Threading.Tasks;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Tags;
using MediaDeck.Views.Helpers;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MediaDeck.Views.Tags;

/// <summary>
/// 新規タグを作成するダイアログ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class NewTagDialog {
	private readonly CompositeDisposable _disposable = new();
	private readonly ILogger<NewTagDialog> _logger;

	/// <summary>
	/// <see cref="NewTagDialog"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">新規タグ作成ダイアログViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="logger">ロガー</param>
	public NewTagDialog(NewTagDialogViewModel viewModel, IConfigStore configStore, ILogger<NewTagDialog> logger) {
		this.ViewModel = viewModel.AddTo(this._disposable);
		this._logger = logger;
		this.InitializeComponent();

		ThemeHelper.BindTheme(this, configStore, this._disposable);
		this.Closed += (_, _) => this._disposable.Dispose();

		this.PrimaryButtonClick += this.OnPrimaryButtonClick;

		this.CloseButtonClick += (_, _) => {
			this.ViewModel.CancelCommand.Execute(Unit.Default);
		};
	}

	/// <summary>
	/// 新規タグ作成ダイアログViewModel
	/// </summary>
	public NewTagDialogViewModel ViewModel {
		get;
	}

	/// <summary>
	/// 作成されたタグを取得します。ダイアログが Primary で閉じられた後に参照します。
	/// ダイアログを閉じると ViewModel は破棄されるため、呼び出し元はこちらを参照してください。
	/// </summary>
	public ITagModel? CreatedTag {
		get;
		private set;
	}

	/// <summary>
	/// 作成ボタン押下時に、タグの作成完了を待ってからダイアログを閉じます。
	/// 待たずに閉じると、呼び出し元が作成前の <see cref="CreatedTag"/>（<c>null</c>）を読んでしまい、選択ファイルにタグが付かないため deferral を使用します。
	/// </summary>
	/// <param name="sender">イベント発生元のダイアログ。</param>
	/// <param name="args">イベント引数。</param>
	private async void OnPrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args) {
		var deferral = args.GetDeferral();
		this.ErrorInfoBar.IsOpen = false;
		try {
			this.CreatedTag = await this.ViewModel.CreateTagAsync();
			if (this.CreatedTag == null) {
				args.Cancel = true;
			}
		} catch (Exception ex) {
			// async void のため例外を外へ漏らさず、ダイアログを開いたままにして再試行またはキャンセルできるようにする
			this._logger.LogError(ex, "新規タグの作成に失敗しました。");
			this.ErrorInfoBar.IsOpen = true;
			args.Cancel = true;
		} finally {
			deferral.Complete();
		}
	}

	/// <summary>
	/// カテゴリー作成フライアウトを開いたときに、名前の入力欄へフォーカスを移します。
	/// </summary>
	/// <param name="sender">イベント発生元のフライアウト。</param>
	/// <param name="e">イベント引数。</param>
	private void NewCategoryFlyout_Opened(object? sender, object e) {
		this.NewCategoryNameTextBox.Focus(FocusState.Programmatic);
	}

	/// <summary>
	/// カテゴリー名の入力欄で Enter キーが押されたときに、カテゴリーを作成します。
	/// </summary>
	/// <param name="sender">イベント発生元の入力欄。</param>
	/// <param name="e">イベント引数。</param>
	private async void NewCategoryNameTextBox_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key != VirtualKey.Enter) {
			return;
		}
		e.Handled = true;
		await this.CreateCategoryAsync();
	}

	/// <summary>
	/// カテゴリー作成ボタンが押されたときに、カテゴリーを作成します。
	/// </summary>
	/// <param name="sender">イベント発生元のボタン。</param>
	/// <param name="e">イベント引数。</param>
	private async void CreateCategoryButton_Click(object sender, RoutedEventArgs e) {
		await this.CreateCategoryAsync();
	}

	/// <summary>
	/// 入力内容でタグカテゴリーを作成して選択し、成功したらフライアウトを閉じます。
	/// 失敗した場合はフライアウトを開いたままにして、再試行できるようにします。
	/// </summary>
	private async Task CreateCategoryAsync() {
		if (!this.ViewModel.CanCreateCategory.Value) {
			return;
		}

		ITagCategoryModel? created = null;
		await UiActionHelper.RunSafelyAsync(async () => created = await this.ViewModel.CreateTagCategoryAsync(), "タグカテゴリの作成");
		if (created != null) {
			this.NewCategoryFlyout.Hide();
		}
	}
}