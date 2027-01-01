using System.Globalization;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Services.FileChangeMonitor;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views;

/// <summary>
/// 未処理のファイル変更の同期確認ウィンドウ。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public sealed partial class FileChangeSyncWindow : Window {
	private readonly CompositeDisposable _disposable = new();
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="FileChangeSyncWindow"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="viewModel">ファイル変更同期 ViewModel</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	public FileChangeSyncWindow(FileChangeSyncViewModel viewModel, IConfigStore configStore, IStringProvider stringProvider) {
		this.ViewModel = viewModel.AddTo(this._disposable);
		this._stringProvider = stringProvider;
		this.Title = stringProvider.GetString("FileChangeSync_Title");
		this.InitializeComponent();

		// テーマのバインド
		ThemeHelper.BindTheme(this, configStore, this._disposable);

		WindowSizeHelper.SetInitialSize(this, 700, 500);

		this.Closed += (s, e) => this._disposable.Dispose();
	}

	/// <summary>
	/// ファイル変更同期 ViewModel
	/// </summary>
	public FileChangeSyncViewModel ViewModel {
		get;
	}

	/// <summary>
	/// 追加された項目の件数ピル表示文字列を返します。
	/// </summary>
	/// <param name="items">現在の変更一覧。</param>
	/// <returns>件数ピルの表示文字列。</returns>
	public string FormatAddedPillText(FileChangeItem[]? items) {
		return this.FormatCountPill("FileChangeType_Added", CountByType(items, FileChangeType.Added));
	}

	/// <summary>
	/// 移動された項目の件数ピル表示文字列を返します。
	/// </summary>
	/// <param name="items">現在の変更一覧。</param>
	/// <returns>件数ピルの表示文字列。</returns>
	public string FormatMovedPillText(FileChangeItem[]? items) {
		return this.FormatCountPill("FileChangeType_Moved", CountByType(items, FileChangeType.Moved));
	}

	/// <summary>
	/// 名前変更された項目の件数ピル表示文字列を返します。
	/// </summary>
	/// <param name="items">現在の変更一覧。</param>
	/// <returns>件数ピルの表示文字列。</returns>
	public string FormatRenamedPillText(FileChangeItem[]? items) {
		return this.FormatCountPill("FileChangeType_Renamed", CountByType(items, FileChangeType.Renamed));
	}

	/// <summary>
	/// 削除された項目の件数ピル表示文字列を返します。
	/// </summary>
	/// <param name="items">現在の変更一覧。</param>
	/// <returns>件数ピルの表示文字列。</returns>
	public string FormatDeletedPillText(FileChangeItem[]? items) {
		return this.FormatCountPill("FileChangeType_Deleted", CountByType(items, FileChangeType.Deleted));
	}

	/// <summary>
	/// 追加された項目が 1 件以上ある場合のみ <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="items">現在の変更一覧。</param>
	/// <returns>表示状態。</returns>
	public static Visibility HasAdded(FileChangeItem[]? items) {
		return CountByType(items, FileChangeType.Added) > 0 ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 移動された項目が 1 件以上ある場合のみ <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="items">現在の変更一覧。</param>
	/// <returns>表示状態。</returns>
	public static Visibility HasMoved(FileChangeItem[]? items) {
		return CountByType(items, FileChangeType.Moved) > 0 ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 名前変更された項目が 1 件以上ある場合のみ <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="items">現在の変更一覧。</param>
	/// <returns>表示状態。</returns>
	public static Visibility HasRenamed(FileChangeItem[]? items) {
		return CountByType(items, FileChangeType.Renamed) > 0 ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 削除された項目が 1 件以上ある場合のみ <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="items">現在の変更一覧。</param>
	/// <returns>表示状態。</returns>
	public static Visibility HasDeleted(FileChangeItem[]? items) {
		return CountByType(items, FileChangeType.Deleted) > 0 ? Visibility.Visible : Visibility.Collapsed;
	}

	private static int CountByType(FileChangeItem[]? items, FileChangeType type) {
		if (items is null) {
			return 0;
		}
		var count = 0;
		foreach (var item in items) {
			if (item.ChangeType == type) {
				count++;
			}
		}
		return count;
	}

	private string FormatCountPill(string labelKey, int count) {
		return $"{this._stringProvider.GetString(labelKey)}: {count.ToString("N0", CultureInfo.CurrentCulture)}";
	}

	private void Window_Loaded(object sender, RoutedEventArgs e) {
		this.ExtendsContentIntoTitleBar = true;
		this.SetTitleBar(this.AppTitleBar);
	}

	private void ApplyItem_Click(object sender, RoutedEventArgs e) {
		if (sender is Button { Tag: FileChangeItem item }) {
			this.ViewModel.ApplySingleCommand.Execute(item);
		}
	}

	private void DiscardItem_Click(object sender, RoutedEventArgs e) {
		if (sender is Button { Tag: FileChangeItem item }) {
			this.ViewModel.DiscardSingleCommand.Execute(item);
		}
	}
}