using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.DependencyInjection;
using CommunityToolkit.WinUI;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Stores.Config;
using MediaDeck.MediaItemTypes.UI.Base.Controls;
using MediaDeck.Services;
using MediaDeck.ViewModels.Help;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Controls;
using MediaDeck.Views.Dialogs;
using MediaDeck.Views.Helpers;
using MediaDeck.Views.Thumbnails;
using MediaDeck.Views.Tools;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Serilog;
using Windows.ApplicationModel.DataTransfer;
using Windows.Storage;
using Windows.System;
using Windows.UI.Core;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// 各種メディアビューアペインの基底クラス。
/// 選択変更、ダブルタップ実行、コンテキストメニュー、Ctrl+ホイールによるズームなどの共通UI動作を提供します。
/// </summary>
/// <typeparam name="T">ビューアの ViewModel 型。</typeparam>
public abstract class ViewerPaneBase<T> : UserControlBase<T> where T : ViewerPaneViewModelBase {
	private const string OpenWithIconGlyph = "\uE7AC";
	private const string PlayFromThumbnailIconGlyph = "\uE768";
	private const string OpenFolderIconGlyph = "\uE838";
	private const string CopyIconGlyph = "\uE8C8";
	private const string CopyImageIconGlyph = "\uE8B9";
	private const string CopyFileIconGlyph = "\uE8A5";
	private const string CompareIconGlyph = "\uE89A";
	private const string AddFavoriteIconGlyph = "\uEB51";
	private const string RemoveFavoriteIconGlyph = "\uEB52";
	private const string AlbumIconGlyph = "\uE8FD";
	private const string CreateAlbumIconGlyph = "\uE710";
	private const string ReanalyzeIconGlyph = "\uE8FE";
	private const string RecreateThumbnailIconGlyph = "\uEB9F";
	private const string UpdateMetadataIconGlyph = "\uE72C";
	private const string ImportAnnotationsIconGlyph = "\uE8B5";
	private const string RemoveFileIconGlyph = "\uE738";
	private const string RecycleFileIconGlyph = "\uE74D";
	private const string RenameFileIconGlyph = "\uE8AC";
	private const string MoveFileIconGlyph = "\uE8DE";

	private readonly IWindowService _windowService;
	protected readonly IStringProvider _stringProvider;
	private int _contextMenuOpeningVersion;
	private bool _isDialogOpen;

	/// <summary>
	/// 一覧のファイルをキーで操作できるビューアかどうか。
	/// </summary>
	private bool _hasListKeyboardShortcuts;

	/// <summary>
	/// <see cref="ViewerPaneBase{T}"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	protected ViewerPaneBase() {
		this._windowService = Ioc.Default.GetRequiredService<IWindowService>();
		this._stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		// エクスプローラーなどアプリの外から落としたファイル・フォルダを登録する
		this.AllowDrop = true;
		this.DragOver += this.OnExternalDragOver;
		this.Drop += this.OnExternalDrop;
	}

	/// <summary>
	/// アプリの外からファイル・フォルダがドラッグされてきたとき、登録できることを示します。
	/// アプリ内のアイテムのドラッグは対象外です。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnExternalDragOver(object sender, DragEventArgs e) {
		if (!IsExternalFileDrop(e.DataView)) {
			return;
		}
		e.AcceptedOperation = DataPackageOperation.Copy;
		e.DragUIOverride.Caption = this._stringProvider.GetString("Viewer_DropToRegister_Caption");
		e.Handled = true;
	}

	/// <summary>
	/// アプリの外から落とされたファイル・フォルダを登録します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private async void OnExternalDrop(object sender, DragEventArgs e) {
		if (!IsExternalFileDrop(e.DataView)) {
			return;
		}
		e.Handled = true;
		var dataView = e.DataView;
		var deferral = e.GetDeferral();
		await UiActionHelper.RunSafelyAsync(async () => {
			string[] paths;
			try {
				var items = await dataView.GetStorageItemsAsync();
				paths = [.. items.Select(x => x.Path).Where(x => !string.IsNullOrEmpty(x))];
			} finally {
				deferral.Complete();
			}
			await this.RegisterDroppedPathsAsync(paths);
		}, "ドロップしたファイルの登録");
	}

	/// <summary>
	/// アプリの外からドラッグされたファイル・フォルダかどうかを判定します。
	/// </summary>
	/// <param name="dataView">ドラッグされているデータ。</param>
	/// <returns>アプリの外からのファイル・フォルダの場合は <c>true</c>。</returns>
	private static bool IsExternalFileDrop(DataPackageView dataView) {
		return dataView.Contains(StandardDataFormats.StorageItems) && !MediaItemDragData.HasMediaItemIds(dataView);
	}

	/// <summary>
	/// 落とされたファイル・フォルダを登録します。登録済みフォルダの中にあるものはそのまま登録し、
	/// 外にあるものはフォルダ（ファイルの場合はその親フォルダ）をライブラリへ追加するか確認してから追加・スキャンします。
	/// </summary>
	/// <param name="paths">落とされたファイル・フォルダのパス。</param>
	/// <returns>非同期タスク。</returns>
	private async Task RegisterDroppedPathsAsync(string[] paths) {
		if (paths.Length == 0) {
			return;
		}
		var registrar = Ioc.Default.GetRequiredService<ExternalDropRegistrar>();
		var plan = registrar.CreatePlan(paths);
		if (plan.InsideRegisteredFolders.Count > 0) {
			await registrar.RegisterAsync(plan.InsideRegisteredFolders);
		}
		if (plan.FoldersToAdd.Count == 0 || this.XamlRoot is null || this._isDialogOpen) {
			return;
		}

		this._isDialogOpen = true;
		try {
			var confirmed = await this.ShowConfirmationAsync(
				this._stringProvider.GetString("Viewer_AddFolderDialog_Title"),
				this._stringProvider.GetString("Viewer_AddFolderDialog_Content", string.Join(Environment.NewLine, plan.FoldersToAdd)),
				this._stringProvider.GetString("DialogButton_AddFolder"),
				ContentDialogButton.Primary);
			if (confirmed) {
				await registrar.AddFoldersAndScanAsync(plan.FoldersToAdd);
			}
		} finally {
			this._isDialogOpen = false;
		}
	}

	/// <summary>
	/// リストコントロールの選択項目変更ハンドラ。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	protected virtual void List_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (this.ViewModel is not { } vm) {
			return;
		}
		if (sender is ListViewBase listViewBase) {
			vm.MediaContentLibraryViewModel.SelectedFiles.Value = listViewBase.SelectedItems.Select(x => x as IMediaItemViewModel).Where(x => x is { }).ToArray()!;
			vm.MediaContentLibraryViewModel.SelectedFile.Value = listViewBase.SelectedItem as IMediaItemViewModel;
		} else if (sender is ListBox listBox) {
			vm.MediaContentLibraryViewModel.SelectedFiles.Value = listBox.SelectedItems.Select(x => x as IMediaItemViewModel).Where(x => x is { }).ToArray()!;
			vm.MediaContentLibraryViewModel.SelectedFile.Value = listBox.SelectedItem as IMediaItemViewModel;
		}
	}

	/// <summary>
	/// ファイルアイテムのダブルタップハンドラ。既定のプログラムまたは関連付けで実行します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	protected async void File_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		if (sender is not Grid grid) {
			return;
		}
		if (grid.DataContext is not IMediaItemViewModel fileViewModel) {
			return;
		}
		await FileExecutionHelper.ExecuteSafelyAsync(fileViewModel.ExecuteFileAsync);
	}

	/// <summary>
	/// リストコントロールのダブルタップハンドラ。アイテムの余白も含めて、ダブルタップされたファイルを既定のプログラムまたは関連付けで実行します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	protected async void List_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e) {
		if (sender is not DependencyObject parentControl
			|| FindMediaItem(e.OriginalSource as DependencyObject, parentControl) is not { } target) {
			return;
		}
		e.Handled = true;
		await FileExecutionHelper.ExecuteSafelyAsync(target.Item.ExecuteFileAsync);
	}

	/// <summary>
	/// リストコントロールにキーボードショートカットを登録します。
	/// アイテムコンテナーが Enter を処理済みにしても動作するよう、処理済みイベントも受け取ります。
	/// </summary>
	/// <param name="listControl">対象のリストコントロール。</param>
	protected void RegisterListKeyboardShortcuts(ListViewBase listControl) {
		this._hasListKeyboardShortcuts = true;
		listControl.AddHandler(KeyDownEvent, new KeyEventHandler(this.List_KeyDown), handledEventsToo: true);
	}

	/// <summary>
	/// リストコントロールのアイテムを、ファイルとしてアプリの外（エクスプローラーやチャットなど）へドラッグできるようにします。
	/// 選択中のアイテムをドラッグした場合は選択中のすべてが対象になります。
	/// </summary>
	/// <param name="listControl">対象のリストコントロール。</param>
	protected void RegisterDragOut(ListViewBase listControl) {
		listControl.CanDragItems = true;
		// アプリ内での並べ替えはしない。表示順は並べ替え条件で決まるため
		listControl.CanReorderItems = false;
		listControl.DragItemsStarting += this.List_DragItemsStarting;
	}

	/// <summary>
	/// アイテムのドラッグ開始ハンドラ。ドラッグするファイルを、エクスプローラーへ渡せる形式で設定します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void List_DragItemsStarting(object sender, DragItemsStartingEventArgs e) {
		var items = e.Items.OfType<IMediaItemViewModel>().ToArray();
		var paths = ViewerPaneViewModelBase.GetDistinctFilePaths(items)
			.Where(x => File.Exists(x) || Directory.Exists(x))
			.ToArray();
		if (items.Length == 0) {
			e.Cancel = true;
			return;
		}
		// 移動を許すと、ドロップ先によってはライブラリのファイルが元の場所から消えるため、コピーだけにする
		e.Data.RequestedOperation = DataPackageOperation.Copy;
		// アルバムツリーへのドロップ用。ファイルが見つからないアイテムもアルバムには追加できる
		MediaItemDragData.SetMediaItemIds(e.Data, items.Select(x => x.FileModel.Id));
		if (paths.Length > 0) {
			e.Data.SetDataProvider(StandardDataFormats.StorageItems, request => _ = ProvideStorageItemsAsync(request, paths));
		}
	}

	/// <summary>
	/// ドロップ先から要求されたときに、ドラッグしたファイル・フォルダを渡します。
	/// </summary>
	/// <param name="request">データ要求。</param>
	/// <param name="paths">渡すファイル・フォルダのフルパス一覧。</param>
	/// <returns>非同期タスク。</returns>
	private static async Task ProvideStorageItemsAsync(DataProviderRequest request, string[] paths) {
		var deferral = request.GetDeferral();
		try {
			var items = new List<IStorageItem>(paths.Length);
			foreach (var path in paths) {
				// ドラッグ中に削除・移動されたものは渡さない
				if (File.Exists(path)) {
					items.Add(await StorageFile.GetFileFromPathAsync(path));
				} else if (Directory.Exists(path)) {
					items.Add(await StorageFolder.GetFolderFromPathAsync(path));
				}
			}
			request.SetData(items);
		} catch (Exception ex) {
			Log.Error(ex, "ドラッグしたファイルの受け渡しに失敗しました。Count={Count}", paths.Length);
		} finally {
			deferral.Complete();
		}
	}

	/// <summary>
	/// リストコントロールのキー入力ハンドラ。
	/// フォーカスがアイテム上にあるとき、選択中のファイルを、キーに割り当てた操作（<see cref="GetFileShortcut"/>）・数字キーでの評価・F でのお気に入りの対象にします。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private async void List_KeyDown(object sender, KeyRoutedEventArgs e) {
		// キーの押しっぱなしによる連続実行と、ヘッダー等アイテム以外にフォーカスがある場合は対象外
		if (e.KeyStatus.WasKeyDown || e.OriginalSource is not SelectorItem) {
			return;
		}
		if (this.TryHandleRateKey(e) || this.TryHandleFavoriteKey(e)) {
			return;
		}
		if (this.ViewModel?.MediaContentLibraryViewModel.SelectedFile.Value is not { } selectedFile
			|| this.GetFileShortcut(KeyboardInputHelper.GetModifiers(), e.Key, selectedFile) is not { } shortcut) {
			return;
		}
		e.Handled = true;
		await shortcut();
	}

	/// <summary>
	/// 押されたキーに割り当てた、選択中のファイルへの操作を取得します。
	/// </summary>
	/// <param name="modifiers">押されている修飾キー。</param>
	/// <param name="key">押されたキー。</param>
	/// <param name="file">選択中のファイル。複数選択しているときは、操作ごとに選択中のすべてが対象になります。</param>
	/// <returns>実行する操作。割り当てがない場合は <c>null</c>。</returns>
	private Func<Task>? GetFileShortcut(VirtualKeyModifiers modifiers, VirtualKey key, IMediaItemViewModel file) {
		return (modifiers, key) switch {
			(VirtualKeyModifiers.None, VirtualKey.Enter) => () => FileExecutionHelper.ExecuteSafelyAsync(file.ExecuteFileAsync),
			(VirtualKeyModifiers.None, VirtualKey.F2) => () => UiActionHelper.RunSafelyAsync(() => this.ShowRenameFileDialogAsync(file), "ファイル名の変更"),
			(VirtualKeyModifiers.None, VirtualKey.Delete) => () => UiActionHelper.RunSafelyAsync(() => this.ConfirmAndRemoveFilesAsync(file), "ファイルの登録の削除"),
			(VirtualKeyModifiers.Shift, VirtualKey.Delete) => () => UiActionHelper.RunSafelyAsync(() => this.ConfirmAndMoveToRecycleBinAsync(file), "ごみ箱への移動"),
			(VirtualKeyModifiers.Control, VirtualKey.C) => () => UiActionHelper.RunSafelyAsync(() => this.CopyFilesAsync(file), "ファイルのコピー"),
			(VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, VirtualKey.C) => () => RunAsync(() => this.CopyFilePaths(file)),
			(VirtualKeyModifiers.Control, VirtualKey.E) => () => RunAsync(() => this.ViewModel?.ShowInExplorer(file)),
			(VirtualKeyModifiers.Control, VirtualKey.D) => () => RunAsync(() => this.CompareSelectedFiles(file)),
			(VirtualKeyModifiers.Control, VirtualKey.M) => () => UiActionHelper.RunSafelyAsync(() => this.ShowMoveFilesDialogAsync(file), "ファイルの移動"),
			_ => null,
		};

		static Task RunAsync(Action action) {
			action();
			return Task.CompletedTask;
		}
	}

	/// <summary>
	/// 選択中の画像を並べて比較します。比較できる組み合わせ（画像を 2～4 枚選択）でないときは何もしません。
	/// </summary>
	/// <param name="file">選択中のファイル。</param>
	private void CompareSelectedFiles(IMediaItemViewModel file) {
		if (this.ViewModel is not { } viewModel) {
			return;
		}
		var files = viewModel.ResolveContextMenuTargetFiles(file);
		if (viewModel.CanCompareFiles(files)) {
			viewModel.CompareFiles(files);
		}
	}

	/// <summary>
	/// 押されたキーがお気に入りを切り替えるキー（F）のとき、選択中のすべてのファイルのお気に入りを切り替えて結果を表示します。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	/// <returns>お気に入りを切り替えた場合は <c>true</c>。</returns>
	private bool TryHandleFavoriteKey(KeyRoutedEventArgs e) {
		if (!KeyboardInputHelper.IsFavoriteKey(e, this.XamlRoot) || this.ViewModel?.MediaContentLibraryViewModel is not { } library) {
			return false;
		}
		IMediaItemModel[] files = [.. (library.SelectedFiles.Value ?? []).Select(x => x.FileModel)];
		if (library.FavoriteToggle.ToggleByShortcut(files) is not { } feedback) {
			return false;
		}
		e.Handled = true;
		this.ActiveRateFeedbackOverlay?.Show(feedback);
		return true;
	}

	/// <summary>
	/// 数字キーで付けた評価を出す表示を取得します。キーで評価を付けられないビューアでは <c>null</c> です。
	/// </summary>
	protected virtual RateFeedbackOverlay? ActiveRateFeedbackOverlay {
		get {
			return null;
		}
	}

	/// <summary>
	/// 押されたキーが評価を付けるキー（1～5、未評価に戻す 0。テンキーも可）のとき、評価を付けて結果を表示します。
	/// 押しっぱなしの繰り返し、修飾キーとの組み合わせ、文字の入力中、ダイアログやメニューの表示中は対象外です。
	/// 1 回の入力を二重に処理しないよう、付けたときは処理済みにし、処理済みの入力は受け付けません。
	/// </summary>
	/// <param name="e">キー入力のイベント引数。</param>
	/// <returns>評価を付けた場合は <c>true</c>。</returns>
	protected bool TryHandleRateKey(KeyRoutedEventArgs e) {
		if (KeyboardInputHelper.GetPressedRate(e, this.XamlRoot) is not { } rate
			|| this.ViewModel?.RateShortcut is not { } rateShortcut
			|| this.ApplyRate(rateShortcut, rate) is not { } feedback) {
			return false;
		}
		e.Handled = true;
		this.ActiveRateFeedbackOverlay?.Show(feedback);
		return true;
	}

	/// <summary>
	/// 評価を付けます。既定では、選択中のすべてのファイルに付けます。
	/// </summary>
	/// <param name="rateShortcut">数字キーで評価を付ける操作の ViewModel。</param>
	/// <param name="rate">付ける評価。</param>
	/// <returns>画面に出す結果。対象のファイルがない場合は <c>null</c>。</returns>
	protected virtual RateFeedback? ApplyRate(RateShortcutViewModel rateShortcut, int rate) {
		return rateShortcut.Apply(this.ViewModel?.MediaContentLibraryViewModel.SelectedFiles.Value ?? [], rate);
	}

	/// <summary>
	/// ファイルアイテムのメニューが求められたときのハンドラ。共通コンテキストメニューを構築して表示します。
	/// 右クリックと長押しのほか、アイテムにフォーカスがあるときの Shift+F10 とメニューキーでも呼ばれます。
	/// 選択に含まれないアイテムで開いたときは、操作の対象が分かるように、そのアイテムを選択します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	protected void List_ContextRequested(UIElement sender, ContextRequestedEventArgs args) {
		if (sender is not FrameworkElement parentControl || this.ViewModel is null) {
			return;
		}

		if (FindMediaItem(args.OriginalSource as DependencyObject, parentControl) is not { } target) {
			return;
		}

		if (sender is ListViewBase list && !list.SelectedItems.Contains(target.Item)) {
			list.SelectedItem = target.Item;
		}

		// キーボードから開いたときは位置がないため、アイテムの下に出す
		var showOptions = args.TryGetPosition(target.Element, out var position)
			? new FlyoutShowOptions { Position = position }
			: new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };
		this.CreateFileContextMenu(target.Item).ShowAt(target.Element, showOptions);
		args.Handled = true;
	}

	/// <summary>
	/// ビジュアルツリーを親方向へ遡り、操作されたメディアアイテムとその要素を検索します。
	/// アイテムの余白はコンテナーが入力を受け取り、その DataContext はアイテムではないため、コンテナーの Content も確認します。
	/// </summary>
	/// <param name="source">探索開始要素。</param>
	/// <param name="root">探索を打ち切る親要素。</param>
	/// <returns>見つかった要素とメディアアイテム。存在しない場合は <c>null</c>。</returns>
	private static (FrameworkElement Element, IMediaItemViewModel Item)? FindMediaItem(DependencyObject? source, DependencyObject root) {
		var current = source;
		while (current != null && !ReferenceEquals(current, root)) {
			if (current is FrameworkElement { DataContext: IMediaItemViewModel dataContextItem } element) {
				return (element, dataContextItem);
			}
			if (current is SelectorItem { Content: IMediaItemViewModel contentItem } container) {
				return (container, contentItem);
			}
			current = VisualTreeHelper.GetParent(current);
		}
		return null;
	}

	/// <summary>
	/// メディアアイテム用のコンテキストメニューを構築します。
	/// </summary>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	/// <returns>構築された <see cref="MenuFlyout"/>。</returns>
	private MenuFlyout CreateFileContextMenu(IMediaItemViewModel targetFile) {
		var menuFlyout = new MenuFlyout();

		this.AddOpenAndLinkSection(menuFlyout, targetFile);
		menuFlyout.Items.Add(new MenuFlyoutSeparator());
		this.AddCollectionSection(menuFlyout, targetFile);
		menuFlyout.Items.Add(new MenuFlyoutSeparator());
		this.AddMaintenanceSection(menuFlyout, targetFile);
		menuFlyout.Items.Add(new MenuFlyoutSeparator());
		if (this.AddFileOperationSection(menuFlyout, targetFile)) {
			menuFlyout.Items.Add(new MenuFlyoutSeparator());
		}
		this.AddDeleteSection(menuFlyout, targetFile);

		return menuFlyout;
	}

	/// <summary>
	/// 「開く・外部連携」セクションのメニュー項目を追加します。
	/// </summary>
	/// <param name="menuFlyout">追加先のメニュー。</param>
	/// <param name="targetFile">対象のメディアアイテム。</param>
	private void AddOpenAndLinkSection(MenuFlyout menuFlyout, IMediaItemViewModel targetFile) {
		var viewModel = this.ViewModel!;
		this.AddOpenItem(menuFlyout, viewModel.GetOpenChoices(targetFile), targetFile);
		this.AddOpenFromThumbnailPositionItem(menuFlyout, viewModel.GetThumbnailPositionChoices(targetFile), targetFile);

		var openFolderItem = CreateMenuItem(
			this._stringProvider.GetString("Viewer_ContextOpenFolder"),
			OpenFolderIconGlyph,
			(_, _) => this.ViewModel?.ShowInExplorer(targetFile));
		this.SetShortcutText(openFolderItem, "Ctrl E");
		menuFlyout.Items.Add(openFolderItem);

		var copyPathItem = CreateMenuItem(
			this._stringProvider.GetString("Viewer_ContextCopyFilePath"),
			CopyIconGlyph,
			(_, _) => this.CopyFilePaths(targetFile));
		this.SetShortcutText(copyPathItem, "Ctrl Shift C");
		menuFlyout.Items.Add(copyPathItem);

		var copyFileItem = CreateMenuItem(
			this._stringProvider.GetString("Viewer_ContextCopyFile"),
			CopyFileIconGlyph,
			async (_, _) => await UiActionHelper.RunSafelyAsync(() => this.CopyFilesAsync(targetFile), "ファイルのコピー"));
		this.SetShortcutText(copyFileItem, "Ctrl C");
		menuFlyout.Items.Add(copyFileItem);

		// 画像として貼り付けられるのは画像だけなので、画像以外では出さない
		if (ViewerPaneViewModelBase.CanCopyImage(targetFile)) {
			menuFlyout.Items.Add(CreateMenuItem(
				this._stringProvider.GetString("Viewer_ContextCopyImage"),
				CopyImageIconGlyph,
				async (_, _) => await UiActionHelper.RunSafelyAsync(() => this.CopyImageAsync(targetFile), "画像のコピー")));
		}

		// 比較できる組み合わせ（画像を 2～4 枚選択）のときだけ出す
		var targetFiles = viewModel.ResolveContextMenuTargetFiles(targetFile);
		if (viewModel.CanCompareFiles(targetFiles)) {
			var compareItem = CreateMenuItem(
				this._stringProvider.GetString("Viewer_ContextCompare"),
				CompareIconGlyph,
				(_, _) => this.ViewModel?.CompareFiles(targetFiles));
			this.SetShortcutText(compareItem, "Ctrl D");
			menuFlyout.Items.Add(compareItem);
		}
	}

	/// <summary>
	/// 登録したプログラムで開くメニュー項目を追加します。開き方が 2 つ以上あるときは、「開く」のサブメニューにまとめます。
	/// </summary>
	/// <param name="menuFlyout">追加先のメニュー。</param>
	/// <param name="choices">開き方の一覧。空の場合は何も追加しません。</param>
	/// <param name="targetFile">対象のメディアアイテム。</param>
	private void AddOpenItem(MenuFlyout menuFlyout, IReadOnlyList<OpenMenuChoice> choices, IMediaItemViewModel targetFile) {
		if (choices.Count == 0) {
			return;
		}
		var text = choices is [var single] ? this.GetOpenText(single, isInSubMenu: false) : this._stringProvider.GetString("Viewer_ContextOpen");
		menuFlyout.Items.Add(this.CreateItemOrSubMenu(text, OpenWithIconGlyph, choices, choice => this.ExecuteExternalProgramAsync(choice.Program!, targetFile)));
	}

	/// <summary>
	/// サムネイルの位置を持つメディア種別（動画・PDF・アーカイブ）のとき、「サムネイルの位置から再生」（PDF とアーカイブは「サムネイルのページから表示」）を追加します。
	/// 開き方が 2 つ以上あるときは、サブメニューにまとめます。サムネイルの位置が記録されていない場合は、項目を無効にします。
	/// </summary>
	/// <param name="menuFlyout">追加先のメニュー。</param>
	/// <param name="choices">開き方の一覧。空の場合は何も追加しません。</param>
	/// <param name="targetFile">対象のメディアアイテム。</param>
	private void AddOpenFromThumbnailPositionItem(MenuFlyout menuFlyout, IReadOnlyList<OpenMenuChoice> choices, IMediaItemViewModel targetFile) {
		if (choices.Count == 0) {
			return;
		}
		var textKey = targetFile.MediaType == MediaType.Video ? "Viewer_ContextPlayFromThumbnail" : "Viewer_ContextShowFromThumbnailPage";
		var item = this.CreateItemOrSubMenu(this._stringProvider.GetString(textKey), PlayFromThumbnailIconGlyph, choices, choice => this.OpenFromThumbnailPositionAsync(choice, targetFile));
		item.IsEnabled = ViewerPaneViewModelBase.GetThumbnailPosition(targetFile) is not null;
		menuFlyout.Items.Add(item);
	}

	/// <summary>
	/// 開き方が 1 つだけならそのまま選べる項目を、2 つ以上なら開き方を並べたサブメニューを生成します。
	/// </summary>
	/// <param name="text">項目またはサブメニューの表示文字列。</param>
	/// <param name="iconGlyph">アイコングリフ。</param>
	/// <param name="choices">開き方の一覧（1 つ以上）。</param>
	/// <param name="open">選んだ開き方で開く処理。</param>
	/// <returns>生成されたメニュー項目。</returns>
	private MenuFlyoutItemBase CreateItemOrSubMenu(string text, string iconGlyph, IReadOnlyList<OpenMenuChoice> choices, Func<OpenMenuChoice, Task> open) {
		if (choices is [var single]) {
			return CreateMenuItem(text, iconGlyph, async (_, _) => await open(single));
		}
		var subMenu = new MenuFlyoutSubItem {
			Text = text,
			Icon = CreateFontIcon(iconGlyph),
		};
		foreach (var choice in choices) {
			var item = new MenuFlyoutItem { Text = this.GetOpenText(choice, isInSubMenu: true) };
			item.Click += async (_, _) => await open(choice);
			subMenu.Items.Add(item);
		}
		return subMenu;
	}

	/// <summary>
	/// 開き方の表示文字列を取得します。サブメニューの中では「VLC（既定）」のように名前だけにし、1 つだけでそのまま出すときは「VLC で開く（既定）」のようにします。
	/// </summary>
	/// <param name="choice">開き方。</param>
	/// <param name="isInSubMenu">サブメニューの中に並べるかどうか。</param>
	/// <returns>表示文字列。</returns>
	private string GetOpenText(OpenMenuChoice choice, bool isInSubMenu) {
		var name = choice.Program?.GetDisplayName();
		string text;
		if (choice.IsInMediaDeck) {
			text = this._stringProvider.GetString(isInSubMenu ? "AppName" : "Viewer_ContextOpenInMediaDeck");
		} else if (string.IsNullOrWhiteSpace(name)) {
			// 名前が決まらないのは、表示名を付けていない「Windows の既定のアプリ」の設定（パスが空）だけ
			text = this._stringProvider.GetString(isInSubMenu ? "Execution_WindowsDefaultApp" : "Viewer_ContextOpenWithWindowsDefaultApp");
		} else {
			text = isInSubMenu ? name : this._stringProvider.GetString("Viewer_ContextOpenWithFormat", name);
		}
		return choice.IsDefault ? this._stringProvider.GetString("Viewer_ContextDefaultFormat", text) : text;
	}

	/// <summary>
	/// 「コレクション整理」セクションのメニュー項目を追加します。
	/// </summary>
	/// <param name="menuFlyout">追加先のメニュー。</param>
	/// <param name="targetFile">対象のメディアアイテム。</param>
	private void AddCollectionSection(MenuFlyout menuFlyout, IMediaItemViewModel targetFile) {
		this.AddFavoriteItem(menuFlyout, targetFile);

		var addRoot = new MenuFlyoutSubItem {
			Text = this._stringProvider.GetString("Viewer_ContextAddToAlbum"),
			Icon = CreateFontIcon(AlbumIconGlyph),
		};

		// 読み込み完了前や取得失敗時にもサブメニューが空にならないよう、新規作成項目を先行配置する
		addRoot.Items.Add(this.CreateNewAlbumMenuItem(targetFile));
		menuFlyout.Items.Add(addRoot);

		var version = ++this._contextMenuOpeningVersion;
		_ = this.PopulateRecentAlbumsAsync(addRoot, targetFile, version);
	}

	/// <summary>
	/// 対象のファイルをお気に入りに追加するメニュー項目を追加します。すべてお気に入りのときは、外す項目にします。
	/// </summary>
	/// <param name="menuFlyout">追加先のメニュー。</param>
	/// <param name="targetFile">対象のメディアアイテム。</param>
	private void AddFavoriteItem(MenuFlyout menuFlyout, IMediaItemViewModel targetFile) {
		var viewModel = this.ViewModel!;
		IMediaItemModel[] files = [.. viewModel.ResolveContextMenuTargetFiles(targetFile).Select(x => x.FileModel)];
		var isFavorite = files.All(x => x.IsFavorite);
		var favoriteItem = CreateMenuItem(
			this._stringProvider.GetString(isFavorite ? "Favorite_Remove" : "Favorite_Add"),
			isFavorite ? RemoveFavoriteIconGlyph : AddFavoriteIconGlyph,
			(_, _) => viewModel.MediaContentLibraryViewModel.FavoriteToggle.Set(files, !isFavorite),
			isFavorite ? null : this._stringProvider.GetString("Favorite_Add_ToolTip"));
		this.SetShortcutText(favoriteItem, "F");
		menuFlyout.Items.Add(favoriteItem);
	}

	/// <summary>
	/// 一覧のハートが押されたときのハンドラ。選択にかかわらず、押したファイルだけのお気に入りを切り替えます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	protected void FavoriteButton_Click(object sender, RoutedEventArgs e) {
		if (sender is FrameworkElement { DataContext: IMediaItemViewModel item }) {
			IMediaItemModel[] files = [item.FileModel];
			this.ViewModel?.MediaContentLibraryViewModel.FavoriteToggle.Toggle(files);
		}
	}

	/// <summary>
	/// 「メディアメンテナンス」セクションのメニュー項目を追加します。
	/// </summary>
	/// <param name="menuFlyout">追加先のメニュー。</param>
	/// <param name="targetFile">対象のメディアアイテム。</param>
	private void AddMaintenanceSection(MenuFlyout menuFlyout, IMediaItemViewModel targetFile) {
		menuFlyout.Items.Add(CreateMenuItem(
			this._stringProvider.GetString("Viewer_ContextReanalyze"),
			ReanalyzeIconGlyph,
			async (_, _) => await UiActionHelper.RunSafelyAsync(() => this.ReanalyzeFilesAsync(targetFile), "ファイルの再解析"),
			this._stringProvider.GetString("Viewer_ContextReanalyze_ToolTip")));

		menuFlyout.Items.Add(CreateMenuItem(
			this._stringProvider.GetString("Viewer_ContextUpdateMetadata"),
			UpdateMetadataIconGlyph,
			(_, _) => this.UpdateMetadata(targetFile),
			this._stringProvider.GetString("Viewer_ContextUpdateMetadata_ToolTip")));

		// フォルダグループは中のファイルとは別に登録されていて、評価もキーワードも書き込まれていない
		var annotatedFiles = this.ViewModel!.ResolveContextMenuTargetFiles(targetFile).Where(x => x.MediaType != MediaType.FolderGroup).Select(x => x.FileModel.Id).ToArray();
		if (annotatedFiles.Length > 0) {
			menuFlyout.Items.Add(CreateMenuItem(
				this._stringProvider.GetString("Viewer_ContextImportAnnotations"),
				ImportAnnotationsIconGlyph,
				(_, _) => this._windowService.ActivateCentered<AnnotationImportWindow>(this, window => window.ViewModel.Initialize(annotatedFiles)),
				this._stringProvider.GetString("Viewer_ContextImportAnnotations_ToolTip")));
		}

		menuFlyout.Items.Add(CreateMenuItem(
			this._stringProvider.GetString("Viewer_ContextRecreateThumbnail"),
			RecreateThumbnailIconGlyph,
			(_, _) => this.OpenThumbnailRegeneration(targetFile),
			this._stringProvider.GetString("Viewer_ContextRecreateThumbnail_ToolTip")));
	}

	/// <summary>
	/// 「名前の変更・移動」セクションのメニュー項目を追加します。フォルダグループでは何も追加しません。
	/// 名前の変更は 1 件のときだけ出します。
	/// </summary>
	/// <param name="menuFlyout">追加先のメニュー。</param>
	/// <param name="targetFile">対象のメディアアイテム。</param>
	/// <returns>項目を追加した場合は <c>true</c>。</returns>
	private bool AddFileOperationSection(MenuFlyout menuFlyout, IMediaItemViewModel targetFile) {
		// フォルダグループは配下のアイテムのパスもまとめて変わるため対象外
		if (!FileRelocator.CanRelocate(targetFile.MediaType)) {
			return false;
		}
		if (this.ViewModel!.ResolveContextMenuTargetFiles(targetFile).Length == 1) {
			var renameItem = CreateMenuItem(
				this._stringProvider.GetString("Viewer_ContextRenameFile"),
				RenameFileIconGlyph,
				async (_, _) => await UiActionHelper.RunSafelyAsync(() => this.ShowRenameFileDialogAsync(targetFile), "ファイル名の変更"));
			this.SetShortcutText(renameItem, "F2");
			menuFlyout.Items.Add(renameItem);
		}
		var moveItem = CreateMenuItem(
			this._stringProvider.GetString("Viewer_ContextMoveFile"),
			MoveFileIconGlyph,
			async (_, _) => await UiActionHelper.RunSafelyAsync(() => this.ShowMoveFilesDialogAsync(targetFile), "ファイルの移動"));
		this.SetShortcutText(moveItem, "Ctrl M");
		menuFlyout.Items.Add(moveItem);
		return true;
	}

	/// <summary>
	/// 「削除」セクションのメニュー項目を追加します。
	/// </summary>
	/// <param name="menuFlyout">追加先のメニュー。</param>
	/// <param name="targetFile">対象のメディアアイテム。</param>
	private void AddDeleteSection(MenuFlyout menuFlyout, IMediaItemViewModel targetFile) {
		var removeItem = CreateMenuItem(
			this._stringProvider.GetString("Viewer_ContextRemoveFile"),
			RemoveFileIconGlyph,
			async (_, _) => await UiActionHelper.RunSafelyAsync(() => this.ConfirmAndRemoveFilesAsync(targetFile), "ファイルの登録の削除"));
		this.SetShortcutText(removeItem, "Delete");
		menuFlyout.Items.Add(removeItem);

		// フォルダグループはフォルダごと消えてしまうため、ごみ箱へは送らない
		if (FileRecycler.CanMoveToRecycleBin(targetFile.MediaType)) {
			var recycleItem = CreateMenuItem(
				this._stringProvider.GetString("Viewer_ContextMoveToRecycleBin"),
				RecycleFileIconGlyph,
				async (_, _) => await UiActionHelper.RunSafelyAsync(() => this.ConfirmAndMoveToRecycleBinAsync(targetFile), "ごみ箱への移動"));
			this.SetShortcutText(recycleItem, "Shift Delete");
			menuFlyout.Items.Add(recycleItem);
		}
	}

	/// <summary>
	/// 指定されたテキスト・アイコン・クリックハンドラを持つ <see cref="MenuFlyoutItem"/> を生成します。
	/// </summary>
	/// <param name="text">メニュー表示文字列。</param>
	/// <param name="iconGlyph">アイコングリフ。</param>
	/// <param name="onClick">クリック時のハンドラ。</param>
	/// <param name="toolTip">名前だけでは分かりにくい操作の説明（不要なら <see langword="null"/>）。</param>
	/// <returns>生成された <see cref="MenuFlyoutItem"/>。</returns>
	private static MenuFlyoutItem CreateMenuItem(string text, string iconGlyph, RoutedEventHandler onClick, string? toolTip = null) {
		var item = new MenuFlyoutItem {
			Text = text,
			Icon = CreateFontIcon(iconGlyph),
		};
		item.Click += onClick;
		if (toolTip is not null) {
			ToolTipService.SetToolTip(item, toolTip);
		}
		return item;
	}

	/// <summary>
	/// 一覧で同じ操作ができるキーを、メニュー項目の右に表示します。キーで操作できないビューア（地図・カレンダー）では何もしません。
	/// </summary>
	/// <param name="item">対象のメニュー項目。</param>
	/// <param name="keys">キーの組み合わせ（<see cref="ShortcutKeyText.Format"/> の書き方）。</param>
	private void SetShortcutText(MenuFlyoutItem item, string keys) {
		if (this._hasListKeyboardShortcuts) {
			item.KeyboardAcceleratorTextOverride = ShortcutKeyText.Format(this._stringProvider, keys);
		}
	}

	/// <summary>
	/// 指定されたグリフを持つ <see cref="FontIcon"/> を生成します。
	/// </summary>
	/// <param name="glyph">フォントグリフ。</param>
	/// <returns>生成された <see cref="FontIcon"/>。</returns>
	private static FontIcon CreateFontIcon(string glyph) {
		return new FontIcon {
			Glyph = glyph,
		};
	}

	/// <summary>
	/// 「アルバムを新規作成」のサブメニュー項目を生成します。
	/// </summary>
	/// <param name="targetFile">対象のメディアアイテム。</param>
	/// <returns>生成された <see cref="MenuFlyoutItem"/>。</returns>
	private MenuFlyoutItem CreateNewAlbumMenuItem(IMediaItemViewModel targetFile) {
		return CreateMenuItem(
			this._stringProvider.GetString("Viewer_ContextCreateNewAlbum"),
			CreateAlbumIconGlyph,
			async (_, _) => await UiActionHelper.RunSafelyAsync(() => this.CreateAlbumAndAddItemsAsync(targetFile), "アルバムの作成とファイルの追加"));
	}

	/// <summary>
	/// コンテキストメニューの最近使用したアルバム一覧を非同期に読み込み、サブメニューを構築します。
	/// </summary>
	/// <param name="addRoot">構築対象のルートサブメニュー。</param>
	/// <param name="targetFile">対象のメディアアイテム。</param>
	/// <param name="version">競合検知用のメニュー展開バージョン。</param>
	private async Task PopulateRecentAlbumsAsync(MenuFlyoutSubItem addRoot, IMediaItemViewModel targetFile, int version) {
		try {
			if (this.ViewModel is null) {
				return;
			}

			var paths = await this.ViewModel.GetRecentAlbumPathsAsync(12);
			if (version != this._contextMenuOpeningVersion) {
				return;
			}

			addRoot.Items.Clear();
			foreach (var path in paths) {
				var capturedPath = path;
				addRoot.Items.Add(CreateMenuItem(
					capturedPath,
					AlbumIconGlyph,
					async (_, _) => await UiActionHelper.RunSafelyAsync(() => this.AddToAlbumAsync(capturedPath, targetFile), $"アルバムへの追加 ({capturedPath})")));
			}
			if (addRoot.Items.Count > 0) {
				addRoot.Items.Add(new MenuFlyoutSeparator());
			}
			addRoot.Items.Add(this.CreateNewAlbumMenuItem(targetFile));
		} catch (Exception ex) {
			Log.Error(ex, "コンテキストメニューの最近使用したアルバム一覧の読み込みに失敗しました。");
		}
	}

	/// <summary>
	/// 指定された外部プログラムで対象ファイル群を実行します。
	/// </summary>
	/// <param name="program">実行する外部プログラム設定。</param>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private async Task ExecuteExternalProgramAsync(IExecutionProgramObjectModel program, IMediaItemViewModel targetFile) {
		if (this.ViewModel is null) {
			return;
		}
		var viewModel = this.ViewModel;
		await FileExecutionHelper.ExecuteSafelyAsync(() => {
			var targetFiles = viewModel.ResolveExecutionTargetFiles(program, targetFile);
			return viewModel.ExecuteFilesAsync(program, targetFiles);
		});
	}

	/// <summary>
	/// 選んだ開き方で、サムネイルの位置から開きます。MediaDeck の中では右クリックしたファイルだけを、外部プログラムでは対象ファイル群を開きます。
	/// </summary>
	/// <param name="choice">開き方。</param>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	/// <returns>非同期タスク。</returns>
	private async Task OpenFromThumbnailPositionAsync(OpenMenuChoice choice, IMediaItemViewModel targetFile) {
		if (choice is { IsInMediaDeck: false, Program: { } program }) {
			await this.ExecuteExternalProgramFromThumbnailPositionAsync(program, targetFile);
		} else {
			this.ViewModel?.OpenFromThumbnailPosition(targetFile);
		}
	}

	/// <summary>
	/// 指定した外部プログラムで、対象ファイル群をサムネイルの位置から開きます。
	/// 外部プログラムはメディア種別ごとに設定するため、右クリックしたファイルと同じ種別のファイルだけを対象にします。
	/// </summary>
	/// <param name="program">実行プログラム設定。</param>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	/// <returns>非同期タスク。</returns>
	private async Task ExecuteExternalProgramFromThumbnailPositionAsync(IExecutionProgramObjectModel program, IMediaItemViewModel targetFile) {
		if (this.ViewModel is null) {
			return;
		}
		var viewModel = this.ViewModel;
		var mediaType = targetFile.MediaType;
		await FileExecutionHelper.ExecuteSafelyAsync(() => {
			var targetFiles = viewModel.ResolveContextMenuTargetFiles(targetFile)
				.Where(file => file.MediaType == mediaType);
			return ViewerPaneViewModelBase.ExecuteFilesFromThumbnailPositionAsync(program, targetFiles);
		});
	}

	/// <summary>
	/// 対象ファイル群のパスをクリップボードへコピーします。
	/// </summary>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private void CopyFilePaths(IMediaItemViewModel targetFile) {
		if (this.ViewModel is null) {
			return;
		}
		var targetFiles = this.ViewModel.ResolveContextMenuTargetFiles(targetFile);
		this.ViewModel.CopyFilePaths(targetFiles);
	}

	/// <summary>
	/// 対象ファイル群を、エクスプローラーへ貼り付けられるファイルとしてクリップボードへコピーします。
	/// </summary>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private async Task CopyFilesAsync(IMediaItemViewModel targetFile) {
		if (this.ViewModel is null) {
			return;
		}
		var targetFiles = this.ViewModel.ResolveContextMenuTargetFiles(targetFile);
		await this.ViewModel.CopyFilesAsync(targetFiles);
	}

	/// <summary>
	/// 右クリックした画像を、画像としてクリップボードへコピーします。
	/// 複数選択していても、貼り付けられる画像は 1 枚だけなので右クリックした画像を対象にします。
	/// </summary>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private async Task CopyImageAsync(IMediaItemViewModel targetFile) {
		if (this.ViewModel is null) {
			return;
		}
		await this.ViewModel.CopyImageAsync(targetFile);
	}

	/// <summary>
	/// 指定パスのアルバムへ対象ファイル群を追加します。
	/// </summary>
	/// <param name="albumPath">追加先のアルバムパス。</param>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private async Task AddToAlbumAsync(string albumPath, IMediaItemViewModel targetFile) {
		if (this.ViewModel is null) {
			return;
		}
		var targetFiles = this.ViewModel.ResolveContextMenuTargetFiles(targetFile);
		await this.ViewModel.AddToAlbumAsync(albumPath, targetFiles);
	}

	/// <summary>
	/// 新規アルバム作成ダイアログを表示し、作成されたアルバムへ対象ファイル群を追加します。
	/// </summary>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private async Task CreateAlbumAndAddItemsAsync(IMediaItemViewModel targetFile) {
		if (this.ViewModel is null || this.XamlRoot is null || this._isDialogOpen) {
			return;
		}
		this._isDialogOpen = true;
		try {
			var targetFiles = this.ViewModel.ResolveContextMenuTargetFiles(targetFile);
			var dialog = Ioc.Default.GetRequiredService<NewAlbumDialog>();
			dialog.XamlRoot = this.XamlRoot;
			dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;
			var result = await ContentDialogGuard.ShowAsync(dialog);
			if (result != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(dialog.FullAlbumPath)) {
				return;
			}
			await this.ViewModel.AddToAlbumAsync(dialog.FullAlbumPath, targetFiles);
		} finally {
			this._isDialogOpen = false;
		}
	}

	/// <summary>
	/// 対象ファイル群のサムネイル再生成ウィンドウを表示します。
	/// </summary>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private void OpenThumbnailRegeneration(IMediaItemViewModel targetFile) {
		if (this.ViewModel is null) {
			return;
		}
		var targetFiles = this.ViewModel.ResolveContextMenuTargetFiles(targetFile);
		if (targetFiles.Length > 1) {
			this._windowService.ActivateCentered<BulkThumbnailRegenerationWindow>(this, bulkWindow => {
				bulkWindow.ViewModel.Initialize(targetFiles);
			});
		} else {
			var displayArea = this.GetThumbnailDisplayArea(targetFile);
			this._windowService.ActivateCentered<ThumbnailPickerWindow>(this, window => {
				window.ViewModel.DisplayArea = displayArea;
				window.ViewModel.FileViewModel.Value = targetFile;
			});
		}
	}

	/// <summary>
	/// 一覧で、アイテムのサムネイルを表示している枠の大きさを取得します。
	/// </summary>
	/// <param name="item">対象のメディアアイテム。</param>
	/// <returns>枠の大きさ。一覧に表示されていない場合は <c>null</c>。</returns>
	private ThumbnailDisplayArea? GetThumbnailDisplayArea(IMediaItemViewModel item) {
		if (this.FindDescendant("List") is not ListViewBase list
			|| list.ContainerFromItem(item) is not { } container
			|| container.FindDescendant<ThumbnailImage>() is not { ActualWidth: > 0, ActualHeight: > 0 } image) {
			return null;
		}
		return new ThumbnailDisplayArea(image.ActualWidth, image.ActualHeight, image.XamlRoot?.RasterizationScale ?? 1.0);
	}

	/// <summary>
	/// 対象ファイル群を再解析し、表示中の一覧をインプレース更新します。
	/// </summary>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private async Task ReanalyzeFilesAsync(IMediaItemViewModel targetFile) {
		if (this.ViewModel is null) {
			return;
		}
		var targetFiles = this.ViewModel.ResolveContextMenuTargetFiles(targetFile);
		await this.ViewModel.ReanalyzeFilesAsync(targetFiles);
	}

	/// <summary>
	/// 対象ファイル群のメタデータ更新を要求します。
	/// </summary>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private void UpdateMetadata(IMediaItemViewModel targetFile) {
		if (this.ViewModel is null) {
			return;
		}
		var targetFiles = this.ViewModel.ResolveContextMenuTargetFiles(targetFile);
		this.ViewModel.UpdateMetadata(targetFiles);
	}

	/// <summary>
	/// 名前の変更ダイアログを表示し、確定したら実ファイルと DB のパスを変更して検索結果を再読み込みします。
	/// </summary>
	/// <param name="targetFile">対象のメディアアイテム。</param>
	private async Task ShowRenameFileDialogAsync(IMediaItemViewModel targetFile) {
		if (this.ViewModel is null || this.XamlRoot is null || this._isDialogOpen) {
			return;
		}
		if (!FileRelocator.CanRelocate(targetFile.MediaType) || string.IsNullOrWhiteSpace(targetFile.FilePath)) {
			return;
		}
		this._isDialogOpen = true;
		try {
			var relocator = Ioc.Default.GetRequiredService<FileRelocator>();
			var renamed = false;
			var dialog = Ioc.Default.GetRequiredService<RenameFileDialog>();
			dialog.XamlRoot = this.XamlRoot;
			dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;
			dialog.Initialize(Path.GetFileName(targetFile.FilePath), async newName => {
				var result = await relocator.RenameAsync(targetFile.FileModel, newName);
				renamed = result == FileRenameResult.Success;
				return result;
			});
			await ContentDialogGuard.ShowAsync(dialog);
			if (renamed) {
				this.ViewModel?.SearchConditionManagerViewModel.Reload();
			}
		} finally {
			this._isDialogOpen = false;
		}
	}

	/// <summary>
	/// 移動先フォルダを選ぶダイアログを表示し、確定したら対象ファイル群を移動して検索結果を再読み込みします。
	/// </summary>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private async Task ShowMoveFilesDialogAsync(IMediaItemViewModel targetFile) {
		if (this.ViewModel is null || this.XamlRoot is null || this._isDialogOpen) {
			return;
		}
		this._isDialogOpen = true;
		try {
			var targetFiles = this.ViewModel.ResolveContextMenuTargetFiles(targetFile)
				.Where(x => FileRelocator.CanRelocate(x.MediaType))
				.ToArray();
			if (targetFiles.Length == 0) {
				return;
			}
			var relocator = Ioc.Default.GetRequiredService<FileRelocator>();
			var dialog = Ioc.Default.GetRequiredService<MoveFilesDialog>();
			dialog.XamlRoot = this.XamlRoot;
			dialog.Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style;
			dialog.Initialize(relocator.RegisteredFolders, targetFiles.Length);
			var result = await ContentDialogGuard.ShowAsync(dialog);
			if (result != ContentDialogResult.Primary || dialog.SelectedFolderPath is not { } destination) {
				return;
			}
			var moveResult = await relocator.MoveAsync(targetFiles.Select(x => x.FileModel), destination);
			if (moveResult.MovedCount > 0) {
				this.ViewModel?.SearchConditionManagerViewModel.Reload();
			}
		} finally {
			this._isDialogOpen = false;
		}
	}

	/// <summary>
	/// データベースからの削除確認ダイアログを表示し、承認された場合に対象ファイル群を削除します。
	/// </summary>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private async Task ConfirmAndRemoveFilesAsync(IMediaItemViewModel targetFile) {
		if (this.ViewModel is null || this.XamlRoot is null || this._isDialogOpen) {
			return;
		}
		this._isDialogOpen = true;
		try {
			var targetFiles = this.ViewModel.ResolveContextMenuTargetFiles(targetFile);
			var message = targetFiles.Length == 1
				? this._stringProvider.GetString("Viewer_ContextRemoveFileSingle")
				: this._stringProvider.GetPluralString("Viewer_ContextRemoveFileMultiple", targetFiles.Length);
			var confirmed = await this.ShowDeleteConfirmationAsync(
				message,
				this._stringProvider.GetString("Viewer_RemoveFileDialog_Content"),
				this._stringProvider.GetString("DialogButton_Delete"));
			if (confirmed) {
				await this.ViewModel.DeleteFilesAndReloadAsync(targetFiles);
			}
		} finally {
			this._isDialogOpen = false;
		}
	}

	/// <summary>
	/// ごみ箱への移動確認ダイアログを表示し、承認された場合に対象ファイル群の実ファイルをごみ箱へ移動してデータベースからも削除します。
	/// </summary>
	/// <param name="targetFile">右クリック対象のメディアアイテム。</param>
	private async Task ConfirmAndMoveToRecycleBinAsync(IMediaItemViewModel targetFile) {
		if (this.ViewModel is null || this.XamlRoot is null || this._isDialogOpen) {
			return;
		}
		this._isDialogOpen = true;
		try {
			var targetFiles = this.ViewModel.ResolveContextMenuTargetFiles(targetFile)
				.Where(x => FileRecycler.CanMoveToRecycleBin(x.MediaType))
				.ToArray();
			if (targetFiles.Length == 0) {
				return;
			}
			var message = targetFiles.Length == 1
				? this._stringProvider.GetString("Viewer_RecycleFileDialog_TitleSingle")
				: this._stringProvider.GetPluralString("Viewer_RecycleFileDialog_TitleMultiple", targetFiles.Length);
			var confirmed = await this.ShowDeleteConfirmationAsync(
				message,
				this._stringProvider.GetString("Viewer_RecycleFileDialog_Content"),
				this._stringProvider.GetString("DialogButton_MoveToRecycleBin"));
			if (confirmed) {
				await this.ViewModel.MoveToRecycleBinAndReloadAsync(targetFiles);
			}
		} finally {
			this._isDialogOpen = false;
		}
	}

	/// <summary>
	/// 削除系の操作の確認ダイアログを表示します。取り消せない操作なので、既定のボタンはキャンセルにします。
	/// </summary>
	/// <param name="title">ダイアログのタイトル。</param>
	/// <param name="content">ダイアログの本文。</param>
	/// <param name="primaryButtonText">実行ボタンの文言。</param>
	/// <returns>実行が選ばれた場合は <c>true</c>。</returns>
	private Task<bool> ShowDeleteConfirmationAsync(string title, string content, string primaryButtonText) {
		// 取り消せない操作なので既定はキャンセルにする
		return this.ShowConfirmationAsync(title, content, primaryButtonText, ContentDialogButton.Close);
	}

	/// <summary>
	/// 実行するかキャンセルするかの 2 択の確認ダイアログを表示します。
	/// </summary>
	/// <param name="title">タイトル。</param>
	/// <param name="content">本文。</param>
	/// <param name="primaryButtonText">実行ボタンの文言。</param>
	/// <param name="defaultButton">既定のボタン。</param>
	/// <returns>実行が選ばれた場合は <c>true</c>。</returns>
	private async Task<bool> ShowConfirmationAsync(string title, string content, string primaryButtonText, ContentDialogButton defaultButton) {
		var dialog = new ContentDialog {
			XamlRoot = this.XamlRoot,
			Style = Application.Current.Resources["DefaultContentDialogStyle"] as Style,
			Title = title,
			Content = content,
			// 「いいえ」と「キャンセル」が同じ意味の 3 択だったため 2 択にしている
			PrimaryButtonText = primaryButtonText,
			CloseButtonText = this._stringProvider.GetString("DialogButton_Cancel"),
			DefaultButton = defaultButton,
		};
		using var disposable = new CompositeDisposable();
		ThemeHelper.BindTheme(dialog, Ioc.Default.GetRequiredService<IConfigStore>(), disposable);

		var result = await ContentDialogGuard.ShowAsync(dialog);
		return result == ContentDialogResult.Primary;
	}

	/// <summary>
	/// グルーピング有効状態に応じてリストコントロールの <see cref="ItemsControl.ItemsSource"/> をフラット/グループ間で切り替えます。
	/// </summary>
	/// <param name="listControl">対象のリストコントロール。</param>
	/// <param name="groupedViewSource">グループ用 <see cref="CollectionViewSource"/>。</param>
	/// <param name="libraryViewModel">メディアライブラリ ViewModel。</param>
	/// <param name="isGrouped">グルーピングが有効な場合は <c>true</c>。</param>
	protected static void UpdateGroupedItemsSource(
		ListViewBase listControl,
		CollectionViewSource groupedViewSource,
		MediaContentLibraryViewModel libraryViewModel,
		bool isGrouped) {
		if (isGrouped) {
			if (!ReferenceEquals(groupedViewSource.Source, libraryViewModel.GroupedFiles)) {
				groupedViewSource.Source = libraryViewModel.GroupedFiles;
			}
			if (!ReferenceEquals(listControl.ItemsSource, groupedViewSource.View)) {
				listControl.ItemsSource = groupedViewSource.View;
			}
		} else {
			if (!ReferenceEquals(listControl.ItemsSource, libraryViewModel.Files)) {
				listControl.ItemsSource = libraryViewModel.Files;
			}
			groupedViewSource.Source = null;
		}
	}

	/// <summary>
	/// Ctrl + マウスホイールによるアイテムサイズ変更ハンドラ。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	protected void HandleListPointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		var ctrlKeyState = InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control);
		if (!ctrlKeyState.HasFlag(CoreVirtualKeyStates.Down)) {
			return;
		}
		var delta = e.GetCurrentPoint(sender as UIElement).Properties.MouseWheelDelta;
		this.ViewModel?.AdjustItemSize(delta);
		e.Handled = true;
	}
}

/// <summary>
/// WrapViewer の基底クラス。UserControlBase を介して WrapViewerViewModel を提供します。
/// </summary>
public abstract class WrapViewerUserControl : ViewerPaneBase<WrapViewerViewModel>;

/// <summary>
/// ListViewer の基底クラス。UserControlBase を介して ListViewerViewModel を提供します。
/// </summary>
public abstract class ListViewerUserControl : ViewerPaneBase<ListViewerViewModel>;

/// <summary>
/// DetailViewer の基底クラス。UserControlBase を介して DetailViewerViewModel を提供します。
/// </summary>
public abstract class DetailViewerUserControl : ViewerPaneBase<DetailViewerViewModel>;

/// <summary>
/// MapViewer の基底クラス。UserControlBase を介して MapViewerViewModel を提供します。
/// </summary>
public abstract class MapViewerUserControl : ViewerPaneBase<MapViewerViewModel>;

/// <summary>
/// CalendarViewer の基底クラス。UserControlBase を介して CalendarViewerViewModel を提供します。
/// </summary>
public abstract class CalendarViewerUserControl : ViewerPaneBase<CalendarViewerViewModel>;