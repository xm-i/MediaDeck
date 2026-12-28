using System.Collections.Generic;
using CommunityToolkit.WinUI;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Preferences;
using MediaDeck.ViewModels.Preferences.Config;
using MediaDeck.Views.Helpers;
using MediaDeck.Views.Preferences.Config;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Windows.System;

namespace MediaDeck.Views.Preferences;

/// <summary>
/// 設定ウィンドウ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class ConfigWindow : Window {
	private readonly CompositeDisposable _disposable = new();
	private readonly Dictionary<ConfigPageKind, NavigationViewItem> _navItems = [];
	private IConfigPageViewModel? _currentNavigatedViewModel;

	/// <summary>
	/// 設定ウィンドウの ViewModel
	/// </summary>
	public ConfigWindowViewModel ViewModel {
		get;
	}

	/// <summary>
	/// <see cref="ConfigWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="configWindowViewModel">設定ウィンドウの ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public ConfigWindow(ConfigWindowViewModel configWindowViewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.InitializeComponent();
		// ウィンドウを閉じるときに入力確定後のタイミングで ViewModel より先にキャッシュ済みページを解放する
		Disposable.Create(() => {
			this.ContentFrame.CacheSize = 0;
			this.ContentFrame.Content = null;
		}).AddTo(this._disposable);
		this.ViewModel = configWindowViewModel.AddTo(this._disposable);

		this.Title = stringProvider.GetString("ConfigWindow_Title");

		// テーマのバインド
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		WindowSizeHelper.SetInitialSize(this, 1120, 760);

		this.PopulateNavigationItems();

		this.ViewModel.SelectedPageViewModel.Subscribe(vm => {
			var kind = this.ViewModel.SelectedPage.Value.Kind;
			this.NavigateToPage(kind, vm);
		}).AddTo(this._disposable);

		this.ViewModel.RequestClose.Subscribe(_ => {
			this.Close();
		}).AddTo(this._disposable);

		// 変更は編集した時点で反映されるため、保存ボタンは置かずにウィンドウを閉じるときに設定ファイルへ保存する
		WindowCloseHelper.SaveAndDisposeOnClosed(this, this.ViewModel.Save, this._disposable);
	}

	/// <summary>
	/// ナビゲーション項目を構築します。
	/// </summary>
	private void PopulateNavigationItems() {
		this.SettingsNavView.MenuItems.Clear();
		this._navItems.Clear();

		foreach (var page in this.ViewModel.Pages) {
			if (page.StartsNewGroup) {
				this.SettingsNavView.MenuItems.Add(new NavigationViewItemSeparator());
			}

			var item = new NavigationViewItem {
				Content = page.PageName,
				Icon = new FontIcon { Glyph = page.PageIconGlyph },
				Tag = page.Kind,
			};
			ToolTipService.SetToolTip(item, page.PageDescription);

			this._navItems[page.Kind] = item;
			this.SettingsNavView.MenuItems.Add(item);
		}
	}

	/// <summary>
	/// 指定した種別のページへ遷移し、ナビゲーションの選択状態を同期します。
	/// </summary>
	/// <param name="kind">遷移先ページの種別。</param>
	/// <param name="viewModel">遷移先ページに渡す ViewModel。</param>
	private void NavigateToPage(ConfigPageKind kind, IConfigPageViewModel viewModel) {
		if (this._navItems.TryGetValue(kind, out var navItem) && !ReferenceEquals(this.SettingsNavView.SelectedItem, navItem)) {
			this.SettingsNavView.SelectedItem = navItem;
		}

		var pageType = ResolvePageType(viewModel);
		if (pageType is null) {
			return;
		}

		if (this.ContentFrame.CurrentSourcePageType == pageType && ReferenceEquals(this._currentNavigatedViewModel, viewModel)) {
			return;
		}

		this._currentNavigatedViewModel = viewModel;
		this.ContentFrame.Navigate(pageType, viewModel, new SuppressNavigationTransitionInfo());
	}

	/// <summary>
	/// ViewModel に対応する Page 型を返します。
	/// </summary>
	/// <param name="viewModel">ページ ViewModel。</param>
	/// <returns>対応する Page 型。</returns>
	private static Type? ResolvePageType(IConfigPageViewModel viewModel) {
		return viewModel switch {
			EnvironmentConfigPageViewModel => typeof(EnvironmentConfigPage),
			UiConfigPageViewModel => typeof(UiConfigPage),
			DisplayItemsConfigPageViewModel => typeof(DisplayItemsConfigPage),
			LanguageConfigPageViewModel => typeof(LanguageConfigPage),
			ScanConfigPageViewModel => typeof(ScanConfigPage),
			ThumbnailConfigPageViewModel => typeof(ThumbnailConfigPage),
			SearchConfigPageViewModel => typeof(SearchConfigPage),
			ExecutionConfigPageViewModel => typeof(ExecutionConfigPage),
			FolderConfigPageViewModel => typeof(FolderConfigPage),
			_ => null,
		};
	}

	private void SettingsNavView_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args) {
		if (args.SelectedItem is NavigationViewItem { Tag: ConfigPageKind kind }) {
			this.ViewModel.SelectPage(kind);
		}
	}

	/// <summary>
	/// ウィンドウの読み込み時に、タイトルバーとナビゲーションのメニューのスクロール表示を設定します。
	/// </summary>
	/// <param name="sender">イベントの発生元。</param>
	/// <param name="e">イベントデータ。</param>
	private void Window_Loaded(object sender, RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);

		// ナビゲーションのメニューはウィンドウが低いとスクロールするため、ほかの一覧と同じくスクロールできる方向に影と三角を出す。
		// メニューの ScrollViewer は NavigationView のテンプレートの中にあり XAML から指定できないため、名前で探して付ける
		if (this.SettingsNavView.FindDescendant("MenuItemsScrollViewer") is ScrollViewer menuScrollViewer) {
			ScrollEdgeShadow.SetIsEnabled(menuScrollViewer, true);
		}
	}

	/// <summary>
	/// Esc キーでウィンドウを閉じます。
	/// ドロップダウンやダイアログが開いているときは、それを閉じるためのキー操作なので、ウィンドウは閉じません。
	/// 文字の入力中に閉じると、書きかけの値がそのまま設定に反映されるため、テキストボックスにフォーカスがあるときも閉じません。
	/// </summary>
	/// <param name="sender">イベントの発生元。</param>
	/// <param name="e">イベントデータ。</param>
	private void Window_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key != VirtualKey.Escape || e.Handled || e.OriginalSource is TextBox or PasswordBox) {
			return;
		}
		if (VisualTreeHelper.GetOpenPopupsForXamlRoot(this.Content.XamlRoot).Any(x => x.Child is not ToolTip)) {
			return;
		}
		e.Handled = true;
		this.Close();
	}
}