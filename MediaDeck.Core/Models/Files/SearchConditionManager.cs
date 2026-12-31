using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Repositories;

namespace MediaDeck.Core.Models.Files;

[Inject(InjectServiceLifetime.Scoped)]
public class SearchConditionManager : ModelBase {
	private readonly ITagsManager _tagsManager;
	private readonly FolderRepository _folderRepository;
	private readonly AlbumRepository _albumRepository;
	private readonly AddressRepository? _addressRepository;
	private readonly RecentSearchConditionHistory _recentConditions;
	private readonly CustomPropertiesManager? _customProperties;

	/// <summary>
	/// 最近使った条件を候補に出す数の上限
	/// </summary>
	public const int MaxRecentSuggestions = 8;

	/// <summary>候補のフォルダのパスごとの、サブフォルダを含むファイル数</summary>
	private readonly Dictionary<string, long> _folderFileCounts = new(StringComparer.Ordinal);

	/// <summary>候補のアルバムのパスごとの、サブアルバムを含むファイル数</summary>
	private readonly Dictionary<string, long> _albumFileCounts = new(StringComparer.Ordinal);

	/// <summary>候補の住所の識別子ごとの、配下を含むファイル数</summary>
	private readonly Dictionary<string, long> _addressFileCounts = new(StringComparer.Ordinal);

	/// <summary>利用者の操作で検索条件が変わったときの通知の発行元</summary>
	private readonly Subject<Unit> _committed = new();

	/// <summary>自動書き換えで検索条件が変わったときの通知の発行元</summary>
	private readonly Subject<Unit> _rewritten = new();

	/// <summary>
	/// <see cref="SearchConditionManager"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dispatcher">検索条件通知ディスパッチャ。</param>
	/// <param name="tagsManager">タグマネージャー。</param>
	/// <param name="folderRepository">フォルダの候補の取得元。</param>
	/// <param name="albumRepository">アルバムの候補の取得元。</param>
	/// <param name="recentConditions">検索欄で最近使った条件の履歴。</param>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="customProperties">カスタムプロパティの候補の取得元。省略した場合、カスタムプロパティは候補に出さない。</param>
	/// <param name="addressRepository">場所（住所）の候補の取得元。省略した場合、住所は候補に出さない。</param>
	public SearchConditionManager(
		ISearchConditionNotificationDispatcher dispatcher,
		ITagsManager tagsManager,
		FolderRepository folderRepository,
		AlbumRepository albumRepository,
		RecentSearchConditionHistory recentConditions,
		TabStateModel tabState,
		CustomPropertiesManager? customProperties = null,
		AddressRepository? addressRepository = null) {
		this._tagsManager = tagsManager;
		this._folderRepository = folderRepository;
		this._albumRepository = albumRepository;
		this._addressRepository = addressRepository;
		this._recentConditions = recentConditions;
		this._customProperties = customProperties;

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

		// タブ状態の初期値を SearchConditions に復元する。タブを開いていない間に削除されたタグやカスタムプロパティの条件は含めない
		this.SearchConditions.AddRange(tabState.SearchState.SearchCondition
			.Where(x => x is not TagSearchCondition { TagName: null } && !CustomPropertySearchCondition.IsUnavailable(x))
			.ToArray());
		SearchConditionRows.Normalize(this.SearchConditions);

		// SearchConditions の変更をタブ状態に同期する
		this.SearchConditions.ObserveChanged()
			.Subscribe(_ => {
				tabState.SearchState.SearchCondition.Clear();
				tabState.SearchState.SearchCondition.AddRange(this.SearchConditions.ToArray());
			})
			.AddTo(this.CompositeDisposable);

		// タグ・フォルダ・アルバムの変更を監視して、サジェスト候補をリアクティブに更新する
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

		// 統合されたタグの条件は、削除されたものとして取り除かれる前に統合先のタグに付け替えて、検索し直す
		this._tagsManager.TagMerged?
			.Where(x => this.SearchConditions.OfType<TagSearchCondition>().Any(c => c.TagId == x.Source.TagId))
			.Subscribe(x => dispatcher.RewriteRequest.OnNext(list => TagSearchCondition.ReplaceMergedTag(list, x.Source.TagId, x.Target.TagId)))
			.AddTo(this.CompositeDisposable);

		// カスタムプロパティの変更を候補に反映し、削除されたカスタムプロパティや選択肢の条件を取り除いて検索し直す
		this._customProperties?.Definitions
			.Skip(1)
			.Subscribe(_ => {
				this.UpdateCandidates();
				if (this.SearchConditions.Any(CustomPropertySearchCondition.IsUnavailable)) {
					dispatcher.RewriteRequest.OnNext(CustomPropertySearchCondition.RemoveUnavailable);
				}
			})
			.AddTo(this.CompositeDisposable);

		this._folderRepository.RootFolder
			.Subscribe(_ => {
				this.UpdateCandidates();
			})
			.AddTo(this.CompositeDisposable);

		this._albumRepository.RootAlbum
			.Subscribe(_ => {
				this.UpdateCandidates();
			})
			.AddTo(this.CompositeDisposable);

		this._addressRepository?.RootAddress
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
	/// 検索欄の入力に一致する候補を、出す順に並べて件数を絞って取得します。
	/// </summary>
	/// <param name="word">検索欄の入力。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>出す候補。入力が空の場合は空。</returns>
	public IReadOnlyList<SearchConditionSuggestion> GetSuggestions(string word, IStringProvider stringProvider) {
		return [.. SearchConditionSuggestionRanker.Rank(this.SearchConditionCandidates, word, this.GetCount, stringProvider)
			// 既に使っている候補は、ほかの行にも追加できるよう別のインスタンスにする
			.Select(x => this.SearchConditions.Any(c => ReferenceEquals(c, x.Condition)) ? x with { Condition = x.Condition.Copy() } : x)];
	}

	/// <summary>
	/// 何も入力していないときに出す、最近使った条件の候補を新しい順に取得します。
	/// </summary>
	/// <param name="appliedConditions">入力先の行に既にある条件。同じ内容のものは候補に出さない。</param>
	/// <returns>出す候補。</returns>
	public IReadOnlyList<SearchConditionSuggestion> GetRecentSuggestions(IEnumerable<ISearchCondition> appliedConditions) {
		var applied = appliedConditions.Select(x => x.GetIdentity()).ToHashSet(StringComparer.Ordinal);
		return [.. this._recentConditions.Entries
			.Where(x => this.IsAvailable(x) && !applied.Contains(x.GetIdentity()))
			.Take(MaxRecentSuggestions)
			.Select(x => new SearchConditionSuggestion(x.Copy(), null, true))];
	}

	/// <summary>
	/// 検索欄で使った条件を、最近使った条件として記録します。
	/// </summary>
	/// <param name="condition">使った条件。</param>
	public void RecordRecentCondition(ISearchCondition condition) {
		this._recentConditions.Add(condition);
	}

	/// <summary>
	/// 記録してある条件の対象（タグ・フォルダ）が、今もあるかどうかを判定します。
	/// </summary>
	/// <param name="condition">検索条件。</param>
	/// <returns>ある場合と、まだ読み込んでいなくて分からない場合は <see langword="true"/>。</returns>
	private bool IsAvailable(ISearchCondition condition) {
		return condition switch {
			TagSearchCondition tag => tag.TagName != null,
			CustomPropertySearchCondition customProperty => customProperty.IsAvailable(),
			FolderSearchCondition folder => this._folderFileCounts.Count == 0 || this._folderFileCounts.ContainsKey(folder.FolderPath),
			_ => true,
		};
	}

	/// <summary>
	/// 候補の件数（タグが付いたファイル数、フォルダ・アルバム内のファイル数）を取得します。
	/// </summary>
	/// <param name="condition">候補。</param>
	/// <returns>件数。件数のない種類では <see langword="null"/>。</returns>
	private long? GetCount(ISearchCondition condition) {
		return condition switch {
			TagSearchCondition tag => this._tagsManager.FindTagById(tag.TagId)?.UsageCount.Value,
			FolderSearchCondition folder when this._folderFileCounts.TryGetValue(folder.FolderPath, out var count) => count,
			AlbumSearchCondition album when this._albumFileCounts.TryGetValue(album.AlbumPath, out var count) => count,
			AddressSearchCondition address when this._addressFileCounts.TryGetValue(address.GetIdentity(), out var count) => count,
			_ => null,
		};
	}

	/// <summary>
	/// 検索条件の候補リストを最新の状態に更新します。
	/// </summary>
	private void UpdateCandidates() {
		var candidates = this.CreateCandidates();
		// ファイルの登録中は件数だけが何度も変わる。候補が同じなら一覧を変えず、表示中の候補が閉じたり出直したりしないようにする
		if (candidates.Select(x => x.GetIdentity()).SequenceEqual(this.SearchConditionCandidates.Select(x => x.GetIdentity()))) {
			return;
		}
		this.SearchConditionCandidates.Clear();
		this.SearchConditionCandidates.AddRange(candidates);
	}

	/// <summary>
	/// 今あるタグ・フォルダ・アルバムなどから、すべての候補を作ります。フォルダとアルバムの件数もあわせて更新します。
	/// </summary>
	/// <returns>すべての候補。</returns>
	private List<ISearchCondition> CreateCandidates() {
		var candidates = new List<ISearchCondition>();

		// タグ候補の追加
		candidates.AddRange(this._tagsManager.Tags.Select(x => new TagSearchCondition(this._tagsManager) { TagId = x.TagId }));

		// フォルダ候補の追加（フォルダツリーの初期設定と同じく、サブフォルダのファイルも対象にする）
		this._folderFileCounts.Clear();
		foreach (var folder in this._folderRepository.GetAllFolders()) {
			this._folderFileCounts[folder.FolderPath] = folder.FileCount;
			candidates.Add(new FolderSearchCondition { FolderPath = folder.FolderPath, IncludeSubDirectories = true });
		}

		// アルバム候補の追加（サブアルバムのファイルも対象にする）。スマートアルバムはファイルを登録しておらず、
		// アルバムの条件では何も見つからないため候補にしない
		this._albumFileCounts.Clear();
		foreach (var album in this._albumRepository.GetAllAlbums().Where(x => x.IsNotSmart)) {
			this._albumFileCounts[album.AlbumPath] = album.FileCount;
			candidates.Add(new AlbumSearchCondition { AlbumPath = album.AlbumPath, IncludeSubAlbums = true });
		}

		// 場所（住所）候補の追加
		this._addressFileCounts.Clear();
		if (this._addressRepository is { } addressRepository) {
			foreach (var addressNode in addressRepository.GetAllAddresses()) {
				var condition = new AddressSearchCondition { Address = addressNode.Address, IncludeSubDirectories = true };
				this._addressFileCounts[condition.GetIdentity()] = addressNode.FileCount;
				candidates.Add(condition);
			}
		}

		// カスタムプロパティの prop. サジェストスタブを登録する
		if (this._customProperties is { } customProperties) {
			candidates.AddRange(customProperties.Definitions.CurrentValue.Select(x => new CustomPropertySearchCondition(customProperties) { CustomPropertyId = x.Id }));
		}

		// MediaItem の各プロパティに対する prop. サジェストスタブを登録する
		candidates.AddRange(MediaItemPropertyCatalog.Descriptors.Select(d => new PropertySearchCondition { PropertyName = d.Name }));

		// メタデータ（JSON）検索用の meta. サジェストスタブを1件登録する
		candidates.Add(new MetadataSearchCondition());
		return candidates;
	}
}