using System.Collections.Specialized;
using CommunityToolkit.WinUI;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Stores.Config;
using MediaDeck.Services;
using MediaDeck.ViewModels.Help;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.Views.Help;

/// <summary>
/// アプリ内ログコンソールのウィンドウ。
/// 起動中のログをリアルタイムに表示し、エラーの詳細の確認とコピーを行う。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class LogConsoleWindow : Window {
	/// <summary>
	/// 末尾にいるとみなすスクロール位置の誤差（ピクセル）
	/// </summary>
	private const double BottomTolerance = 4;

	private readonly CompositeDisposable _disposable = new();
	private readonly IWindowService _windowService;
	private readonly IStringProvider _stringProvider;
	private ScrollViewer? _logScrollViewer;
	private double _lastVerticalOffset;

	/// <summary>
	/// <see cref="LogConsoleWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">ログコンソールのViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="windowService">ウィンドウサービス（フィードバックウィンドウを開くために使う）</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public LogConsoleWindow(LogConsoleWindowViewModel viewModel, IConfigStore configStore, IWindowService windowService, IStringProvider stringProvider) {
		this.ViewModel = viewModel.AddTo(this._disposable);
		this._windowService = windowService;
		this._stringProvider = stringProvider;
		this.InitializeComponent();

		// ウィンドウタイトルのローカライズ設定 (Windowクラスはx:UidによるTitle設定をサポートしていないため)
		this.Title = stringProvider.GetString("LogConsoleWindow_Title");

		// テーマのバインド
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		WindowSizeHelper.SetInitialSize(this, 960, 640);

		this.ViewModel.Entries.CollectionChanged += this.Entries_CollectionChanged;

		// 自動スクロールを有効にしたときは、すぐに末尾まで移動する
		this.ViewModel.IsAutoScrollEnabled
			.Where(enabled => enabled)
			.Subscribe(_ => this.EnqueueScrollToEnd())
			.AddTo(this._disposable);

		WindowCloseHelper.RunOnClosed(this, () => {
			this.ViewModel.Entries.CollectionChanged -= this.Entries_CollectionChanged;
			if (this._logScrollViewer is { } sv) {
				sv.ViewChanged -= this.LogScrollViewer_ViewChanged;
			}
			this._disposable.Dispose();
		});
	}

	/// <summary>
	/// ログコンソールのViewModel
	/// </summary>
	public LogConsoleWindowViewModel ViewModel {
		get;
	}

	/// <summary>
	/// 絞り込み後と保持しているログの件数を表示用の文字列にします。
	/// </summary>
	/// <param name="filteredCount">絞り込み後の件数</param>
	/// <param name="totalCount">保持している件数</param>
	/// <returns>表示用の文字列</returns>
	public string FormatCount(int filteredCount, int totalCount) {
		return this._stringProvider.GetPluralString("LogConsole_CountFormat", totalCount, filteredCount, totalCount);
	}

	/// <summary>
	/// 件数が 0 のときだけ表示する要素の表示状態を返します。
	/// </summary>
	/// <param name="count">件数</param>
	/// <returns>0 件なら <see cref="Visibility.Visible"/></returns>
	public Visibility IsZero(int count) {
		return count == 0 ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// ウィンドウの読み込み時に、タイトルバーと一覧のスクロール追従を設定します。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="e">イベント引数</param>
	private void Window_Loaded(object sender, RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);

		this._logScrollViewer = this.LogList.FindDescendant<ScrollViewer>();
		if (this._logScrollViewer is { } sv) {
			sv.ViewChanged += this.LogScrollViewer_ViewChanged;
		}
		this.EnqueueScrollToEnd();
	}

	/// <summary>
	/// ログが追加されたときに、自動スクロールが有効なら末尾まで移動します。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="e">イベント引数</param>
	private void Entries_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
		if (e.Action is NotifyCollectionChangedAction.Add or NotifyCollectionChangedAction.Reset) {
			this.EnqueueScrollToEnd();
		}
	}

	/// <summary>
	/// 一覧の更新が反映された後に、自動スクロールが有効なら末尾まで移動します。
	/// </summary>
	private void EnqueueScrollToEnd() {
		this.DispatcherQueue?.TryEnqueue(() => {
			if (!this.ViewModel.IsAutoScrollEnabled.Value || this.LogList.Items.Count == 0) {
				return;
			}
			this.LogList.ScrollIntoView(this.LogList.Items[this.LogList.Items.Count - 1]);
		});
	}

	/// <summary>
	/// 利用者が上へスクロールしたら自動スクロールを止め、末尾まで戻ったら再開します。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="e">イベント引数</param>
	private void LogScrollViewer_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) {
		if (e.IsIntermediate || sender is not ScrollViewer sv) {
			return;
		}

		var offset = sv.VerticalOffset;
		var isAtBottom = offset >= sv.ScrollableHeight - BottomTolerance;
		if (isAtBottom) {
			this.ViewModel.IsAutoScrollEnabled.Value = true;
		} else if (offset < this._lastVerticalOffset - BottomTolerance) {
			// ログの追加で末尾が伸びただけでは位置は戻らないため、位置が戻ったときだけ利用者の操作とみなす
			this.ViewModel.IsAutoScrollEnabled.Value = false;
		}
		this._lastVerticalOffset = offset;
	}

	/// <summary>
	/// 一覧の選択が変わったときに、選択中のログ（複数可）を ViewModel へ伝えます。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="e">イベント引数</param>
	private void LogList_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		// ListView の SelectedItems は x:Bind でバインドできないため、選択の変化をここで反映する
		// WinRT のトリミング・AOT に対応するため、コレクション式ではなく具体的な配列を渡す
		this.ViewModel.SelectedEntries.Value = this.LogList.SelectedItems.OfType<AppLogEntry>().ToArray();
	}

	/// <summary>
	/// 一覧で Ctrl+C を押したときに、選択中のログをまとめてコピーします。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="args">イベント引数</param>
	private void CopyAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		if (this.ViewModel.CopySelectedCommand.CanExecute()) {
			this.ViewModel.CopySelectedCommand.Execute(Unit.Default);
		}
		args.Handled = true;
	}

	/// <summary>
	/// 右クリックのメニューから、絞り込み後のログをすべて選択します。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="e">イベント引数</param>
	private void SelectAllMenuItem_Click(object sender, RoutedEventArgs e) {
		this.LogList.SelectAll();
	}

	/// <summary>
	/// フィードバックウィンドウを開きます。
	/// </summary>
	/// <param name="sender">イベント送信元</param>
	/// <param name="e">イベント引数</param>
	private void OpenFeedbackLink_Click(object sender, RoutedEventArgs e) {
		this._windowService.ActivateCentered<FeedbackWindow>(this);
	}
}