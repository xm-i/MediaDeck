using System.Collections.Generic;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.Views.Dialogs;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.ApplicationModel.DataTransfer;

namespace MediaDeck.Views.Panes.RepositoryPanes;

/// <summary>
/// アルバムリポジトリペインのビュー。
/// </summary>
public sealed partial class AlbumRepository {
	private const int AutoExpandDelayMs = 600;

	private readonly IStringProvider _stringProvider;
	private bool _isDialogOpen;
	private DispatcherQueueTimer? _autoExpandTimer;
	private TreeViewItem? _dragOverItem;
	private TreeViewItem? _pendingAutoExpandItem;
	private AlbumObject? _pendingAutoExpandAlbum;

	/// <summary>
	/// <see cref="AlbumRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public AlbumRepository() {
		this.InitializeComponent();
		this._stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
	}

	private void AlbumRepository_Unloaded(object sender, RoutedEventArgs e) {
		this.ClearDragOverState();
	}

	/// <summary>
	/// クリックしたアルバムで検索します。開閉の矢印や右クリック、ファイルのドロップ、矢印キーでの移動では呼ばれません。
	/// </summary>
	/// <param name="sender">イベント発生元のツリー。</param>
	/// <param name="args">イベント引数。</param>
	private void AlbumTreeView_ItemInvoked(TreeView sender, TreeViewItemInvokedEventArgs args) {
		if (args.InvokedItem is AlbumObject album) {
			this.SearchAlbum(album, sender.ContainerFromItem(album) as FrameworkElement ?? sender);
		}
	}

	/// <summary>
	/// アルバムにフォーカスがあるときの Enter キーと Ctrl+Enter キーで、クリックと Ctrl+クリックと同じ検索を実行します。
	/// </summary>
	/// <param name="sender">イベント発生元のツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void TreeViewItem_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		if (KeyboardInputHelper.HandleValueSearchKey(e) && sender is FrameworkElement item && this.ResolveAlbum(item) is { } album) {
			this.SearchAlbum(album, item);
		}
	}

	/// <summary>
	/// アルバムを選択し、Ctrl キーの状態に合わせて、そのアルバムだけで検索するか、今の条件に足します。
	/// スマートアルバムは検索条件の全体を保存したものなので、Ctrl を押していても、保存した条件で検索します。
	/// </summary>
	/// <param name="album">検索するアルバム。</param>
	/// <param name="anchor">足す行を選ぶメニューの表示基準となる要素。</param>
	private void SearchAlbum(AlbumObject album, FrameworkElement anchor) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		// Ctrl+クリックでは、このあとツリーが選択を外すため、クリックの処理が終わってから選ぶ
		this.DispatcherQueue.TryEnqueue(() => vm.SelectedAlbum.Value = album);
		if (album.IsSmart) {
			ValueSearchHelper.SearchOnly(vm.SearchConditionManagerViewModel, addTo => vm.ApplyAlbumCondition(album, addTo));
			return;
		}
		ValueSearchHelper.Apply(anchor, null, vm.SearchConditionManagerViewModel, addTo => vm.ApplyAlbumCondition(album, addTo));
	}

	/// <summary>
	/// アルバムのコンテキストメニューを開く際に、検索の項目を入れます。
	/// </summary>
	/// <param name="sender">イベント発生元のメニュー。</param>
	/// <param name="e">イベント引数。</param>
	private void AlbumContextMenu_Opening(object sender, object e) {
		if (sender is MenuFlyout { Target: { } target } flyout && this.ResolveAlbum(target) is { } album && this.ViewModel is { } vm) {
			ValueSearchHelper.SetMenuItems(
				flyout,
				vm.SearchConditionManagerViewModel,
				addTo => vm.ApplyAlbumCondition(album, addTo),
				canAdd: !album.IsSmart);
		}
	}

	/// <summary>
	/// イベント発生元の要素から対応する <see cref="AlbumObject"/> を解決します。
	/// </summary>
	/// <param name="sender">イベント発生元の要素。</param>
	/// <returns>解決されたアルバムオブジェクト。取得できない場合は <c>null</c>。</returns>
	private AlbumObject? ResolveAlbum(object sender) {
		if (sender is FrameworkElement { Tag: AlbumObject tagAlbum }) {
			return tagAlbum;
		}
		if (sender is TreeViewItem treeViewItem && this.AlbumTreeView.ItemFromContainer(treeViewItem) is AlbumObject itemAlbum) {
			return itemAlbum;
		}
		if (sender is FrameworkElement { DataContext: AlbumObject dataContextAlbum }) {
			return dataContextAlbum;
		}
		return null;
	}

	/// <summary>
	/// グリッド・リストからドラッグされたアイテムがアルバムの上に入ったとき、受け入れ可否やハイライトを更新します。
	/// </summary>
	/// <param name="sender">ドロップ先のツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void TreeViewItem_DragEnter(object sender, DragEventArgs e) {
		this.HandleItemDragOver(sender, e);
	}

	/// <summary>
	/// グリッド・リストからドラッグされたアイテムがアルバムの上に来たとき、追加できることを示します。
	/// </summary>
	/// <param name="sender">ドロップ先のツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void TreeViewItem_DragOver(object sender, DragEventArgs e) {
		this.HandleItemDragOver(sender, e);
	}

	/// <summary>
	/// ツリー項目上のドラッグオーバー時の受け入れ判定・ハイライト・自動展開タイマー制御を行います。
	/// </summary>
	/// <param name="sender">ドロップ先のツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void HandleItemDragOver(object sender, DragEventArgs e) {
		if (!MediaItemDragData.HasMediaItemIds(e.DataView)) {
			return;
		}
		if (sender is not TreeViewItem treeViewItem || this.ResolveAlbum(sender) is not { } album) {
			this.ClearDragOverState();
			return;
		}

		e.Handled = true;
		var canDrop = AlbumRepositoryViewModel.CanDropMediaItems(album);
		this.UpdateDragOverState(treeViewItem, album, canDrop);

		if (canDrop) {
			e.AcceptedOperation = DataPackageOperation.Copy;
			e.DragUIOverride.Caption = this._stringProvider.GetString("AlbumRepository_DropToAddCaption", album.AlbumName);
		} else {
			// スマートアルバムには検索条件で集まるので、ファイルを直接は追加できない
			e.AcceptedOperation = DataPackageOperation.None;
		}
	}

	/// <summary>
	/// グリッド・リストからドラッグされたアイテムがツリー項目から離れたとき、ハイライトと自動展開タイマーを解除します。
	/// </summary>
	/// <param name="sender">離れたツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void TreeViewItem_DragLeave(object sender, DragEventArgs e) {
		if (ReferenceEquals(sender, this._dragOverItem) || ReferenceEquals(sender, this._pendingAutoExpandItem)) {
			this.ClearDragOverState();
		}
		if (sender is TreeViewItem leftItem) {
			this.ResetItemVisualState(leftItem);
		}
	}

	/// <summary>
	/// ツリー項目以外の空白領域へドラッグが移動したとき、ハイライトと自動展開タイマーを解除します。
	/// </summary>
	/// <param name="sender">イベント発生元のツリービュー。</param>
	/// <param name="e">イベント引数。</param>
	private void AlbumTreeView_DragOver(object sender, DragEventArgs e) {
		if (!MediaItemDragData.HasMediaItemIds(e.DataView)) {
			return;
		}
		this.ClearDragOverState();
		e.AcceptedOperation = DataPackageOperation.None;
		e.Handled = true;
	}

	/// <summary>
	/// ドラッグがツリービューの外へ出たとき、ハイライトと自動展開タイマーを解除します。
	/// </summary>
	/// <param name="sender">イベント発生元のツリービュー。</param>
	/// <param name="e">イベント引数。</param>
	private void AlbumTreeView_DragLeave(object sender, DragEventArgs e) {
		this.ClearDragOverState();
	}

	/// <summary>
	/// グリッド・リストからドラッグされたアイテムをアルバムに追加します。
	/// </summary>
	/// <param name="sender">ドロップ先のツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private async void TreeViewItem_Drop(object sender, DragEventArgs e) {
		this.ClearDragOverState();
		if (sender is TreeViewItem droppedItem) {
			this.ResetItemVisualState(droppedItem);
		}
		if (this.ResolveAlbum(sender) is not { } album
			|| !AlbumRepositoryViewModel.CanDropMediaItems(album)
			|| this.ViewModel is not { } vm
			|| !MediaItemDragData.HasMediaItemIds(e.DataView)) {
			return;
		}

		e.Handled = true;
		var dataView = e.DataView;
		var deferral = e.GetDeferral();
		await UiActionHelper.RunSafelyAsync(async () => {
			IReadOnlyList<long> ids;
			try {
				ids = await MediaItemDragData.GetMediaItemIdsAsync(dataView);
			} finally {
				deferral.Complete();
			}
			if (ids.Count == 0) {
				return;
			}
			await vm.AddItemsAsync(album, ids);
		}, "アルバムへの追加");
	}

	/// <summary>
	/// ドラッグオーバー中の項目ハイライトと親アルバム自動展開タイマーを更新します。
	/// </summary>
	/// <param name="item">現在のドラッグ先ツリー項目。</param>
	/// <param name="album">対応するアルバム。</param>
	/// <param name="canDrop">ドロップを受け入れ可能かどうか。</param>
	private void UpdateDragOverState(TreeViewItem item, AlbumObject album, bool canDrop) {
		if (this._dragOverItem is not null && !ReferenceEquals(this._dragOverItem, item)) {
			SetDropHighlight(this._dragOverItem, false);
			this.ResetItemVisualState(this._dragOverItem);
		}
		if (canDrop) {
			this._dragOverItem = item;
			SetDropHighlight(item, true);
		} else {
			this._dragOverItem = null;
		}

		if (AlbumRepositoryViewModel.ShouldAutoExpandOnDrag(album)) {
			if (!ReferenceEquals(this._pendingAutoExpandAlbum, album)) {
				this.StartAutoExpandTimer(item, album);
			}
		} else {
			this.StopAutoExpandTimer();
		}
	}

	/// <summary>
	/// 折りたたまれた親アルバムを一定時間ホバー後に自動展開するタイマーを開始します。
	/// </summary>
	/// <param name="item">展開対象のツリー項目。</param>
	/// <param name="album">展開対象のアルバム。</param>
	private void StartAutoExpandTimer(TreeViewItem item, AlbumObject album) {
		this.StopAutoExpandTimer();
		this._pendingAutoExpandItem = item;
		this._pendingAutoExpandAlbum = album;
		this._autoExpandTimer ??= this.CreateAutoExpandTimer();
		this._autoExpandTimer.Start();
	}

	/// <summary>
	/// 自動展開用のワンショットタイマーを生成します。
	/// </summary>
	/// <returns>生成されたタイマー。</returns>
	private DispatcherQueueTimer CreateAutoExpandTimer() {
		var timer = this.DispatcherQueue.CreateTimer();
		timer.Interval = TimeSpan.FromMilliseconds(AutoExpandDelayMs);
		timer.IsRepeating = false;
		timer.Tick += this.AutoExpandTimer_Tick;
		return timer;
	}

	/// <summary>
	/// 自動展開タイマーを停止し、保留中の対象参照をクリアします。
	/// </summary>
	private void StopAutoExpandTimer() {
		this._autoExpandTimer?.Stop();
		this._pendingAutoExpandItem = null;
		this._pendingAutoExpandAlbum = null;
	}

	/// <summary>
	/// 自動展開タイマー発火時に、対象の親アルバムを展開します。
	/// </summary>
	/// <param name="sender">タイマー。</param>
	/// <param name="args">イベント引数。</param>
	private void AutoExpandTimer_Tick(DispatcherQueueTimer sender, object args) {
		if (!this.IsLoaded) {
			this.StopAutoExpandTimer();
			return;
		}
		if (this._pendingAutoExpandAlbum is { } album && AlbumRepositoryViewModel.ShouldAutoExpandOnDrag(album)) {
			album.IsExpanded = true;
			if (this._pendingAutoExpandItem is { } item) {
				item.IsExpanded = true;
			}
		}
		this.StopAutoExpandTimer();
	}

	/// <summary>
	/// ドラッグオーバー中のハイライト表示および自動展開タイマーをすべて解除します。
	/// </summary>
	private void ClearDragOverState() {
		if (this._dragOverItem is { } item) {
			SetDropHighlight(item, false);
			this.ResetItemVisualState(item);
			this._dragOverItem = null;
		}
		this.StopAutoExpandTimer();
	}

	/// <summary>
	/// 指定されたツリー項目のドロップ先ハイライト表示を切り替えます。
	/// </summary>
	/// <param name="item">対象のツリー項目。</param>
	/// <param name="isHighlighted">強調表示する場合は <c>true</c>。</param>
	private static void SetDropHighlight(TreeViewItem item, bool isHighlighted) {
		if (item.Content is Grid { Children.Count: > 0 } grid && grid.Children[0] is Border highlightBorder) {
			highlightBorder.Opacity = isHighlighted ? 1 : 0;
		}
	}

	/// <summary>
	/// ドラッグ操作後に <see cref="TreeViewItem"/> が PointerOver 状態で固着しないよう表示状態を復帰させます。
	/// </summary>
	/// <param name="item">対象のツリー項目。</param>
	private void ResetItemVisualState(TreeViewItem item) {
		var targetAlbum = this.ResolveAlbum(item);
		var isSelected = targetAlbum is not null && ReferenceEquals(this.AlbumTreeView.SelectedItem, targetAlbum);
		VisualStateManager.GoToState(item, isSelected ? "Selected" : "Normal", true);
	}

	private async void CreateAlbum_Click(object sender, RoutedEventArgs e) {
		await UiActionHelper.RunSafelyAsync(this.CreateAlbumAsync, "アルバムの作成");
	}

	private async void CreateSmartAlbum_Click(object sender, RoutedEventArgs e) {
		await UiActionHelper.RunSafelyAsync(this.CreateSmartAlbumAsync, "スマートアルバムの作成");
	}

	private async void UpdateSmartAlbumMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: AlbumObject album }) {
			await UiActionHelper.RunSafelyAsync(() => this.UpdateSmartAlbumAsync(album), "スマートアルバムの更新");
		}
	}

	private async void RenameAlbumMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: AlbumObject album }) {
			await UiActionHelper.RunSafelyAsync(() => this.RenameAlbumAsync(album), "アルバム名の変更");
		}
	}

	private async void DeleteAlbumMenuItem_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { Tag: AlbumObject album }) {
			await UiActionHelper.RunSafelyAsync(() => this.ConfirmAndDeleteAlbumAsync(album), "アルバムの削除");
		}
	}

	private void AlbumArea_ContextRequested(UIElement sender, ContextRequestedEventArgs args) {
		if (this.ViewModel is not { IsEmpty.Value: false }) {
			return;
		}
		if (args.OriginalSource is DependencyObject source && IsInsideTreeViewItemOrCheckBox(source, sender)) {
			return;
		}
		if (this.RootGrid.Resources["EmptyAreaContextMenu"] is not MenuFlyout flyout) {
			return;
		}
		if (args.TryGetPosition(sender, out var point)) {
			flyout.ShowAt(sender, new FlyoutShowOptions { Position = point });
		} else {
			flyout.ShowAt(this.RootGrid);
		}
		args.Handled = true;
	}

	/// <summary>
	/// 指定された要素が <see cref="TreeViewItem"/> または <see cref="CheckBox"/> の内部にあるかどうかを判定します。
	/// </summary>
	/// <param name="source">イベント発生元の要素。</param>
	/// <param name="root">探索を打ち切る親要素。</param>
	/// <returns>項目またはチェックボックスの内部にある場合は <c>true</c>。</returns>
	private static bool IsInsideTreeViewItemOrCheckBox(DependencyObject source, DependencyObject root) {
		var current = source;
		while (current != null && current != root) {
			if (current is TreeViewItem or CheckBox) {
				return true;
			}
			current = VisualTreeHelper.GetParent(current);
		}
		return false;
	}

	/// <summary>
	/// 新規アルバム作成ダイアログを表示し、入力されたパスでアルバムを作成します。
	/// </summary>
	private async Task CreateAlbumAsync() {
		if (this.ViewModel is not { } vm || this.XamlRoot is null || this._isDialogOpen) {
			return;
		}
		this._isDialogOpen = true;
		try {
			var dialog = Ioc.Default.GetRequiredService<NewAlbumDialog>();
			dialog.XamlRoot = this.XamlRoot;
			dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;
			var result = await ContentDialogGuard.ShowAsync(dialog);
			if (result == ContentDialogResult.Primary && !string.IsNullOrWhiteSpace(dialog.FullAlbumPath)) {
				await vm.CreateAlbumAsync(dialog.FullAlbumPath);
			}
		} finally {
			this._isDialogOpen = false;
		}
	}

	/// <summary>
	/// 名前を入力するダイアログを表示し、このタブの今の検索条件をスマートアルバムとして保存します。
	/// </summary>
	private async Task CreateSmartAlbumAsync() {
		if (this.ViewModel is not { } vm || this.XamlRoot is null || this._isDialogOpen) {
			return;
		}
		if (!vm.HasSearchConditionsToSave) {
			await this.ShowMessageAsync(this._stringProvider.GetString("AlbumRepository_SmartAlbumNoConditions"));
			return;
		}
		this._isDialogOpen = true;
		try {
			await SmartAlbumDialogHelper.ShowCreateDialogAsync(
				this.XamlRoot,
				this._stringProvider,
				vm.SaveCurrentSearchAsSmartAlbumAsync);
		} finally {
			this._isDialogOpen = false;
		}
	}

	/// <summary>
	/// スマートアルバムの検索条件を、このタブの今の検索条件で置き換えます。
	/// </summary>
	/// <param name="album">対象のスマートアルバム。</param>
	private async Task UpdateSmartAlbumAsync(AlbumObject album) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		if (!vm.HasSearchConditionsToSave) {
			await this.ShowMessageAsync(this._stringProvider.GetString("AlbumRepository_SmartAlbumNoConditions"));
			return;
		}
		if (await vm.UpdateSmartAlbumConditionsAsync(album)) {
			await this.ShowMessageAsync(this._stringProvider.GetString("AlbumRepository_SmartAlbumUpdated", album.AlbumPath));
		}
	}

	/// <summary>
	/// OK ボタンだけのメッセージダイアログを表示します。
	/// </summary>
	/// <param name="message">表示するメッセージ。</param>
	private async Task ShowMessageAsync(string message) {
		if (this.XamlRoot is null || this._isDialogOpen) {
			return;
		}
		this._isDialogOpen = true;
		try {
			var dialog = new ContentDialog {
				XamlRoot = this.XamlRoot,
				Content = message,
				CloseButtonText = this._stringProvider.GetString("DialogButton_OK"),
				DefaultButton = ContentDialogButton.Close
			};
			using var disposable = new CompositeDisposable();
			ThemeHelper.BindTheme(dialog, Ioc.Default.GetRequiredService<IConfigStore>(), disposable);
			await ContentDialogGuard.ShowAsync(dialog);
		} finally {
			this._isDialogOpen = false;
		}
	}

	/// <summary>
	/// アルバム名変更ダイアログを表示し、指定されたアルバムをリネームします。
	/// </summary>
	/// <param name="album">リネーム対象のアルバムオブジェクト。</param>
	private async Task RenameAlbumAsync(AlbumObject album) {
		if (this.ViewModel is not { } vm || this.XamlRoot is null || this._isDialogOpen) {
			return;
		}
		this._isDialogOpen = true;
		try {
			var dialog = Ioc.Default.GetRequiredService<RenameAlbumDialog>();
			dialog.XamlRoot = this.XamlRoot;
			dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;
			dialog.Initialize(album.AlbumPath, newPath => vm.RenameAlbumAsync(album, newPath));
			await ContentDialogGuard.ShowAsync(dialog);
		} finally {
			this._isDialogOpen = false;
		}
	}

	/// <summary>
	/// 削除確認ダイアログを表示し、承認された場合は指定された単アルバムを削除します。
	/// </summary>
	/// <param name="album">削除対象のアルバムオブジェクト。</param>
	private async Task ConfirmAndDeleteAlbumAsync(AlbumObject album) {
		if (this.ViewModel is not { } vm || this.XamlRoot is null || !album.CanDelete || this._isDialogOpen) {
			return;
		}
		this._isDialogOpen = true;
		try {
			var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
			var dialog = new ContentDialog {
				XamlRoot = this.XamlRoot,
				Title = stringProvider.GetString("AlbumRepository_DeleteConfirmation_Title", album.AlbumPath),
				Content = stringProvider.GetString("AlbumRepository_DeleteConfirmation_Content"),
				PrimaryButtonText = stringProvider.GetString("DialogButton_Delete"),
				CloseButtonText = stringProvider.GetString("DialogButton_Cancel"),
				DefaultButton = ContentDialogButton.Close
			};
			using var disposable = new CompositeDisposable();
			ThemeHelper.BindTheme(dialog, Ioc.Default.GetRequiredService<IConfigStore>(), disposable);
			if (await ContentDialogGuard.ShowAsync(dialog) == ContentDialogResult.Primary) {
				await vm.DeleteAlbumAsync(album);
			}
		} finally {
			this._isDialogOpen = false;
		}
	}
}

/// <summary>
/// AlbumRepository の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class AlbumRepositoryUserControl : UserControlBase<AlbumRepositoryViewModel>;