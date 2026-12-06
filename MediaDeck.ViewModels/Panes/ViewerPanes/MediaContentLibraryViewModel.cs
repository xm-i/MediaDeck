using System.Collections.Specialized;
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
	private LoadedGroupState _currentGroupState;

	public MediaContentLibraryViewModel(
		MediaContentLibrary mediaContentLibrary,
		SearchConditionManagerViewModel searchConditionManagerViewModel,
		IMediaItemTypeService MediaItemTypeService,
		AlbumRepository albumRepository,
		BackgroundTasksModel backgroundTasksModel,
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
		this.LoadedCount = new BindableReactiveProperty<int>(this._filesView.Count).AddTo(this.CompositeDisposable);
		this.ActiveGroup = new BindableReactiveProperty<MediaItemGroupViewModel?>(null).AddTo(this.CompositeDisposable);

		this._currentGroupState = mediaContentLibrary.LoadedGroupState.Value;
		this.IsGrouped = new BindableReactiveProperty<bool>(this._currentGroupState.GroupKey != GroupKey.None)
			.AddTo(this.CompositeDisposable);

		var isLoadingMore = new ReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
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

		this.Files.CollectionChanged += this.OnFilesCollectionChanged;
		this._filesView.ViewChanged += this.OnFilesViewChanged;

		mediaContentLibrary.LoadedGroupState
			.Subscribe(state => {
				this._currentGroupState = state;
				var isGrouped = state.GroupKey != GroupKey.None;
				if (!isGrouped) {
					this.ClearGroups();
				} else {
					this.RebuildGroups();
				}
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

	public BindableReactiveProperty<long?> SearchElapsedMilliseconds {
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
	/// UI 同期リストのリセット時に選択状態をクリアします。
	/// </summary>
	private void OnFilesCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
		if (e.Action == NotifyCollectionChangedAction.Reset) {
			this.SelectedFile.Value = null;
			this.SelectedFiles.Value = [];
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
		this._groupedFiles.Clear();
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
				var createdGroup = new MediaItemGroupViewModel(descriptor.Id, descriptor.DisplayName);
				this._groupMap.Add(descriptor.Id, createdGroup);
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

		if (newGroups.Count <= BatchGroupResetThreshold) {
			foreach (var group in newGroups) {
				this._groupedFiles.Add(group);
			}
		} else {
			this._groupedFiles.AddRange(newGroups);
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
			MediaItemGroupViewModel? targetGroup = null;
			if (groupKey != GroupKey.None) {
				var descriptor = GroupKeyHelper.GetGroupDescriptor(
					item.FileModel,
					groupKey,
					referenceDate,
					this._stringProvider);
				this._groupMap.TryGetValue(descriptor.Id, out targetGroup);
			}

			if (targetGroup is not null && targetGroup.RemoveItem(item)) {
				if (targetGroup.Items.Count == 0) {
					this._groupMap.Remove(targetGroup.GroupId);
					this._groupedFiles.Remove(targetGroup);
					if (ReferenceEquals(this.ActiveGroup.Value, targetGroup)) {
						this.ActiveGroup.Value = this._groupedFiles.Count > 0 ? this._groupedFiles[0] : null;
					}
					targetGroup.Dispose();
				}
				continue;
			}

			// グループキー不一致時などのフォールバック探索
			for (var i = this._groupedFiles.Count - 1; i >= 0; i--) {
				var group = this._groupedFiles[i];
				if (group.RemoveItem(item)) {
					if (group.Items.Count == 0) {
						this._groupMap.Remove(group.GroupId);
						this._groupedFiles.RemoveAt(i);
						if (ReferenceEquals(this.ActiveGroup.Value, group)) {
							this.ActiveGroup.Value = this._groupedFiles.Count > 0 ? this._groupedFiles[0] : null;
						}
						group.Dispose();
					}
					break;
				}
			}
		}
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