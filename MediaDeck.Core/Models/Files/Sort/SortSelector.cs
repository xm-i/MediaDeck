using System.ComponentModel;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.Core.Models.Files.Sort;

[Inject(InjectServiceLifetime.Scoped)]
public class SortSelector : ModelBase {
	private readonly CustomPropertiesManager? _customProperties;

	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="tabState">タブの状態</param>
	/// <param name="searchDefinitions">ソート条件の設定</param>
	/// <param name="dispatcher">検索条件の通知</param>
	/// <param name="customProperties">カスタムプロパティの設定。省略した場合、カスタムプロパティでの並べ替えは行わない</param>
	public SortSelector(TabStateModel tabState, SearchDefinitionsConfigModel searchDefinitions, ISearchConditionNotificationDispatcher dispatcher, CustomPropertiesManager? customProperties = null) {
		this._customProperties = customProperties;
		this.RegenerateRandomSeed();

		// 設定値初回値読み込み
		this.SortConditions = searchDefinitions.SortConditions;
		this.CurrentSortCondition = tabState.SearchState.CurrentSortCondition.ToTwoWayReactiveProperty(x => this.SortConditions.FirstOrDefault(sc => sc.Id == x), x => x?.Id, null, this.CompositeDisposable).AddTo(this.CompositeDisposable);
		this.Direction = tabState.SearchState.SortDirection;

		this._onUpdateSortConditionChanged.AddTo(this.CompositeDisposable);

		// ソート条件変更を内部 Subject に通知しつつ、Dispatcher 経由で検索発火を依頼する
		this.CurrentSortCondition.Select(_ => Unit.Default)
			.Merge(this.Direction.Select(_ => Unit.Default))
			.Subscribe(_ => {
				this.RegenerateRandomSeed();
				this._onUpdateSortConditionChanged.OnNext(Unit.Default);
				dispatcher.SortChanged.OnNext(Unit.Default);
			})
			.AddTo(this.CompositeDisposable);

		var itemChangedSubscription = new SerialDisposable().AddTo(this.CompositeDisposable);
		this.CurrentSortCondition.Subscribe(x => {
			itemChangedSubscription.Disposable = x?.SortItemObjects.ObserveChanged().Subscribe(_ => {
				this.RegenerateRandomSeed();
				this._onUpdateSortConditionChanged.OnNext(Unit.Default);
				dispatcher.SortChanged.OnNext(Unit.Default);
			});
		}).AddTo(this.CompositeDisposable);

		// 選択中の条件が削除されたら、未選択に戻す
		this.SortConditions.ObserveRemove()
			.Where(x => ReferenceEquals(x.Value, this.CurrentSortCondition.Value))
			.Subscribe(_ => this.CurrentSortCondition.Value = null)
			.AddTo(this.CompositeDisposable);

		// 手動リロード時にもシード値を更新
		dispatcher.ReloadRequested?.Subscribe(_ => this.RegenerateRandomSeed())
				.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// カレントソート条件
	/// </summary>
	public ReactiveProperty<SortObject?> CurrentSortCondition {
		get;
	}

	/// <summary>
	/// ソート条件リスト
	/// </summary>
	public ObservableList<SortObject> SortConditions {
		get;
	}

	/// <summary>
	/// ソート方向
	/// </summary>
	public ReactiveProperty<ListSortDirection> Direction {
		get;
	}

	/// <summary>
	/// ランダムソート用シード値
	/// </summary>
	public int RandomSeed {
		get;
		private set;
	}

	/// <summary>
	/// 現在選択されているソート条件にランダムソートが含まれているかどうかを取得します。
	/// </summary>
	public bool IsRandomSort {
		get {
			var cond = this.CurrentSortCondition.Value;
			if (cond == null || cond.SortItemObjects.Count == 0) {
				cond = this.SortConditions.FirstOrDefault(x => x.SortItemObjects.Count > 0);
			}
			return cond?.SortItemObjects.Any(x => x.SortItemKey == SortItemKey.Random) ?? false;
		}
	}

	/// <summary>
	/// ソート条件変更通知Subject
	/// </summary>
	private readonly Subject<Unit> _onUpdateSortConditionChanged = new();

	/// <summary>
	/// フィルター条件変更通知
	/// </summary>
	public Observable<Unit> OnSortConditionChanged {
		get {
			return this._onUpdateSortConditionChanged.AsObservable();
		}
	}

	/// <summary>
	/// ランダムソート用のシード値を新しく再生成します。
	/// </summary>
	public void RegenerateRandomSeed() {
		this.RandomSeed = Random.Shared.Next(1, 1_000_000_000);
	}

	/// <summary>
	/// IQueryable用ソート条件適用
	/// </summary>
	/// <param name="query">ソート対象のクエリ</param>
	/// <returns>ソート適用後クエリ。適用するソート条件がない場合は、登録した順に並べる</returns>
	public IOrderedQueryable<MediaItem> SetSortConditions(IQueryable<MediaItem> query) {
		var reverse = this.Direction.Value == ListSortDirection.Descending;
		if (this.ResolveActiveSortCondition() is not { } cond) {
			return reverse ? query.OrderByDescending(x => x.MediaItemId) : query.OrderBy(x => x.MediaItemId);
		}
		IOrderedQueryable<MediaItem>? sortedQuery = null;
		foreach (var si in this.CreateSortItems(cond)) {
			if (sortedQuery == null) {
				sortedQuery = si.ApplySort(query, reverse);
				continue;
			}

			sortedQuery = si.ApplyThenBySort(sortedQuery, reverse);
		}
		return sortedQuery ?? query.OrderBy(x => x.MediaItemId);
	}

	/// <summary>
	/// 既にグループ順などで並び替え済みのクエリに対して、セカンダリソート（ThenBy）として現在のソート条件を連結します。
	/// </summary>
	/// <param name="orderedQuery">第 1 ソート適用済みのクエリ。</param>
	/// <returns>ソート条件連結後クエリ。</returns>
	public IOrderedQueryable<MediaItem> AppendSortConditions(IOrderedQueryable<MediaItem> orderedQuery) {
		var reverse = this.Direction.Value == ListSortDirection.Descending;
		if (this.ResolveActiveSortCondition() is not { } cond) {
			return reverse ? orderedQuery.ThenByDescending(x => x.MediaItemId) : orderedQuery.ThenBy(x => x.MediaItemId);
		}
		var sortedQuery = orderedQuery;
		foreach (var si in this.CreateSortItems(cond)) {
			sortedQuery = si.ApplyThenBySort(sortedQuery, reverse);
		}
		return sortedQuery;
	}

	/// <summary>
	/// 現在有効なソート条件（未設定または項目空の場合はフォールバック先）を解決します。
	/// </summary>
	private SortObject? ResolveActiveSortCondition() {
		if (this.CurrentSortCondition.Value is not { } cond) {
			return null;
		}
		if (cond.SortItemObjects.Count == 0) {
			cond = this.SortConditions.FirstOrDefault(x => x.SortItemObjects.Count > 0);
			if (cond == null || cond.SortItemObjects.Count == 0) {
				return null;
			}
		}
		return cond;
	}

	/// <summary>
	/// ソート条件から、クエリに適用するソート項目を作成します。見つからないカスタムプロパティの項目は飛ばします。
	/// </summary>
	/// <param name="condition">ソート条件</param>
	/// <returns>ソート項目（優先順位の高い順）</returns>
	private IEnumerable<ISortItem> CreateSortItems(SortObject condition) {
		foreach (var item in condition.SortItemObjects) {
			if (item.SortItemKey != SortItemKey.CustomProperty) {
				yield return SortItemFactory.Create(item, this.RandomSeed);
			} else if (this._customProperties?.Find(item.CustomPropertyId) is { } definition) {
				yield return new CustomPropertySortItem(definition, item.Direction);
			}
		}
	}
}