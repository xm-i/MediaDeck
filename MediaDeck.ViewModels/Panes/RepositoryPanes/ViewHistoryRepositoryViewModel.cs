using System.Globalization;
using MediaDeck.Common.Collections;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.Loaders;
using MediaDeck.Core.Models.Files.ViewHistory;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// 左ペインの「履歴」タブの ViewModel。最近開いたファイルを、開いた日時の新しい順に並べます。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class ViewHistoryRepositoryViewModel : RepositoryViewModelBase {
	private readonly MediaContentLibraryViewModel _library;
	private readonly LibraryFileSelector _fileSelector;
	private readonly FilesLoader _filesLoader;
	private readonly IFilePathService _filePathService;
	private readonly IStringProvider _stringProvider;
	private readonly ReactiveCommand _refreshCommand = new();
	private readonly ObservableList<ViewHistoryItem> _items = [];

	/// <summary>一覧が画面に表示されているかどうか</summary>
	private bool _isShown;

	/// <summary>
	/// <see cref="ViewHistoryRepositoryViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="repository">閲覧履歴のリポジトリ。</param>
	/// <param name="library">メディアライブラリ ViewModel。</param>
	/// <param name="fileSelector">選んだファイルを詳細ペインの対象にするクラス。</param>
	/// <param name="filesLoader">開くファイルの読み込みに使うローダー。</param>
	/// <param name="filePathService">サムネイルのファイルの場所を求めるサービス。</param>
	/// <param name="uiConfig">UI 設定。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="logger">ロガー。</param>
	public ViewHistoryRepositoryViewModel(
		ViewHistoryRepository repository,
		MediaContentLibraryViewModel library,
		LibraryFileSelector fileSelector,
		FilesLoader filesLoader,
		IFilePathService filePathService,
		UiConfigModel uiConfig,
		IStringProvider stringProvider,
		ILogger<ViewHistoryRepositoryViewModel> logger) : base(RepositoryType.History, stringProvider.GetString("Repository_Tab_History"), repository) {
		this._library = library;
		this._fileSelector = fileSelector.AddTo(this.CompositeDisposable);
		this._filesLoader = filesLoader;
		this._filePathService = filePathService;
		this._stringProvider = stringProvider;
		this._refreshCommand.AddTo(this.CompositeDisposable);

		this.Items = this._items.ToNotifyCollectionChangedResetOnRange().AddTo(this.CompositeDisposable);
		this.SelectedItem = new BindableReactiveProperty<ViewHistoryItem?>(null).AddTo(this.CompositeDisposable);
		this.IsEmpty = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.EmptyDescription = uiConfig.RecordViewHistory
			.Select(this.GetEmptyDescription)
			.ToBindableReactiveProperty(this.GetEmptyDescription(uiConfig.RecordViewHistory.Value))
			.AddTo(this.CompositeDisposable);

		this._refreshCommand.SubscribeAwait(async (_, ct) => {
			try {
				this.Apply(await repository.ReadRecentFilesAsync(ct));
			} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
				// 読み込んでいる間に次の更新が始まったか、タブが閉じられた
			} catch (Exception ex) {
				logger.LogError(ex, "閲覧履歴の読み込みに失敗しました。");
			}
		}, AwaitOperation.Switch).AddTo(this.CompositeDisposable);

		// 表示していない間は読み込まず、次に表示したときに最新にする。
		// 登録の削除は専用の通知がなく、削除した画面が検索し直すため、検索の終わりにも読み直す
		Observable.Merge(
				FileNotifications.ViewHistoryRecorded,
				FileNotifications.ViewHistoryCleared,
				FileNotifications.FilesChanged,
				library.IsSearching.Skip(1).Where(x => !x).AsUnitObservable())
			.ObserveOnCurrentSynchronizationContext()
			.Where(_ => this._isShown)
			.Subscribe(_ => this._refreshCommand.Execute(Unit.Default))
			.AddTo(this.CompositeDisposable);

		library.SelectedFiles
			.Subscribe(_ => this.UpdateSelectedItem())
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 最近開いたファイルの一覧を取得します。
	/// </summary>
	public ResetOnRangeNotifyCollectionChangedList<ViewHistoryItem> Items {
		get;
	}

	/// <summary>
	/// 一覧のうち、詳細ペインに出ているファイルを取得します。詳細ペインに出ているのが一覧にないファイルや複数のファイルの場合は <c>null</c> です。
	/// </summary>
	public BindableReactiveProperty<ViewHistoryItem?> SelectedItem {
		get;
	}

	/// <summary>
	/// 閲覧履歴が 1 件もないかどうかを取得します。最初に読み込み終わるまでは <c>false</c> です。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmpty {
		get;
	}

	/// <summary>
	/// 閲覧履歴が 1 件もないときの説明を取得します。
	/// </summary>
	public BindableReactiveProperty<string> EmptyDescription {
		get;
	}

	/// <summary>
	/// 一覧が画面に表示されたことを伝えます。一覧を読み込み、表示している間はファイルを開くたびに読み直します。
	/// </summary>
	public void Show() {
		this._isShown = true;
		this._refreshCommand.Execute(Unit.Default);
	}

	/// <summary>
	/// 一覧が画面から外れたことを伝えます。
	/// </summary>
	public void Hide() {
		this._isShown = false;
	}

	/// <summary>
	/// ファイルを選び、詳細ペインに出します。検索条件と中央の一覧の並びは変えません。
	/// </summary>
	/// <param name="item">選んだファイル。</param>
	public void Select(ViewHistoryItem item) {
		if (item != this.SelectedItem.Value) {
			this._fileSelector.Select(item.MediaItemId);
		}
	}

	/// <summary>
	/// ファイルを、既定のプログラムまたは関連付けられたプログラムで開きます。
	/// </summary>
	/// <param name="item">開くファイル。</param>
	/// <returns>非同期タスク。</returns>
	public async Task OpenAsync(ViewHistoryItem item) {
		// 使用回数の変化が画面に出るように、表示中のファイルがあればそれを使って開く
		var shown = this._library.SelectedFiles.Value.Concat(this._library.Files).FirstOrDefault(x => x.FileModel.Id == item.MediaItemId);
		if (shown is not null) {
			await shown.ExecuteFileAsync();
			return;
		}
		using var file = await Task.Run(() => this._filesLoader.GetFileAsync(item.MediaItemId));
		if (file is not null) {
			await file.ExecuteFileAsync();
		}
	}

	/// <summary>
	/// 読み込んだ結果を一覧に反映します。スクロール位置を保つため、変わった項目だけを入れ替えます。
	/// </summary>
	/// <param name="files">最近開いたファイル。</param>
	private void Apply(IReadOnlyList<RecentlyViewedFile> files) {
		var items = files.Select(this.CreateItem).ToArray();
		if (this._items.Count == 0 || items.Length == 0) {
			this._items.Clear();
			this._items.AddRange(items);
		} else {
			var remaining = items.ToHashSet();
			for (var i = this._items.Count - 1; i >= 0; i--) {
				if (!remaining.Contains(this._items[i])) {
					this._items.RemoveAt(i);
				}
			}
			// 残った項目の並びは新しい一覧と同じなので、足りない項目を差し込むだけでそろう
			for (var i = 0; i < items.Length; i++) {
				if (i == this._items.Count || this._items[i] != items[i]) {
					this._items.Insert(i, items[i]);
				}
			}
		}
		this.IsEmpty.Value = items.Length == 0;
		this.UpdateSelectedItem();
	}

	/// <summary>
	/// 詳細ペインに出ているファイルに合わせて、一覧で選択中の項目を変えます。
	/// </summary>
	private void UpdateSelectedItem() {
		this.SelectedItem.Value = this._library.SelectedFiles.Value is [var file]
			? this._items.FirstOrDefault(x => x.MediaItemId == file.FileModel.Id)
			: null;
	}

	/// <summary>
	/// 一覧に並べる項目を作ります。
	/// </summary>
	/// <param name="file">最近開いたファイル。</param>
	/// <returns>項目。</returns>
	private ViewHistoryItem CreateItem(RecentlyViewedFile file) {
		var fileName = Path.GetFileName(Path.TrimEndingDirectorySeparator(file.FilePath));
		return new ViewHistoryItem(
			file.MediaItemId,
			file.FilePath,
			fileName.Length == 0 ? file.FilePath : fileName,
			file.ViewedTime,
			file.ViewedTime.ToString("g", CultureInfo.CurrentCulture),
			this.GetThumbnailUri(file));
	}

	/// <summary>
	/// サムネイルの URI を取得します。
	/// </summary>
	/// <param name="file">最近開いたファイル。</param>
	/// <returns>URI。サムネイルがない場合は <c>null</c>。</returns>
	private string? GetThumbnailUri(RecentlyViewedFile file) {
		return file.ThumbnailFileName is { } thumbnailFileName
			&& Uri.TryCreate(this._filePathService.GetThumbnailAbsoluteFilePath(thumbnailFileName, file.ThumbnailSize), UriKind.Absolute, out var uri)
				? uri.AbsoluteUri
				: null;
	}

	/// <summary>
	/// 閲覧履歴が 1 件もないときの説明を取得します。
	/// </summary>
	/// <param name="isRecording">閲覧履歴を記録する設定になっているかどうか。</param>
	/// <returns>説明。</returns>
	private string GetEmptyDescription(bool isRecording) {
		return this._stringProvider.GetString(isRecording ? "ViewHistoryRepository_EmptyDescription" : "ViewHistoryRepository_RecordingDisabled");
	}
}