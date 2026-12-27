using System.Threading.Tasks;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Services.ThumbnailFolder;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels;
using MediaDeck.Views.Dialogs;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views;

/// <summary>
/// アプリケーション起動時に表示されるスプラッシュ画面。
/// </summary>
public sealed partial class SplashScreenWindow : Window {
	/// <summary>
	/// スプラッシュ画面のViewModel。
	/// </summary>
	public SplashScreenViewModel ViewModel {
		get;
	}

	private readonly CompositeDisposable _disposable = new();
	private readonly IConfigStore _configStore;
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="SplashScreenWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="configStore">設定ストア。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public SplashScreenWindow(IConfigStore configStore, IStringProvider stringProvider) {
		this._configStore = configStore;
		this._stringProvider = stringProvider;
		this.ViewModel = new SplashScreenViewModel(stringProvider).AddTo(this._disposable);
		this.InitializeComponent();

		// テーマを適用
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		// ウィンドウタイトルを設定
		this.Title = "MediaDeck";

		// タイトルバーを非表示にし、コンテンツを拡張する
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(null);

		var appWindow = this.AppWindow;

		// ウィンドウのスタイル設定
		if (appWindow.Presenter is OverlappedPresenter presenter) {
			presenter.IsResizable = false;
			presenter.IsMaximizable = false;
			presenter.IsMinimizable = false;
		}

		// ロゴ画像（幅 420）と余白が収まる大きさにする
		this.PlaceAtCenter(640, 480);

		// 起動処理の途中で利用者が閉じると初期化が失敗するため、Alt+F4 などでは閉じない（コードからの Close では発生しない）
		appWindow.Closing += static (_, args) => args.Cancel = true;

		this.Closed += (s, e) => this._disposable.Dispose();
	}

	/// <summary>
	/// データの保存先が変わったときに、今と前のどちらの保存先のサムネイルを使うかを、利用者に選んでもらいます。
	/// </summary>
	/// <param name="relocation">今と前の保存先の状態。</param>
	/// <returns>前の保存先のものを使い続ける場合は <c>true</c>、今の保存先を使う場合は <c>false</c>、確認できなかった場合は <c>null</c>。</returns>
	public async Task<bool?> ConfirmThumbnailFolderAsync(ThumbnailFolderRelocation relocation) {
		await this.WaitUntilLoadedAsync();
		// ダイアログはウィンドウの外にはみ出せないため、文章の長い言語や長いパスでも収まるように広げる
		this.PlaceAtCenter(720, 600);
		var dialog = new ThumbnailFolderDialog(relocation, this._configStore, this._stringProvider) { XamlRoot = this.Content.XamlRoot };
		return await ContentDialogGuard.ShowAsync(dialog) switch {
			ContentDialogResult.Primary => false,
			ContentDialogResult.Secondary => true,
			_ => null
		};
	}

	/// <summary>
	/// ダイアログを表示できるよう、画面の内容が読み込まれるまで待ちます。
	/// </summary>
	/// <returns>読み込みの完了を表すタスク。</returns>
	private async Task WaitUntilLoadedAsync() {
		if (this.RootBorder.IsLoaded) {
			return;
		}
		var loaded = new TaskCompletionSource();
		this.RootBorder.Loaded += OnLoaded;
		await loaded.Task;
		this.RootBorder.Loaded -= OnLoaded;

		void OnLoaded(object sender, RoutedEventArgs args) {
			loaded.TrySetResult();
		}
	}

	/// <summary>
	/// ウィンドウを指定した大きさにし、拡大率に合わせて画面の中央に配置します。
	/// </summary>
	/// <param name="width">幅（拡大率 100% での大きさ）。</param>
	/// <param name="height">高さ（拡大率 100% での大きさ）。</param>
	private void PlaceAtCenter(int width, int height) {
		var displayArea = DisplayArea.GetFromWindowId(this.AppWindow.Id, DisplayAreaFallback.Primary);
		DisplayScaleHelper.PlaceAtCenter(this.AppWindow, DisplayScaleHelper.ToPhysicalSize(width, height, displayArea), displayArea.WorkArea, displayArea);
	}
}