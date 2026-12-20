using System.Collections.Specialized;
using System.ComponentModel;
using System.Runtime.InteropServices;
using MediaDeck.Common.Base;
using MediaDeck.Common.Collections;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.Group;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Tools;

namespace MediaDeck.ViewModels.Panes.ViewerPanes;

[Inject(InjectServiceLifetime.Scoped)]
public class MediaContentLibraryViewModel : ViewModelBase {
	private const int BatchGroupResetThreshold = 50;

	private readonly AlbumRepository _albumRepository;
	private readonly BackgroundTasksModel _backgroundTasksModel;
	private readonly IStringProvider _stringProvider;
	private readonly ISynchronizedView<IMediaItemModel, IMediaItemViewModel> _filesView;
	private readonly ObservableList<MediaItemGroupViewModel> _groupedFiles = [];
	private readonly Dictionary<string, MediaItemGroupViewModel> _groupMap = new(StringComparer.Ordinal);
	private readonly Dictionary<string, GroupSortKey> _groupSortKeys = new(StringComparer.Ordinal);

	/// <summary>各アイテムが現在属しているグループ</summary>
	private readonly Dictionary<IMediaItemViewModel, MediaItemGroupViewModel> _itemGroups = new(ReferenceEqualityComparer.Instance);

	/// <summary>グループ分けに使う値の変更を検知するための、各アイテムの変更通知の購読</summary>
	private readonly Dictionary<IMediaItemViewModel, IDisposable> _itemChangeSubscriptions = new(ReferenceEqualityComparer.Instance);

	/// <summary>グループの再判定が必要になったアイテムの通知（UI スレッドでまとめて処理する）</summary>
	private readonly Subject<IMediaItemViewModel> _regroupRequests = new();

	/// <summary>戻る・進むで選択を復元したアイテムの通知の発行元</summary>
	private readonly Subject<IMediaItemViewModel> _selectionRestored = new();

	/// <summary>
	/// 戻る・進むのあと、検索結果に現れたら選択し直すメディアアイテムの ID（復元待ちがなければ <c>null</c>）
	/// </summary>
	private long? _pendingRestoreItemId;

	/// <summary>
	/// 復元待ちになってから検索が始まったかどうか（検索が終わっても見つからなければ復元をあきらめる）
	/// </summary>
	private bool _pendingRestoreSearchStarted;

	/// <summary>
	/// 戻る・進むをした回数（選択の復元を待つ間に次の戻る・進むがあったかを判定する）
	/// </summary>
	private int _navigationVersion;

	private LoadedGroupState _currentGroupState;

	public MediaContentLibraryViewModel(
		MediaContentLibrary mediaContentLibrary,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		IMediaItemTypeService MediaItemTypeService,
		AlbumRepository albumRepository,
		BackgroundTasksModel backgroundTasksModel,
		SearchConfigModel searchConfig,
		SearchNavigationHistory navigationHistory,
		IStringProvider stringProvider) {
		this._albumRepository = albumRepository;
		this._backgroundTasksModel = backgroundTasksModel;
		this._stringProvider = stringProvider;
		this.SearchConditionManagerViewModel = searchConditionManagerViewModel;

		var filesView = mediaContentLibrary.Files
			.CreateViewWithDisposal(MediaItemTypeService.CreateMediaItemViewModel);
		this._filesView = filesView;
		this.Files = filesView
			.ToNotifyCollectionChangedWithDisposal(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);
		this.GroupedFiles = this._groupedFiles
			.ToNotifyCollectionChangedResetOnRange()
			.AddTo(this.CompositeDisposable);

		this.SearchElapsedMilliseconds = mediaContentLibrary.SearchElapsedMilliseconds.ObserveOnCurrentSynchronizationContext().ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.CanLoadMore = mediaContentLibrary.CanLoadMore.ObserveOnCurrentSynchronizationContext().ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.TotalCount = mediaContentLibrary.TotalCount.ObserveOnCurrentSynchronizationContext().ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.IsSearching = mediaContentLibrary.IsSearching.ObserveOnCurrentSynchronizationContext().ToBindableReactiveProperty(mediaContentLibrary.IsSearching.Value).AddTo(this.CompositeDisposable);
		this.LoadedCount = new BindableReactiveProperty<int>(this._filesView.Count).AddTo(this.CompositeDisposable);
		this.ActiveGroup = new BindableReactiveProperty<MediaItemGroupViewModel?>(null).AddTo(this.CompositeDisposable);

		this._currentGroupState = mediaContentLibrary.LoadedGroupState.Value;
		this.IsGrouped = new BindableReactiveProperty<bool>(this._currentGroupState.GroupKey != GroupKey.None)
			.AddTo(this.CompositeDisposable);
		this.GroupKeyDisplayName = new BindableReactiveProperty<string>(this.GetGroupKeyDisplayName(this._currentGroupState.GroupKey))
			.AddTo(this.CompositeDisposable);

		var isLoadingMore = new ReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsLoadingMore = isLoadingMore.ObserveOnCurrentSynchronizationContext().ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.ShowLoadMore = this.CanLoadMore
			.CombineLatest(this.IsLoadingMore, (canLoadMore, loading) => canLoadMore || loading)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.RemainingCount = this.LoadedCount
			.CombineLatest(this.TotalCount, (loaded, total) => total.HasValue ? Math.Max(0, total.Value - loaded) : 0)
			.ToBindableReactiveProperty(0)
			.AddTo(this.CompositeDisposable);
		this.RemainingCountText = this.RemainingCount
			.Select(remaining => remaining > 0 ? this._stringProvider.GetString("Viewer_RemainingCountFormat", $"{remaining:#,0}") : string.Empty)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		this.NextLoadCount = this.RemainingCount
			.CombineLatest(searchConfig.MaxLoadCount, (remaining, maxLoadCount) => Math.Min(remaining, Math.Max(0, maxLoadCount)))
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(0)
			.AddTo(this.CompositeDisposable);
		this.NextLoadCountText = this.NextLoadCount
			.Select(nextLoad => nextLoad > 0 ? $"+{nextLoad:#,0}" : string.Empty)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		this.LoadMoreSummaryText = this.LoadedCount
			.CombineLatest(this.TotalCount, (loaded, total) => {
				if (!total.HasValue || total.Value <= 0) {
					return string.Empty;
				}
				var remaining = Math.Max(0, total.Value - loaded);
				return remaining > 0
					? this._stringProvider.GetString("Viewer_LoadMoreSummaryWithRemainingFormat", $"{loaded:#,0}", $"{total.Value:#,0}", $"{remaining:#,0}")
					: this._stringProvider.GetString("Viewer_LoadMoreSummaryFormat", $"{loaded:#,0}", $"{total.Value:#,0}");
			})
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
		var defaultToolTip = this._stringProvider.GetString("StatusBar_LoadMore.ToolTipService.ToolTip");
		this.LoadMoreToolTip = this.NextLoadCount
			.CombineLatest(this.RemainingCount, (nextLoad, remaining) => {
				if (nextLoad > 0 && remaining > 0) {
					return nextLoad < remaining
						? this._stringProvider.GetString("Viewer_LoadMoreToolTipPartialFormat", $"{nextLoad:#,0}", $"{remaining:#,0}")
						: this._stringProvider.GetString("Viewer_LoadMoreToolTipAllFormat", $"{nextLoad:#,0}");
				}
				return defaultToolTip;
			})
			.ToBindableReactiveProperty(defaultToolTip)
			.AddTo(this.CompositeDisposable);

		var loadingMoreGuard = 0;
		this.LoadMoreCommand = this.CanLoadMore
			.CombineLatest(isLoadingMore, (canLoadMore, loading) => canLoadMore && !loading)
			.ObserveOnCurrentSynchronizationContext()
			.ToReactiveCommand(false)
			.AddTo(this.CompositeDisposable);
		this.LoadMoreCommand
			.Where(_ => Interlocked.Exchange(ref loadingMoreGuard, 1) == 0)
			.SubscribeAwait(async (_, ct) => {
				isLoadingMore.Value = true;
				try {
					await mediaContentLibrary.LoadMoreAsync(ct).ConfigureAwait(false);
				} finally {
					Volatile.Write(ref loadingMoreGuard, 0);
					if (!isLoadingMore.IsDisposed) {
						isLoadingMore.Value = false;
					}
				}
			}, AwaitOperation.Sequential)
			.AddTo(this.CompositeDisposable);
		this.SelectedFile = new BindableReactiveProperty<IMediaItemViewModel?>(null).AddTo(this.CompositeDisposable);
		this.SelectedFiles = new BindableReactiveProperty<IMediaItemViewModel[]>([]).AddTo(this.CompositeDisposable);
		this.PendingPreviewStart = new ReactiveProperty<PreviewStartRequest?>(null).AddTo(this.CompositeDisposable);

		this.Files.CollectionChanged += this.OnFilesCollectionChanged;
		this._filesView.ViewChanged += this.OnFilesViewChanged;

		this.SubscribeSelectionRestore(navigationHistory);

		this._regroupRequests.AddTo(this.CompositeDisposable);
		this._regroupRequests
			.ObserveOnCurrentSynchronizationContext()
			.Subscribe(this.RegroupItem)
			.AddTo(this.CompositeDisposable);

		mediaContentLibrary.LoadedGroupState
			.Subscribe(state => {
				this._currentGroupState = state;
				var isGrouped = state.GroupKey != GroupKey.None;
				if (!isGrouped) {
					this.ClearGroups();
				} else {
					this.RebuildGroups();
				}
				this.GroupKeyDisplayName.Value = this.GetGroupKeyDisplayName(state.GroupKey);
				this.IsGrouped.Value = isGrouped;
			})
			.AddTo(this.CompositeDisposable);
	}

	public ReactiveCommand LoadMoreCommand {
		get;
	}

	public BindableReactiveProperty<bool> CanLoadMore {
		get;
	}

	/// <summary>
	/// 追加読み込み処理が現在実行中であるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsLoadingMore {
		get;
	}

	/// <summary>
	/// Load More UI を表示するかどうか（追加読み込み可能または読み込み中）を取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowLoadMore {
		get;
	}

	/// <summary>
	/// 未読み込みの残り件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> RemainingCount {
		get;
	}

	/// <summary>
	/// 未読み込みの残り件数を表す表示用テキスト（例: "残り 120 件"）を取得します。
	/// </summary>
	public BindableReactiveProperty<string> RemainingCountText {
		get;
	}

	/// <summary>
	/// 次回の追加読み込みで読み込まれる件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> NextLoadCount {
		get;
	}

	/// <summary>
	/// 次回の追加読み込み件数を表す表示用テキスト（例: "+50,000"）を取得します。
	/// </summary>
	public BindableReactiveProperty<string> NextLoadCountText {
		get;
	}

	/// <summary>
	/// 現在の読み込み進捗サマリーテキストを取得します。
	/// </summary>
	public BindableReactiveProperty<string> LoadMoreSummaryText {
		get;
	}

	/// <summary>
	/// Load More ボタンのツールチップテキストを取得します。
	/// </summary>
	public BindableReactiveProperty<string> LoadMoreToolTip {
		get;
	}

	public BindableReactiveProperty<int?> TotalCount {
		get;
	}

	/// <summary>
	/// 現在読み込まれている表示対象アイテムの件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> LoadedCount {
		get;
	}

	/// <summary>
	/// 現在グルーピング表示が有効であるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsGrouped {
		get;
	}

	/// <summary>
	/// 現在のグルーピング条件の表示名を取得します（グルーピングしていないときは空文字）。
	/// </summary>
	public BindableReactiveProperty<string> GroupKeyDisplayName {
		get;
	}

	/// <summary>
	/// グルーピング条件の表示名を取得します。
	/// </summary>
	/// <param name="groupKey">グルーピング条件。</param>
	/// <returns>表示名。<see cref="GroupKey.None"/> のときは空文字。</returns>
	private string GetGroupKeyDisplayName(GroupKey groupKey) {
		return groupKey == GroupKey.None ? string.Empty : GroupKeyHelper.GetKeyDisplayName(groupKey, this._stringProvider);
	}

	/// <summary>
	/// グルーピングされたメディアアイテムの一覧を取得します。
	/// </summary>
	public ResetOnRangeNotifyCollectionChangedList<MediaItemGroupViewModel> GroupedFiles {
		get;
	}

	/// <summary>
	/// ビューアーの現在先頭に表示されているグループを取得します。
	/// </summary>
	public BindableReactiveProperty<MediaItemGroupViewModel?> ActiveGroup {
		get;
	}

	public SearchConditionManagerViewModel SearchConditionManagerViewModel {
		get;
	}

	public DisposingNotifyCollectionChangedSynchronizedViewList<IMediaItemViewModel> Files {
		get;
	}

	public INotifyCollectionChangedSynchronizedViewList<SearchConditionViewModel> SearchConditions {
		get {
			return this.SearchConditionManagerViewModel.SearchConditions;
		}
	}

	public INotifyCollectionChangedSynchronizedViewList<SearchConditionViewModel> FilteredSearchConditionCandidates {
		get {
			return this.SearchConditionManagerViewModel.FilteredSearchConditionCandidates;
		}
	}

	public BindableReactiveProperty<IMediaItemViewModel?> SelectedFile {
		get;
	}

	public BindableReactiveProperty<IMediaItemViewModel[]> SelectedFiles {
		get;
	}

	/// <summary>
	/// 詳細ビューアがまだ処理していない「指定位置から表示」の要求（動画の再生位置、アーカイブのページ）を取得します。
	/// 詳細ビューアは対象のメディアアイテムをプレビューに表示したときにこの要求を実行し、null に戻します。
	/// </summary>
	public ReactiveProperty<PreviewStartRequest?> PendingPreviewStart {
		get;
	}

	public BindableReactiveProperty<long?> SearchElapsedMilliseconds {
		get;
	}

	/// <summary>
	/// 初回検索（追加読み込みは含まない）を実行中かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsSearching {
		get;
	}

	public ISearchConditionNotificationDispatcher SearchConditionNotificationDispatcher {
		get {
			return this.SearchConditionManagerViewModel.SearchConditionNotificationDispatcher;
		}
	}

	public void RefreshSearchTokenCandidates(string word) {
		this.SearchConditionManagerViewModel.RefreshSearchTokenCandidates(word);
	}

	public void Reload() {
		this.SearchConditionManagerViewModel.Reload();
	}

	public async Task<IReadOnlyList<string>> GetRecentAlbumPathsAsync(int max = 12) {
		var albums = await this._albumRepository.GetRecentAlbumsAsync(max);
		return albums.Select(x => x.Path).ToList();
	}

	public async Task AddToAlbumAsync(string albumPath, IEnumerable<IMediaItemViewModel> mediaItems) {
		var ids = mediaItems.Select(x => x.FileModel.Id).Distinct().ToArray();
		if (ids.Length == 0) {
			return;
		}
		await this._albumRepository.AddItemsAsync(albumPath, ids);
	}

	/// <summary>
	/// 指定されたメディアアイテムのメタデータ更新をキューに追加します。
	/// </summary>
	/// <param name="mediaItems">更新対象のメディアアイテム</param>
	public void UpdateMetadata(IEnumerable<IMediaItemViewModel> mediaItems) {
		var ids = mediaItems.Select(x => x.FileModel.Id).Distinct().ToArray();
		if (ids.Length == 0) {
			return;
		}
		this._backgroundTasksModel.EnqueueMetadataUpdate(ids);
	}

	/// <summary>
	/// 戻る・進むで選択を復元したときに、そのアイテムを通知します（ビューアーが表示位置までスクロールするために使う）。
	/// </summary>
	public Observable<IMediaItemViewModel> SelectionRestored {
		get {
			return this._selectionRestored;
		}
	}

	/// <summary>
	/// 戻る・進むの履歴と選択状態を連動させます。
	/// 選択の変更は現在の履歴に記録し、戻る・進むのあとは、その履歴で選んでいたアイテムが検索結果に現れたら選択し直します。
	/// </summary>
	/// <param name="navigationHistory">このタブの戻る・進むの履歴。</param>
	private void SubscribeSelectionRestore(SearchNavigationHistory navigationHistory) {
		this._selectionRestored.AddTo(this.CompositeDisposable);
		navigationHistory.Navigated
			.Subscribe(id => {
				this._navigationVersion++;
				this._pendingRestoreItemId = id;
				this._pendingRestoreSearchStarted = false;
			})
			.AddTo(this.CompositeDisposable);
		// 復元待ちの間は、検索のやり直しで選択が外れても履歴の記録を上書きしない
		this.SelectedFile
			.Where(_ => this._pendingRestoreItemId is null)
			.Subscribe(file => navigationHistory.UpdateCurrentSelection(file?.FileModel.Id))
			.AddTo(this.CompositeDisposable);
		// 検索が終わっても見つからなかった（読み込み件数の上限を超えた・削除されたなど）場合は復元をあきらめる
		this.SearchElapsedMilliseconds
			.Subscribe(elapsed => {
				if (elapsed is null) {
					this._pendingRestoreSearchStarted = true;
				} else if (this._pendingRestoreSearchStarted) {
					this._pendingRestoreItemId = null;
				}
			})
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// UI 同期リストのリセット時に選択状態をクリアし、追加時には戻る・進むで復元待ちのアイテムを選択し直します。
	/// </summary>
	private void OnFilesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
		switch (e.Action) {
			case NotifyCollectionChangedAction.Reset:
				this.SelectedFile.Value = null;
				this.SelectedFiles.Value = [];
				break;
			case NotifyCollectionChangedAction.Add when this._pendingRestoreItemId is { } pendingId && e.NewItems is { } newItems:
				if (newItems.OfType<IMediaItemViewModel>().FirstOrDefault(x => x.FileModel.Id == pendingId) is { } item) {
					this._pendingRestoreItemId = null;
					this.RestoreSelection(item);
				}
				break;
			default:
				break;
		}
	}

	/// <summary>
	/// 戻る・進むで復元するアイテムを選択します。
	/// ビューアーのリストが追加を反映してから選択するよう、UI スレッドのキューに積んで実行します。
	/// </summary>
	/// <param name="item">選択するアイテム。</param>
	private void RestoreSelection(IMediaItemViewModel item) {
		var version = this._navigationVersion;
		void Select() {
			if (this.DisposeState != DisposeState.NotDisposed || version != this._navigationVersion) {
				// 破棄済み、または待つ間に次の戻る・進むがあった
				return;
			}
			this.SelectedFiles.Value = [item];
			this.SelectedFile.Value = item;
			this._selectionRestored.OnNext(item);
		}
		if (SynchronizationContext.Current is { } context) {
			context.Post(_ => Select(), null);
		} else {
			Select();
		}
	}

	/// <summary>
	/// 同期ビューのバッチ単位の変更通知を受けて <see cref="GroupedFiles"/> を同期します。
	/// </summary>
	private void OnFilesViewChanged(in SynchronizedViewChangedEventArgs<IMediaItemModel, IMediaItemViewModel> e) {
		switch (e.Action) {
			case NotifyCollectionChangedAction.Reset:
				this.RebuildGroups();
				break;

			case NotifyCollectionChangedAction.Add:
				if (e.IsSingleItem) {
					ReadOnlySpan<IMediaItemViewModel> single = [e.NewItem.View];
					this.AppendItemsToGroups(single);
				} else if (e.NewViews.Length > 0) {
					this.AppendItemsToGroups(e.NewViews);
				}
				break;

			case NotifyCollectionChangedAction.Remove:
				if (e.IsSingleItem) {
					ReadOnlySpan<IMediaItemViewModel> single = [e.OldItem.View];
					this.RemoveItemsFromGroups(single);
				} else if (e.OldViews.Length > 0) {
					this.RemoveItemsFromGroups(e.OldViews);
				}
				break;

			default:
				if (this._currentGroupState.GroupKey != GroupKey.None) {
					this.RebuildGroups();
				}
				break;
		}
		this.LoadedCount.Value = this._filesView.Count;
	}

	/// <summary>
	/// 指定されたアイテムが属するグループを O(1) で特定して返します。
	/// </summary>
	/// <param name="item">対象のメディアアイテム。</param>
	/// <returns>対応するグループ ViewModel。該当しない場合は <c>null</c>。</returns>
	public MediaItemGroupViewModel? FindGroupForItem(IMediaItemViewModel? item) {
		if (item is null || this._currentGroupState.GroupKey == GroupKey.None) {
			return null;
		}
		var descriptor = GroupKeyHelper.GetGroupDescriptor(
			item.FileModel,
			this._currentGroupState.GroupKey,
			this._currentGroupState.ReferenceDate,
			this._stringProvider);
		return this._groupMap.TryGetValue(descriptor.Id, out var group) ? group : null;
	}

	/// <summary>
	/// 指定されたアイテムが属するグループを <see cref="ActiveGroup"/> として設定します。
	/// </summary>
	/// <param name="item">ビューアーの先頭等に現在表示されているメディアアイテム。</param>
	public void UpdateActiveGroupForItem(IMediaItemViewModel? item) {
		var group = this.FindGroupForItem(item);
		if (!ReferenceEquals(this.ActiveGroup.Value, group)) {
			this.ActiveGroup.Value = group;
		}
	}

	/// <summary>
	/// すべてのグループとそれらが保持するリソースを破棄してクリアします。
	/// </summary>
	private void ClearGroups() {
		this.ActiveGroup.Value = null;
		if (this._groupedFiles.Count == 0 && this._groupMap.Count == 0) {
			return;
		}
		var groupsToDispose = this._groupedFiles.ToArray();
		this._groupMap.Clear();
		this._groupSortKeys.Clear();
		this._groupedFiles.Clear();
		this._itemGroups.Clear();
		foreach (var subscription in this._itemChangeSubscriptions.Values) {
			subscription.Dispose();
		}
		this._itemChangeSubscriptions.Clear();
		foreach (var group in groupsToDispose) {
			group.Dispose();
		}
	}

	/// <summary>
	/// 現在のビュー全体から <see cref="GroupedFiles"/> を再構築します。
	/// </summary>
	private void RebuildGroups() {
		this.ClearGroups();
		if (this._currentGroupState.GroupKey == GroupKey.None || this._filesView.Count == 0) {
			return;
		}

		var items = new List<IMediaItemViewModel>(this._filesView.Count);
		foreach (var (_, view) in this._filesView.Filtered) {
			items.Add(view);
		}
		this.AppendItemsToGroups(CollectionsMarshal.AsSpan(items));
	}

	/// <summary>
	/// 指定されたメディアアイテム列を連続グループごとにまとめ、<see cref="GroupedFiles"/> へ追加します。
	/// </summary>
	private void AppendItemsToGroups(ReadOnlySpan<IMediaItemViewModel> items) {
		var groupKey = this._currentGroupState.GroupKey;
		if (groupKey == GroupKey.None || items.Length == 0) {
			return;
		}

		var referenceDate = this._currentGroupState.ReferenceDate;
		var newGroups = new List<MediaItemGroupViewModel>();
		MediaItemGroupViewModel? currentGroup = null;
		var currentChunk = new List<IMediaItemViewModel>();

		void FlushChunk() {
			if (currentGroup is null || currentChunk.Count == 0) {
				return;
			}
			currentGroup.AddItems(currentChunk);
			foreach (var chunkItem in currentChunk) {
				this.TrackItem(chunkItem, currentGroup);
			}
			currentChunk.Clear();
		}

		foreach (var item in items) {
			var descriptor = GroupKeyHelper.GetGroupDescriptor(
				item.FileModel,
				groupKey,
				referenceDate,
				this._stringProvider);

			if (currentGroup is not null && string.Equals(currentGroup.GroupId, descriptor.Id, StringComparison.Ordinal)) {
				currentChunk.Add(item);
				continue;
			}

			FlushChunk();

			if (!this._groupMap.TryGetValue(descriptor.Id, out var targetGroup)) {
				var createdGroup = new MediaItemGroupViewModel(descriptor.Id, descriptor.DisplayName, descriptor.ShortName, descriptor.Context);
				this._groupMap.Add(descriptor.Id, createdGroup);
				this._groupSortKeys[descriptor.Id] = GroupKeyHelper.GetGroupSortKey(item.FileModel, groupKey, referenceDate);
				newGroups.Add(createdGroup);
				targetGroup = createdGroup;
			}

			currentGroup = targetGroup;
			currentChunk.Add(item);
		}

		FlushChunk();

		if (newGroups.Count == 0) {
			return;
		}

		// 通常は DB がグループ順に返すため末尾に追加するだけでよいが、
		// 並び順の途中に入るグループ（追加読み込みで後から現れたものなど）は、到着順ではなくグループの順序の位置に入れる
		if (newGroups.Count > BatchGroupResetThreshold && this.CanAppendInOrder(newGroups)) {
			this._groupedFiles.AddRange(newGroups);
		} else {
			foreach (var group in newGroups) {
				this.InsertGroupInOrder(group);
			}
		}

		if (this.ActiveGroup.Value is null && this._groupedFiles.Count > 0) {
			this.ActiveGroup.Value = this._groupedFiles[0];
		}
	}

	/// <summary>
	/// 削除されたアイテムを各グループから取り除き、空になったグループを破棄・除去します。
	/// </summary>
	private void RemoveItemsFromGroups(ReadOnlySpan<IMediaItemViewModel> items) {
		if (this._groupedFiles.Count == 0 || items.Length == 0) {
			return;
		}

		var groupKey = this._currentGroupState.GroupKey;
		var referenceDate = this._currentGroupState.ReferenceDate;

		foreach (var item in items) {
			// 属しているグループは記録から引く（グループ分けに使う値が変わっていても正しいグループから外せる）
			this._itemGroups.TryGetValue(item, out var targetGroup);
			this.UntrackItem(item);

			if (targetGroup is null && groupKey != GroupKey.None) {
				var descriptor = GroupKeyHelper.GetGroupDescriptor(
					item.FileModel,
					groupKey,
					referenceDate,
					this._stringProvider);
				this._groupMap.TryGetValue(descriptor.Id, out targetGroup);
			}

			if (targetGroup is not null && targetGroup.RemoveItem(item)) {
				this.RemoveGroupIfEmpty(targetGroup);
				continue;
			}

			// フォールバック探索
			for (var i = this._groupedFiles.Count - 1; i >= 0; i--) {
				var group = this._groupedFiles[i];
				if (group.RemoveItem(item)) {
					this.RemoveGroupIfEmpty(group);
					break;
				}
			}
		}
	}

	/// <summary>
	/// アイテムが属するグループを記録し、グループ分けに使う値の変更を監視します。
	/// </summary>
	/// <param name="item">対象のメディアアイテム。</param>
	/// <param name="group">属するグループ。</param>
	private void TrackItem(IMediaItemViewModel item, MediaItemGroupViewModel group) {
		this._itemGroups[item] = group;
		if (!this._itemChangeSubscriptions.ContainsKey(item) && item.FileModel?.Changed is { } changed) {
			this._itemChangeSubscriptions.Add(item, changed.Subscribe(_ => this._regroupRequests.OnNext(item)));
		}
	}

	/// <summary>
	/// アイテムの所属グループの記録と、変更の監視を解除します。
	/// </summary>
	/// <param name="item">対象のメディアアイテム。</param>
	private void UntrackItem(IMediaItemViewModel item) {
		this._itemGroups.Remove(item);
		if (this._itemChangeSubscriptions.Remove(item, out var subscription)) {
			subscription.Dispose();
		}
	}

	/// <summary>
	/// 評価の変更などでグループ分けに使う値が変わったアイテムを、新しいグループへ移します。
	/// </summary>
	/// <param name="item">対象のメディアアイテム。</param>
	private void RegroupItem(IMediaItemViewModel item) {
		var groupKey = this._currentGroupState.GroupKey;
		if (groupKey == GroupKey.None || !this._itemGroups.TryGetValue(item, out var currentGroup)) {
			return;
		}

		var referenceDate = this._currentGroupState.ReferenceDate;
		var descriptor = GroupKeyHelper.GetGroupDescriptor(item.FileModel, groupKey, referenceDate, this._stringProvider);
		if (string.Equals(currentGroup.GroupId, descriptor.Id, StringComparison.Ordinal)) {
			return;
		}

		if (!this._groupMap.TryGetValue(descriptor.Id, out var targetGroup)) {
			var createdGroup = new MediaItemGroupViewModel(descriptor.Id, descriptor.DisplayName, descriptor.ShortName, descriptor.Context);
			this._groupMap.Add(descriptor.Id, createdGroup);
			this._groupSortKeys[descriptor.Id] = GroupKeyHelper.GetGroupSortKey(item.FileModel, groupKey, referenceDate);
			this.InsertGroupInOrder(createdGroup);
			targetGroup = createdGroup;
		}

		currentGroup.RemoveItem(item);
		targetGroup.AddItems([item]);
		this._itemGroups[item] = targetGroup;
		this.RemoveGroupIfEmpty(currentGroup);
	}

	/// <summary>
	/// グループが空になっていれば、一覧から取り除いて破棄します。
	/// </summary>
	/// <param name="group">対象のグループ。</param>
	private void RemoveGroupIfEmpty(MediaItemGroupViewModel group) {
		if (group.Items.Count > 0) {
			return;
		}
		this._groupMap.Remove(group.GroupId);
		this._groupSortKeys.Remove(group.GroupId);
		this._groupedFiles.Remove(group);
		if (ReferenceEquals(this.ActiveGroup.Value, group)) {
			this.ActiveGroup.Value = this._groupedFiles.Count > 0 ? this._groupedFiles[0] : null;
		}
		group.Dispose();
	}

	/// <summary>
	/// グループの並び順（昇順・降順）に従って 2 つのグループを比較します。
	/// </summary>
	private int CompareGroups(MediaItemGroupViewModel x, MediaItemGroupViewModel y) {
		var result = this._groupSortKeys.GetValueOrDefault(x.GroupId).CompareTo(this._groupSortKeys.GetValueOrDefault(y.GroupId));
		return this._currentGroupState.Direction == ListSortDirection.Descending ? -result : result;
	}

	/// <summary>
	/// グループを、並び順に従った位置に挿入します（同じ順位のグループの後ろに入れる）。
	/// </summary>
	/// <param name="group">挿入するグループ。</param>
	private void InsertGroupInOrder(MediaItemGroupViewModel group) {
		var index = this._groupedFiles.Count;
		while (index > 0 && this.CompareGroups(group, this._groupedFiles[index - 1]) < 0) {
			index--;
		}
		if (index == this._groupedFiles.Count) {
			this._groupedFiles.Add(group);
		} else {
			this._groupedFiles.Insert(index, group);
		}
	}

	/// <summary>
	/// 新しいグループ群が、並び順を崩さずに末尾へまとめて追加できるかを判定します。
	/// </summary>
	/// <param name="newGroups">追加するグループ群。</param>
	/// <returns>末尾へまとめて追加できる場合は <c>true</c>。</returns>
	private bool CanAppendInOrder(List<MediaItemGroupViewModel> newGroups) {
		var previous = this._groupedFiles.Count > 0 ? this._groupedFiles[^1] : null;
		foreach (var group in newGroups) {
			if (previous is not null && this.CompareGroups(group, previous) < 0) {
				return false;
			}
			previous = group;
		}
		return true;
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			this._filesView.ViewChanged -= this.OnFilesViewChanged;
			this.Files.CollectionChanged -= this.OnFilesCollectionChanged;
			this.ClearGroups();
		}
		base.Dispose(disposing);
	}
}