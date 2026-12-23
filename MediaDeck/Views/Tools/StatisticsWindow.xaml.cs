using System.Collections.Generic;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Tools;

/// <summary>
/// ライブラリの統計ウィンドウ。件数をクリックすると、開いたメインウィンドウでその条件を検索します。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class StatisticsWindow : Window {
	private readonly CompositeDisposable _disposable = new();
	private bool _isLoaded;

	/// <summary>
	/// <see cref="StatisticsWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="statisticsViewModel">統計ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public StatisticsWindow(StatisticsViewModel statisticsViewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.ViewModel = statisticsViewModel.AddTo(this._disposable);
		this.InitializeComponent();

		this.Title = stringProvider.GetString("Statistics_WindowTitle");
		ThemeHelper.BindTheme(this, configStore, this._disposable);
		WindowSizeHelper.SetInitialSize(this, 900, 680);

		this.ViewModel.SearchRequested
			.Subscribe(conditions => this.SearchHandler?.Invoke(conditions))
			.AddTo(this._disposable);

		WindowCloseHelper.RunOnClosed(this, this._disposable.Dispose);
	}

	/// <summary>
	/// 統計ViewModel
	/// </summary>
	public StatisticsViewModel ViewModel {
		get;
	}

	/// <summary>
	/// 件数がクリックされたときに、その検索条件でメインウィンドウを検索する処理を取得または設定します。
	/// </summary>
	public Action<IReadOnlyList<ISearchCondition>>? SearchHandler {
		get;
		set;
	}

	/// <summary>
	/// タイトルバーを設定し、最初の表示のときだけ統計を集計します。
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
		await UiActionHelper.RunSafelyAsync(this.ViewModel.LoadAsync, "ライブラリの統計の集計");
	}

	/// <summary>
	/// 行がクリックされたら、その条件でメインウィンドウを検索します。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void Row_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { DataContext: StatisticsRow row }) {
			this.ViewModel.RequestSearch(row);
		}
	}
}