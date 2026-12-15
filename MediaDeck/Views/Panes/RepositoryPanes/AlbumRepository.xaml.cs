using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using MediaDeck.Views.Dialogs;
using MediaDeck.Views.Helpers;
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
	private readonly IStringProvider _stringProvider;
	private bool _isDialogOpen;

	/// <summary>
	/// <see cref="AlbumRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public AlbumRepository() {
		this.InitializeComponent();
		this._stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
	}

	private void TreeViewItem_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		e.Handled = true;
		if (this.ViewModel is not { } vm) {
			return;
		}
		var album = (sender as FrameworkElement)?.DataContext as AlbumObject ?? vm.SelectedAlbum.Value;
		if (album == null) {
			return;
		}
		vm.SelectedAlbum.Value = album;
		if (album.IsSmart || !vm.HasMultipleSearchRows || sender is not FrameworkElement anchor) {
			vm.SetRepositoryConditionCommand.Execute(Unit.Default);
			return;
		}
		SearchRowSelectionMenuHelper.Show(
			anchor,
			e.GetPosition(anchor),
			vm.GetSearchRowOptions(),
			target => vm.ApplyAlbumCondition(album, target));
	}

	/// <summary>
	/// グリッド・リストからドラッグされたアイテムがアルバムの上に来たとき、追加できることを示します。
	/// </summary>
	/// <param name="sender">ドロップ先のツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private void TreeViewItem_DragOver(object sender, DragEventArgs e) {
		// スマートアルバムには検索条件で集まるので、ファイルを直接は追加できない
		if (sender is not FrameworkElement { DataContext: AlbumObject { IsSmart: false } album } || !MediaItemDragData.HasMediaItemIds(e.DataView)) {
			return;
		}
		e.AcceptedOperation = DataPackageOperation.Copy;
		e.DragUIOverride.Caption = this._stringProvider.GetString("AlbumRepository_DropToAddCaption", album.AlbumName);
		e.Handled = true;
	}

	/// <summary>
	/// グリッド・リストからドラッグされたアイテムをアルバムに追加します。
	/// </summary>
	/// <param name="sender">ドロップ先のツリー項目。</param>
	/// <param name="e">イベント引数。</param>
	private async void TreeViewItem_Drop(object sender, DragEventArgs e) {
		if (sender is not FrameworkElement { DataContext: AlbumObject { IsSmart: false } album } || this.ViewModel is not { } vm) {
			return;
		}
		var ids = MediaItemDragData.GetMediaItemIds(e.DataView);
		if (ids.Count == 0) {
			return;
		}
		e.Handled = true;
		await UiActionHelper.RunSafelyAsync(() => vm.AddItemsAsync(album, ids), "アルバムへの追加");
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
		string? duplicatePath = null;
		try {
			var dialog = Ioc.Default.GetRequiredService<NewAlbumDialog>();
			dialog.XamlRoot = this.XamlRoot;
			dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;
			dialog.Title = this._stringProvider.GetString("AlbumRepository_SmartAlbumDialogTitle");
			var result = await ContentDialogGuard.ShowAsync(dialog);
			if (result != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(dialog.FullAlbumPath)) {
				return;
			}
			if (!await vm.CreateSmartAlbumAsync(dialog.FullAlbumPath)) {
				duplicatePath = dialog.FullAlbumPath;
			}
		} finally {
			this._isDialogOpen = false;
		}
		if (duplicatePath != null) {
			await this.ShowMessageAsync(string.Format(this._stringProvider.GetString("AlbumRepository_SmartAlbumDuplicate"), duplicatePath));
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
			await this.ShowMessageAsync(string.Format(this._stringProvider.GetString("AlbumRepository_SmartAlbumUpdated"), album.AlbumPath));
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
				Title = string.Format(stringProvider.GetString("AlbumRepository_DeleteConfirmation_Title"), album.AlbumPath),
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