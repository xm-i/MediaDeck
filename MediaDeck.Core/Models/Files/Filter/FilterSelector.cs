using System.Collections.Specialized;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.Filter;

/// <summary>
/// フィルターマネージャー
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class FilterSelector : ModelBase {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	public FilterSelector(TabStateModel tabState, SearchDefinitionsConfigModel searchDefinitions, ISearchConditionNotificationDispatcher dispatcher, ITagsManager? tagsManager = null) {
		this._searchConditionNotificationDispatcher = dispatcher;
		this._tagsManager = tagsManager;
		this._searchDefinitions = searchDefinitions;
		foreach (var fo in searchDefinitions.FilteringConditions) {
			this.FilteringConditions.Add(new FilteringCondition(fo, this._tagsManager));
		}

		this.CurrentFilteringConditions.Value = this.FilteringConditions
			.Where(x => tabState.SearchState.CurrentFilteringConditions.Value.Contains(x.FilterObject.Id))
			.ToArray();

		this._innerSubscriptions.AddTo(this.CompositeDisposable);
		this.RebuildInnerSubscriptions(this.CurrentFilteringConditions.Value);

		this.CurrentFilteringConditions
			.Subscribe(selected => {
				var conditions = selected ?? [];
				this.RebuildInnerSubscriptions(conditions);
				if (this._isRestoringSelection) {
					return;
				}
				tabState.SearchState.CurrentFilteringConditions.Value = conditions.Select(x => x.FilterObject.Id).ToArray();
				dispatcher.FilterChanged.OnNext(Unit.Default);
			})
			.AddTo(this.CompositeDisposable);

		NotifyCollectionChangedEventHandler<FilterObject> onDefinitionsChanged = this.OnSearchDefinitionsFilteringConditionsChanged;
		searchDefinitions.FilteringConditions.CollectionChanged += onDefinitionsChanged;
		Disposable.Create(() => {
			searchDefinitions.FilteringConditions.CollectionChanged -= onDefinitionsChanged;
		}).AddTo(this.CompositeDisposable);
	}

	private readonly CompositeDisposable _innerSubscriptions = [];
	private readonly ISearchConditionNotificationDispatcher _searchConditionNotificationDispatcher;
	private readonly SearchDefinitionsConfigModel _searchDefinitions;
	private readonly ITagsManager? _tagsManager;
	private bool _isRestoringSelection;

	private void OnSearchDefinitionsFilteringConditionsChanged(in NotifyCollectionChangedEventArgs<FilterObject> e) {
		switch (e.Action) {
			case NotifyCollectionChangedAction.Move when e.IsSingleItem: {
					if (e.OldStartingIndex != e.NewStartingIndex &&
						e.OldStartingIndex >= 0 && e.OldStartingIndex < this.FilteringConditions.Count &&
						e.NewStartingIndex >= 0 && e.NewStartingIndex < this.FilteringConditions.Count) {
						this.FilteringConditions.Move(e.OldStartingIndex, e.NewStartingIndex);
					}
					break;
				}
			case NotifyCollectionChangedAction.Add: {
					if (e.IsSingleItem) {
						var insertIndex = Math.Clamp(e.NewStartingIndex, 0, this.FilteringConditions.Count);
						this.FilteringConditions.Insert(insertIndex, new FilteringCondition(e.NewItem, this._tagsManager));
					} else {
						var insertIndex = Math.Clamp(e.NewStartingIndex, 0, this.FilteringConditions.Count);
						foreach (var item in e.NewItems) {
							this.FilteringConditions.Insert(insertIndex++, new FilteringCondition(item, this._tagsManager));
						}
					}
					break;
				}
			case NotifyCollectionChangedAction.Remove: {
					var removedSet = new HashSet<FilteringCondition>();
					if (e.IsSingleItem) {
						var index = e.OldStartingIndex;
						if (index >= 0 && index < this.FilteringConditions.Count) {
							var removed = this.FilteringConditions[index];
							this.FilteringConditions.RemoveAt(index);
							removedSet.Add(removed);
							removed.Dispose();
						}
					} else {
						var startIndex = e.OldStartingIndex;
						var count = e.OldItems.Length;
						for (var i = 0; i < count; i++) {
							if (startIndex >= 0 && startIndex < this.FilteringConditions.Count) {
								var removed = this.FilteringConditions[startIndex];
								this.FilteringConditions.RemoveAt(startIndex);
								removedSet.Add(removed);
								removed.Dispose();
							}
						}
					}

					var current = this.CurrentFilteringConditions.Value ?? [];
					if (removedSet.Count > 0 && current.Any(removedSet.Contains)) {
						this.CurrentFilteringConditions.Value = current.Where(c => !removedSet.Contains(c)).ToArray();
					}
					break;
				}
			default: {
					var previousIdList = (this.CurrentFilteringConditions.Value ?? []).Select(x => x.FilterObject.Id).ToHashSet();
					var oldConditions = this.FilteringConditions.ToArray();
					this.FilteringConditions.Clear();
					foreach (var old in oldConditions) {
						old.Dispose();
					}
					foreach (var fo in this._searchDefinitions.FilteringConditions) {
						this.FilteringConditions.Add(new FilteringCondition(fo, this._tagsManager));
					}

					var restored = this.FilteringConditions.Where(x => previousIdList.Contains(x.FilterObject.Id)).ToArray();
					var restoredIdSet = restored.Select(x => x.FilterObject.Id).ToHashSet();
					var selectionChanged = !previousIdList.SetEquals(restoredIdSet);
					if (!selectionChanged) {
						this._isRestoringSelection = true;
						try {
							this.CurrentFilteringConditions.Value = restored;
						} finally {
							this._isRestoringSelection = false;
						}
					} else {
						this.CurrentFilteringConditions.Value = restored;
					}
					break;
				}
		}
	}

	private void RebuildInnerSubscriptions(IReadOnlyCollection<FilteringCondition> selected) {
		this._innerSubscriptions.Clear();
		foreach (var condition in selected) {
			condition.OnUpdateFilteringConditions
				.Subscribe(_ => {
					this._searchConditionNotificationDispatcher.FilterChanged.OnNext(Unit.Default);
				})
				.AddTo(this._innerSubscriptions);
		}
	}

	/// <summary>
	/// 選択中のフィルター条件（複数選択：AND条件として適用される）
	/// </summary>
	public ReactiveProperty<FilteringCondition[]> CurrentFilteringConditions {
		get;
	} = new([]);

	/// <summary>
	/// フィルター条件リスト
	/// </summary>
	public ObservableList<FilteringCondition> FilteringConditions {
		get;
	} = [];

	/// <summary>
	/// フィルターマネージャーで選択したフィルターを引数に渡されたクエリに対しAND条件で適用して返却する。
	/// </summary>
	/// <param name="query">絞り込みクエリを適用するクエリ</param>
	/// <returns>フィルター適用後クエリ</returns>
	public IQueryable<MediaItem> SetFilterConditions(IQueryable<MediaItem> query) {
		foreach (var condition in this.CurrentFilteringConditions.Value ?? []) {
			query = condition.SetFilterConditions(query);
		}
		return query;
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			foreach (var condition in this.FilteringConditions) {
				condition.Dispose();
			}
			this.FilteringConditions.Clear();
		}
		base.Dispose(disposing);
	}
}