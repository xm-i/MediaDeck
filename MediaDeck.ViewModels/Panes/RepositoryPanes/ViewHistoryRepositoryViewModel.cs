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
/// 左ペインの「履歴」タブの ViewModel。最近開いたファイルを、開いた記録の新しい順に並べます。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class ViewHistoryRepositoryViewModel : RepositoryViewModelBase {
	/// <summary>
	/// 一度に読み込む件数。
	/// </summary>
	public const int PageSize = 500;

	private readonly ViewHistoryRepository _repository;
	private readonly MediaContentLibraryViewModel _library;
	private readonly LibraryFileSelector _fileSelector;
	private readonly FilesLoader _filesLoader;
	private readonly IFilePathService _filePathService;
	private readonly IStringProvider _stringProvider;
	private readonly ObservableList<ViewHistoryItem> _items = [];

	/// <summary>一覧を読み込む処理の通知。読み直しと続きの読み込みが重ならないように、順に行う</summary>
	private readonly Subject<Func<CancellationToken, Task>> _requested = new();

	/// <summary>一覧が画面に表示されているかどうか</summary>
	private bool _isShown;

	/// <summary>読み直しが順番を待っているかどうか</summary>
	private bool _isRefreshQueued;

	/// <summary>続きの読み込みが、順番を待っているか、始まっているかどうか</summary>
	private bool _isLoadingMore;

	/// <summary>一覧に続きがあるかどうか</summary>
	private bool _hasMore;

	/// <summary>並べ方が変わって一覧を空にした回数。読み込みが終わるまでに変わっていれば、前の並べ方の結果なので一覧に反映しない</summary>
	private int _restartCount;

	/// <summary>一覧で最後に選んだ項目。同じファイルが何行もあるときに、選んだ行を見分けるために使う</summary>
	private ViewHistoryItem? _lastSelectedItem;

	/// <summary>
	/// <see cref="ViewHistoryRepositoryViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="repository">閲覧履歴のリポジトリ。</param>
	/// <param name="library">メディアライブラリ ViewModel。</param>
	/// <param name="fileSelector">選んだファイルを詳細ペインの対象にするクラス。</param>
	/// <param name="filesLoader">開くファイルの読み込みに使うローダー。</param>
	/// <param name="filePathService">サムネイルのファイルの場所を求めるサービス。</param>
	/// <param name="tabState">タブの状態。</param>
	/// <param name="uiConfig">UI 設定。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="logger">ロガー。</param>
	public ViewHistoryRepositoryViewModel(
		ViewHistoryRepository repository,
		MediaContentLibraryViewModel library,
		LibraryFileSelector fileSelector,
		FilesLoader filesLoader,
		IFilePathService filePathService,
		TabStateModel tabState,
		UiConfigModel uiConfig,
		IStringProvider stringProvider,
		ILogger<ViewHistoryRepositoryViewModel> logger) : base(RepositoryType.History, stringProvider.GetString("Repository_Tab_History"), repository) {
		this._repository = repository;
		this._library = library;
		this._fileSelector = fileSelector.AddTo(this.CompositeDisposable);
		this._filesLoader = filesLoader;
		this._filePathService = filePathService;
		this._stringProvider = stringProvider;
		this._requested.AddTo(this.CompositeDisposable);

		this.Items = this._items.ToNotifyCollectionChangedResetOnRange().AddTo(this.CompositeDisposable);
		this.SelectedItem = new BindableReactiveProperty<ViewHistoryItem?>(null).AddTo(this.CompositeDisposable);
		this.IsEmpty = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ShowDuplicates = tabState.ShowViewHistoryDuplicates
			.ToTwoWayBindableReactiveProperty(tabState.ShowViewHistoryDuplicates.Value, this.CompositeDisposable)
			.AddTo(this.CompositeDisposable);
		this.EmptyDescription = uiConfig.RecordViewHistory
			.Select(this.GetEmptyDescription)
			.ToBindableReactiveProperty(this.GetEmptyDescription(uiConfig.RecordViewHistory.Value))
			.AddTo(this.CompositeDisposable);

		this._requested.SubscribeAwait(async (load, ct) => {
			try {
				await load(ct);
			} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
				// 読み込んでいる間にタブが閉じられた
			} catch (Exception ex) {
				logger.LogError(ex, "閲覧履歴の読み込みに失敗しました。");
			}
		}, AwaitOperation.Sequential).AddTo(this.CompositeDisposable);

		// 表示していない間は読み込まず、次に表示したときに最新にする。
		// 登録の削除は専用の通知がなく、削除した画面が検索し直すため、検索の終わりにも読み直す
		Observable.Merge(
				FileNotifications.ViewHistoryRecorded,
				FileNotifications.ViewHistoryCleared,
				FileNotifications.FilesChanged,
				library.IsSearching.Skip(1).Where(x => !x).AsUnitObservable())
			.ObserveOnCurrentSynchronizationContext()
			.Where(_ => this._isShown)
			.Subscribe(_ => this.Refresh())
			.AddTo(this.CompositeDisposable);

		this.ShowDuplicates
			.Skip(1)
			.Subscribe(_ => this.Restart())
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
	/// 同じファイルを開いた回数だけ並べるかどうかを取得します。<c>false</c> のときは、最後に開いた 1 件だけを並べます。
	/// </summary>
	public BindableReactiveProperty<bool> ShowDuplicates {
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
		this.Refresh();
	}

	/// <summary>
	/// 一覧が画面から外れたことを伝えます。
	/// </summary>
	public void Hide() {
		this._isShown = false;
	}

	/// <summary>
	/// 一覧の続きを読み込みます。続きがないときと、続きを読み込んでいる間は何もしません。
	/// </summary>
	public void LoadMore() {
		if (!this._hasMore || this._isLoadingMore) {
			return;
		}
		this._isLoadingMore = true;
		var restartCount = this._restartCount;
		this._requested.OnNext(ct => this.LoadMoreAsync(restartCount, ct));
	}

	/// <summary>
	/// ファイルを選び、詳細ペインに出します。検索条件と中央の一覧の並びは変えません。
	/// </summary>
	/// <param name="item">選んだファイル。</param>
	public void Select(ViewHistoryItem item) {
		if (item == this.SelectedItem.Value) {
			return;
		}
		this._lastSelectedItem = item;
		if (item.MediaItemId == this.SelectedItem.Value?.MediaItemId) {
			// 同じファイルの別の行なので、詳細ペインはそのままにする
			this.UpdateSelectedItem();
		} else {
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
	/// 一覧を読み直します。すでに順番を待っている読み直しがあれば、それに任せます。
	/// </summary>
	private void Refresh() {
		if (this._isRefreshQueued) {
			return;
		}
		this._isRefreshQueued = true;
		this._requested.OnNext(this.RefreshAsync);
	}

	/// <summary>
	/// 並べ方が変わったときに、一覧を空にして先頭から読み込みます。終わっていない読み込みの結果は使いません。
	/// </summary>
	private void Restart() {
		this._restartCount++;
		this._hasMore = false;
		this._items.Clear();
		this.UpdateSelectedItem();
		if (this._isShown) {
			this.Refresh();
		}
	}

	/// <summary>
	/// 一覧を読み直します。続きを読み込んであるときは、その分も含めて読み直します。
	/// 終わる前に画面から外れたときは、次に表示したときに読み直すため、一覧を変えません。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>非同期タスク。</returns>
	private async Task RefreshAsync(CancellationToken cancellationToken) {
		// 読み込みを始めたあとの変化は、次の読み直しで拾う
		this._isRefreshQueued = false;
		if (!this._isShown) {
			return;
		}
		var restartCount = this._restartCount;
		var maxCount = Math.Max(1, (this._items.Count + PageSize - 1) / PageSize) * PageSize;
		var files = await this.ReadAsync(null, maxCount, cancellationToken);
		if (!this._isShown || restartCount != this._restartCount) {
			return;
		}
		this._hasMore = files.Count == maxCount;
		this.Apply(files);
	}

	/// <summary>
	/// 一覧の続きを読み込み、末尾に加えます。終わる前に並べ方が変わったときは、何も加えません。
	/// </summary>
	/// <param name="restartCount">続きを求めたときの <see cref="_restartCount"/>。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>非同期タスク。</returns>
	private async Task LoadMoreAsync(int restartCount, CancellationToken cancellationToken) {
		try {
			if (restartCount != this._restartCount || this._items.Count == 0) {
				// 順番を待っている間に、並べ方が変わったか、履歴が消去された
				return;
			}
			var files = await this.ReadAsync(this._items[^1].ViewHistoryId, PageSize, cancellationToken);
			if (restartCount != this._restartCount) {
				return;
			}
			this._hasMore = files.Count == PageSize;
			// まとめて加えると一覧全体の作り直しとして通知されるため、スクロール位置を保てるように 1 件ずつ加える
			foreach (var file in files) {
				this._items.Add(this.CreateItem(file));
			}
			this.UpdateSelectedItem();
		} finally {
			this._isLoadingMore = false;
		}
	}

	/// <summary>
	/// 今の並べ方で、最近開いたファイルを読み込みます。
	/// </summary>
	/// <param name="beforeViewHistoryId">この記録より古いものを読み込みます。先頭から読み込む場合は <c>null</c>。</param>
	/// <param name="maxCount">読み込む件数の上限。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>最近開いたファイル。</returns>
	private async Task<IReadOnlyList<RecentlyViewedFile>> ReadAsync(long? beforeViewHistoryId, int maxCount, CancellationToken cancellationToken) {
		var files = await this._repository.ReadRecentFilesAsync(this.ShowDuplicates.Value, beforeViewHistoryId, maxCount, cancellationToken);
		cancellationToken.ThrowIfCancellationRequested();
		return files;
	}

	/// <summary>
	/// 読み直した結果を一覧に反映します。スクロール位置を保つため、変わった項目だけを入れ替えます。
	/// </summary>
	/// <param name="files">最近開いたファイル。</param>
	private void Apply(IReadOnlyList<RecentlyViewedFile> files) {
		var items = files.Select(this.CreateItem).ToArray();
		var remaining = items.ToHashSet();
		if (!this._items.Any(remaining.Contains)) {
			// 残る項目がなければ、1 件ずつ入れ替えずにまとめて作り直す
			this._items.Clear();
			this._items.AddRange(items);
		} else {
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
			? this.FindItem(file.FileModel.Id)
			: null;
	}

	/// <summary>
	/// 一覧から、指定したファイルの項目を探します。何行もあるときは、最後に選んだ行を優先し、なければ最も新しい行を返します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムの ID。</param>
	/// <returns>項目。一覧にない場合は <c>null</c>。</returns>
	private ViewHistoryItem? FindItem(long mediaItemId) {
		return this._lastSelectedItem is { } item && item.MediaItemId == mediaItemId && this._items.Contains(item)
			? item
			: this._items.FirstOrDefault(x => x.MediaItemId == mediaItemId);
	}

	/// <summary>
	/// 一覧に並べる項目を作ります。
	/// </summary>
	/// <param name="file">最近開いたファイル。</param>
	/// <returns>項目。</returns>
	private ViewHistoryItem CreateItem(RecentlyViewedFile file) {
		var fileName = Path.GetFileName(Path.TrimEndingDirectorySeparator(file.FilePath));
		return new ViewHistoryItem(
			file.ViewHistoryId,
			file.MediaItemId,
			file.FilePath,
			fileName.Length == 0 ? file.FilePath : fileName,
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