using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Tools;

/// <summary>
/// ライブラリの手入れ（データベースのバックアップの確認と削除など）を行うメンテナンスウィンドウ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class MaintenanceWindow : Window {
	private readonly CompositeDisposable _disposable = new();
	private bool _isLoaded;

	/// <summary>
	/// <see cref="MaintenanceWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="backupsViewModel">データベース更新前のバックアップの ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public MaintenanceWindow(DatabaseBackupsViewModel backupsViewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.BackupsViewModel = backupsViewModel.AddTo(this._disposable);
		this.InitializeComponent();

		this.Title = stringProvider.GetString("Maintenance_WindowTitle");
		ThemeHelper.BindTheme(this, configStore, this._disposable);
		WindowSizeHelper.SetInitialSize(this, 720, 560);

		WindowCloseHelper.RunOnClosed(this, this._disposable.Dispose);
	}

	/// <summary>
	/// データベース更新前のバックアップの ViewModel
	/// </summary>
	public DatabaseBackupsViewModel BackupsViewModel {
		get;
	}

	/// <summary>
	/// タイトルバーを設定し、最初の表示のときだけ一覧を読み込みます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private async void Window_Loaded(object sender, RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);
		if (this._isLoaded) {
			return;
		}
		this._isLoaded = true;
		await UiActionHelper.RunSafelyAsync(this.BackupsViewModel.LoadAsync, "データベースのバックアップ一覧の読み込み");
	}
}