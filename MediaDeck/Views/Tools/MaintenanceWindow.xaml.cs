using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Tools;

/// <summary>
/// ライブラリの手入れ（データベースのバックアップと復元、閲覧履歴の消去、未使用のサムネイルの削除など）を、種類ごとのタブで行うメンテナンスウィンドウ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class MaintenanceWindow : Window {
	private readonly CompositeDisposable _disposable = new();
	private bool _isLoaded;

	/// <summary>
	/// <see cref="MaintenanceWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="maintenanceWindowViewModel">メンテナンス画面の ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public MaintenanceWindow(MaintenanceWindowViewModel maintenanceWindowViewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.ViewModel = maintenanceWindowViewModel.AddTo(this._disposable);
		this.InitializeComponent();

		this.Title = stringProvider.GetString("Maintenance_WindowTitle");
		ThemeHelper.BindTheme(this, configStore, this._disposable);
		WindowSizeHelper.SetInitialSize(this, 720, 560);

		this.Closed += (s, e) => this._disposable.Dispose();
	}

	/// <summary>
	/// メンテナンス画面の ViewModel
	/// </summary>
	public MaintenanceWindowViewModel ViewModel {
		get;
	}

	/// <summary>
	/// タイトルバーを設定し、最初の表示のときだけバックアップの一覧を読み込みます。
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
		await UiActionHelper.RunSafelyAsync(this.ViewModel.Backups.LoadAsync, "データベースのバックアップ一覧の読み込み");
	}
}