using System.ComponentModel;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.Group;

/// <summary>
/// タブごとのグルーピング条件と並び順方向を管理するモデル。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class GroupSelector : ModelBase {
	private readonly Subject<Unit> _onGroupConditionChanged = new();

	/// <summary>
	/// <see cref="GroupSelector"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="searchDefinitions">検索定義設定モデル。</param>
	/// <param name="dispatcher">検索条件変更通知ディスパッチャー。</param>
	public GroupSelector(TabStateModel tabState, SearchDefinitionsConfigModel searchDefinitions, ISearchConditionNotificationDispatcher dispatcher) {
		searchDefinitions.EnsureNormalizedGroupKeyOrder();
		this.GroupKeyOrder = searchDefinitions.GroupKeyOrder;
		this.CurrentGroupKey = tabState.SearchState.GroupKey;
		this.Direction = tabState.SearchState.GroupDirection;
		this._onGroupConditionChanged.AddTo(this.CompositeDisposable);

		this.CurrentGroupKey
			.Skip(1)
			.Subscribe(_ => {
				this._onGroupConditionChanged.OnNext(Unit.Default);
				dispatcher.GroupChanged.OnNext(Unit.Default);
			})
			.AddTo(this.CompositeDisposable);

		this.Direction
			.Skip(1)
			.Subscribe(_ => {
				if (this.IsGroupingEnabled) {
					this._onGroupConditionChanged.OnNext(Unit.Default);
					dispatcher.GroupChanged.OnNext(Unit.Default);
				}
			})
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// グループ化キーの表示順リストを取得します。
	/// </summary>
	public ObservableList<GroupKey> GroupKeyOrder {
		get;
	}

	/// <summary>
	/// カレントグルーピングキーを取得します。
	/// </summary>
	public ReactiveProperty<GroupKey> CurrentGroupKey {
		get;
	}

	/// <summary>
	/// グルーピングの並び順方向を取得します。
	/// </summary>
	public ReactiveProperty<ListSortDirection> Direction {
		get;
	}

	/// <summary>
	/// グルーピングが有効であるかどうかを取得します。
	/// </summary>
	public bool IsGroupingEnabled {
		get {
			return this.CurrentGroupKey.Value != GroupKey.None;
		}
	}

	/// <summary>
	/// 相対日付バケット判定用の現在の基準日を取得します。
	/// </summary>
	public DateTime CurrentReferenceDate {
		get;
		private set;
	} = DateTime.Today;

	/// <summary>
	/// グルーピング条件変更通知ストリームを取得します。
	/// </summary>
	public Observable<Unit> OnGroupConditionChanged {
		get {
			return this._onGroupConditionChanged.AsObservable();
		}
	}

	/// <summary>
	/// 基準日を最新の日付へ更新して返します。
	/// </summary>
	/// <param name="now">テスト等で明示指定する基準日時。省略時は <see cref="DateTime.Today"/>。</param>
	/// <returns>更新された基準日（時刻切り捨て）。</returns>
	public DateTime RefreshReferenceDate(DateTime? now = null) {
		this.CurrentReferenceDate = (now ?? DateTime.Today).Date;
		return this.CurrentReferenceDate;
	}

	/// <summary>
	/// 現在のグルーピング設定に従って、第 1 優先の並び替えをクエリへ適用します。
	/// </summary>
	/// <param name="query">対象クエリ。</param>
	/// <param name="referenceDate">基準日。省略時は <see cref="CurrentReferenceDate"/>。</param>
	/// <returns>グループ順適用後クエリ。グルーピング無効時は <c>null</c>。</returns>
	public IOrderedQueryable<MediaItem>? ApplyGroupOrder(IQueryable<MediaItem> query, DateTime? referenceDate = null) {
		return GroupKeyHelper.ApplyGroupOrder(
			query,
			this.CurrentGroupKey.Value,
			this.Direction.Value,
			referenceDate ?? this.CurrentReferenceDate);
	}
}