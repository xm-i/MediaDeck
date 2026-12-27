using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Repositories;

namespace MediaDeck.Core.Models.Files;

[Inject(InjectServiceLifetime.Scoped)]
public class SearchConditionManager : ModelBase {
	private readonly ITagsManager _tagsManager;
	private readonly FolderRepository _folderRepository;

	/// <summary>利用者の操作で検索条件が変わったときの通知の発行元</summary>
	private readonly Subject<Unit> _committed = new();

	/// <summary>自動書き換えで検索条件が変わったときの通知の発行元</summary>
	private readonly Subject<Unit> _rewritten = new();

	public SearchConditionManager(ISearchConditionNotificationDispatcher dispatcher, ITagsManager tagsManager, FolderRepository folderRepository, TabStateModel tabState) {
		this._tagsManager = tagsManager;
		this._folderRepository = folderRepository;

		this._committed.AddTo(this.CompositeDisposable);
		this._rewritten.AddTo(this.CompositeDisposable);

		// 検索ワード（トークン）の追加・削除・更新を SearchConditions リストに反映し、利用者の操作による変更として通知する
		// 外から追加される条件（詳細ペインのタグなど）は、OR の行があっても先頭の行に足す
		dispatcher.AddRequest.Subscribe(x => this.ApplyUserChange(list => SearchConditionRows.AddToRow(list, 0, x))).AddTo(this.CompositeDisposable);
		dispatcher.RemoveRequest.Subscribe(x => this.ApplyUserChange(list => list.Remove(x))).AddTo(this.CompositeDisposable);
		dispatcher.UpdateRequest.Subscribe(this.ApplyUserChange).AddTo(this.CompositeDisposable);
		// 検索欄のサジェストから選んだ条件は、検索欄がリストへ直接追加したあとにこの通知が来る
		dispatcher.SearchConditionChanged.Subscribe(_ => this._committed.OnNext(Unit.Default)).AddTo(this.CompositeDisposable);
		// リネームへの追従や戻る・進むでの復元は、利用者の新しい操作としては扱わない
		dispatcher.RewriteRequest.Subscribe(x => {
			x(this.SearchConditions);
			SearchConditionRows.Normalize(this.SearchConditions);
			this._rewritten.OnNext(Unit.Default);
		}).AddTo(this.CompositeDisposable);

		// タブ状態の初期値を SearchConditions に復元する。タブを開いていない間に削除されたタグの条件は含めない
		this.SearchConditions.AddRange(tabState.SearchState.SearchCondition.Where(x => x is not TagSearchCondition { TagName: null }).ToArray());
		SearchConditionRows.Normalize(this.SearchConditions);

		// SearchConditions の変更をタブ状態に同期する
		this.SearchConditions.ObserveChanged()
			.Subscribe(_ => {
				tabState.SearchState.SearchCondition.Clear();
				tabState.SearchState.SearchCondition.AddRange(this.SearchConditions.ToArray());
			})
			.AddTo(this.CompositeDisposable);

		// タグおよびフォルダの変更を監視して、サジェスト候補をリアクティブに更新する
		this._tagsManager.Tags.ObserveChanged()
			.Subscribe(_ => {
				this.UpdateCandidates();
			})
			.AddTo(this.CompositeDisposable);

		// 削除されたタグの条件を取り除いて、検索し直す
		this._tagsManager.Tags.ObserveRemove()
			.Where(x => this.SearchConditions.OfType<TagSearchCondition>().Any(c => c.TagId == x.Value.TagId))
			.Subscribe(x => dispatcher.RewriteRequest.OnNext(list => TagSearchCondition.RemoveDeletedTag(list, x.Value.TagId)))
			.AddTo(this.CompositeDisposable);

		this._folderRepository.RootFolder
			.Subscribe(_ => {
				this.UpdateCandidates();
			})
			.AddTo(this.CompositeDisposable);

		// 候補リストを初期化する
		this.UpdateCandidates();
	}

	/// <summary>
	/// 利用者の操作（フォルダの選択、タグ検索、検索欄への入力など）で検索条件が変わったときに通知します。
	/// 条件が実際には変わっていない場合も通知することがあります。
	/// </summary>
	public Observable<Unit> Committed {
		get {
			return this._committed;
		}
	}

	/// <summary>
	/// リネームへの追従や戻る・進むでの復元など、利用者の新しい操作ではない書き換えで検索条件が変わったときに通知します。
	/// </summary>
	public Observable<Unit> Rewritten {
		get {
			return this._rewritten;
		}
	}

	/// <summary>現在の検索ワード（トークン）条件リスト</summary>
	public ObservableList<ISearchCondition> SearchConditions { get; } = [];

	/// <summary>検索条件候補リスト（サジェスト用）</summary>
	public ObservableList<ISearchCondition> SearchConditionCandidates { get; } = [];

	/// <summary>
	/// 利用者の操作による変更を検索条件リストに適用し、<see cref="Committed"/> を通知します。
	/// </summary>
	/// <param name="change">リストへの変更処理。</param>
	private void ApplyUserChange(Action<ObservableList<ISearchCondition>> change) {
		change(this.SearchConditions);
		// 条件を外して空になった OR の行は消す
		SearchConditionRows.Normalize(this.SearchConditions);
		this._committed.OnNext(Unit.Default);
	}

	/// <summary>
	/// 検索条件の候補リストを最新の状態に更新します。
	/// </summary>
	private void UpdateCandidates() {
		this.SearchConditionCandidates.Clear();

		// タグ候補の追加
		this.SearchConditionCandidates.AddRange(
			this._tagsManager.Tags.Select(x => new TagSearchCondition(this._tagsManager) { TagId = x.TagId } as ISearchCondition));

		// フォルダ候補の追加（フォルダツリーの初期設定と同じく、サブフォルダのファイルも対象にする）
		this.SearchConditionCandidates.AddRange(
			this._folderRepository.GetAllFolders().Select(x => new FolderSearchCondition { FolderPath = x.FolderPath, IncludeSubDirectories = true } as ISearchCondition));

		// MediaItem の各プロパティに対する prop. サジェストスタブを登録する
		this.SearchConditionCandidates.AddRange(
			MediaItemPropertyCatalog.Descriptors.Select(d => new PropertySearchCondition { PropertyName = d.Name } as ISearchCondition));

		// メタデータ（JSON）検索用の meta. サジェストスタブを1件登録する
		this.SearchConditionCandidates.Add(new MetadataSearchCondition());
	}
}