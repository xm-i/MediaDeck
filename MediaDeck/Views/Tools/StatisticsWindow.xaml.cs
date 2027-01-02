using System.Collections.Generic;
using System.Globalization;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.ViewModels.Tools;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Tools;

/// <summary>
/// ライブラリの統計ウィンドウ。件数をクリックすると、開いたメインウィンドウでその条件を検索します。Ctrl を押しながらのときは、今の条件に足します。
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
			.Subscribe(x => this.SearchHandler?.Invoke(x.Conditions, x.AddTo))
			.AddTo(this._disposable);

		this.Closed += (s, e) => this._disposable.Dispose();
	}

	/// <summary>
	/// 統計ViewModel
	/// </summary>
	public StatisticsViewModel ViewModel {
		get;
	}

	/// <summary>
	/// 件数がクリックされたときに、その検索条件でメインウィンドウを検索する処理を取得または設定します。
	/// 今の条件に足すときは、追加先も渡します。
	/// </summary>
	public Action<IReadOnlyList<ISearchCondition>, SearchConditionRowTarget?>? SearchHandler {
		get;
		set;
	}

	/// <summary>
	/// メインウィンドウで検索するタブの、検索条件の ViewModel を取得する処理を取得または設定します。
	/// </summary>
	public Func<SearchConditionManagerViewModel?>? SearchConditionsProvider {
		get;
		set;
	}

	/// <summary>
	/// 割合（0〜1）をパーセント表記の文字列にします（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="ratio">割合（0〜1）。</param>
	/// <returns>パーセント表記の文字列。</returns>
	public static string FormatPercent(double ratio) {
		return ratio.ToString("P1", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// 文字列が空でないときだけ表示状態を返します（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="value">文字列。</param>
	/// <returns>空でない場合は <see cref="Visibility.Visible"/>。</returns>
	public static Visibility VisibleIfText(string? value) {
		return !string.IsNullOrEmpty(value) ? Visibility.Visible : Visibility.Collapsed;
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
	/// 行がクリックされたら、その条件でメインウィンドウを検索します。Ctrl を押しながらのときは、今の条件に足します。
	/// </summary>
	/// <param name="sender">クリックされたボタン。</param>
	/// <param name="e">イベント引数。</param>
	private void Row_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { DataContext: StatisticsRow row } button) {
			ValueSearchHelper.Apply(button, null, this.SearchConditionsProvider?.Invoke(), addTo => this.ViewModel.RequestSearch(row, addTo));
		}
	}

	/// <summary>
	/// 行のコンテキストメニューを開く際に、検索の項目を入れます。
	/// </summary>
	/// <param name="sender">イベント発生元のメニュー。</param>
	/// <param name="e">イベント引数。</param>
	private void RowContextMenu_Opening(object sender, object e) {
		if (sender is MenuFlyout { Target.DataContext: StatisticsRow row } flyout) {
			ValueSearchHelper.SetMenuItems(flyout, this.SearchConditionsProvider?.Invoke(), addTo => this.ViewModel.RequestSearch(row, addTo));
		}
	}
}