using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace MediaDeck.Views.Panes.RepositoryPanes;

/// <summary>
/// 左ペインの「履歴」タブのビュー。
/// </summary>
public sealed partial class ViewHistoryRepository {
	/// <summary>
	/// <see cref="ViewHistoryRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ViewHistoryRepository() {
		this.InitializeComponent();
		// 項目が Enter を処理済みにしても開けるように、処理済みのイベントも受け取る
		this.HistoryListView.AddHandler(KeyDownEvent, new KeyEventHandler(this.HistoryListView_KeyDown), handledEventsToo: true);
	}

	/// <summary>
	/// サムネイルの画像を作ります。
	/// </summary>
	/// <param name="uri">サムネイルの URI。ない場合は <c>null</c>。</param>
	/// <returns>画像。サムネイルがない場合は <c>null</c>。</returns>
	public static ImageSource? CreateThumbnail(string? uri) {
		return uri is null ? null : new BitmapImage(new Uri(uri));
	}

	/// <summary>
	/// タブを開いたときに、一覧の読み込みを始めます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void ViewHistoryRepository_Loaded(object sender, RoutedEventArgs e) {
		this.ViewModel?.Show();
	}

	/// <summary>
	/// 画面から外れたときに、一覧の更新を止めます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void ViewHistoryRepository_Unloaded(object sender, RoutedEventArgs e) {
		if (this.IsUnloadedEventStale) {
			return;
		}
		this.ViewModel?.Hide();
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(ViewHistoryRepositoryViewModel? oldViewModel, ViewHistoryRepositoryViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		oldViewModel?.Hide();
		if (this.IsLoaded) {
			newViewModel?.Show();
		}
	}

	/// <summary>
	/// 末尾の項目の表示が準備されたときに、続きを読み込みます。一覧は少し先の項目まで準備するため、末尾が見える前に始まります。
	/// </summary>
	/// <param name="sender">項目を表示しているリスト。</param>
	/// <param name="args">イベント引数。</param>
	private void HistoryListView_ContainerContentChanging(ListViewBase sender, ContainerContentChangingEventArgs args) {
		if (!args.InRecycleQueue && args.ItemIndex == sender.Items.Count - 1) {
			this.ViewModel?.LoadMore();
		}
	}

	/// <summary>
	/// 選んだファイルを詳細ペインに出します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">選択の変化のイベント引数。</param>
	private void HistoryListView_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (e.AddedItems is [ViewHistoryItem item]) {
			this.ViewModel?.Select(item);
		}
	}

	/// <summary>
	/// ダブルクリックしたファイルを開きます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private async void HistoryItem_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		if (sender is FrameworkElement { DataContext: ViewHistoryItem item } && this.ViewModel is { } viewModel) {
			e.Handled = true;
			await FileExecutionHelper.ExecuteSafelyAsync(() => viewModel.OpenAsync(item));
		}
	}

	/// <summary>
	/// 選んでいるファイルを、Enter キーで開きます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private async void HistoryListView_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (KeyboardInputHelper.IsPlainEnter(e) && this.HistoryListView.SelectedItem is ViewHistoryItem item && this.ViewModel is { } viewModel) {
			e.Handled = true;
			await FileExecutionHelper.ExecuteSafelyAsync(() => viewModel.OpenAsync(item));
		}
	}
}

/// <summary>
/// ViewHistoryRepository の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class ViewHistoryRepositoryUserControl : UserControlBase<ViewHistoryRepositoryViewModel>;