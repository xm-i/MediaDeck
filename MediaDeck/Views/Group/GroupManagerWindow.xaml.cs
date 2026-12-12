using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Group;
using MediaDeck.Views.Helpers;

namespace MediaDeck.Views.Group;

/// <summary>
/// グループ化項目の表示順を管理するためのウィンドウ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class GroupManagerWindow : Microsoft.UI.Xaml.Window {
	private readonly CompositeDisposable _disposable = new();

	/// <summary>
	/// <see cref="GroupManagerWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">グループ化管理 ViewModel。</param>
	/// <param name="configStore">設定ストア。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public GroupManagerWindow(GroupManagerViewModel viewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.ViewModel = viewModel.AddTo(this._disposable);
		this.InitializeComponent();

		this.Title = stringProvider.GetString("GroupManager_WindowTitle");

		// テーマのバインド
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		WindowSizeHelper.SetInitialSize(this, 520, 620);
		this.ViewModel.RequestClose.Subscribe(_ => {
			this.Close();
		}).AddTo(this._disposable);

		// 変更は編集した時点で反映されるため、保存ボタンは置かずにウィンドウを閉じるときに設定ファイルへ保存する
		this.Closed += (s, e) => {
			this.ViewModel.Save();
			this._disposable.Dispose();
		};
	}

	/// <summary>
	/// グループ化管理 ViewModel を取得します。
	/// </summary>
	public GroupManagerViewModel ViewModel {
		get;
	}

	private void Window_Loaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);
	}
}