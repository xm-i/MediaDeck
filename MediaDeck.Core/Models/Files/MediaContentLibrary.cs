using System.ComponentModel;
using System.Diagnostics;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.Core.Models.Files.Group;
using MediaDeck.Core.Models.Files.Loaders;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.Core.Models.Files;

[Inject(InjectServiceLifetime.Scoped)]
public class MediaContentLibrary : ModelBase {
	private readonly AsyncLock _asyncLock = new();
	private readonly FilesLoader _filesLoader;
	private readonly SearchConfigModel _searchConfig;
	private readonly SearchConditionManager _searchConditionManager;
	private readonly IUiDispatcher _uiDispatcher;
	private readonly GroupSelector? _groupSelector;
	private readonly IMediaItemTypeService? _mediaItemTypeService;
	private readonly CustomPropertyValueEditor? _customPropertyValues;
	private readonly SerialDisposable _searchDisposables = new();
	private readonly Lock _searchingGate = new();

	/// <summary>現在実行中の検索処理数</summary>
	private int _activeSearchCount;

	/// <summary>現在の検索結果に読み込み済みのメディアアイテム ID（追加読み込みで、続きのファイルだけを読むために使う）</summary>
	private readonly HashSet<long> _loadedIds = [];

	/// <summary>UI スレッド上の <see cref="Files"/> と同期した、ID からモデルを引く辞書</summary>
	private readonly Dictionary<long, IMediaItemModel> _loadedFilesById = [];

	/// <summary>まとまり単位の更新（一括再解析完了・閲覧履歴消去）が完了した際の通知</summary>
	private readonly Subject<Unit> _batchUpdated = new();

	/// <summary>直列処理中の一括再解析で、このタブの読み込み済みモデルを 1 件以上更新したかどうか</summary>
	private bool _hasReanalyzedInBatch;

	/// <summary>現在の検索の開始時点で登録されていたメディアアイテム ID の最大値（読み込み対象の上限）</summary>
	private long? _snapshotMaxMediaItemId;

	/// <summary>コンストラクタ</summary>
	public MediaContentLibrary(
		FilesLoader filesLoader,
		SearchConfigModel searchConfig,
		SearchConditionManager searchConditionManager,
		ISearchConditionNotificationDispatcher dispatcher,
		IUiDispatcher uiDispatcher,
		GroupSelector? groupSelector = null,
		IMediaItemTypeService? mediaItemTypeService = null,
		CustomPropertyValueEditor? customPropertyValues = null,
		DisplayItemsConfigModel? displayItemsConfig = null) {
		this._filesLoader = filesLoader;
		this._searchConfig = searchConfig;
		this._searchConditionManager = searchConditionManager;
		this._uiDispatcher = uiDispatcher;
		this._groupSelector = groupSelector;
		this._mediaItemTypeService = mediaItemTypeService;
		this._customPropertyValues = customPropertyValues;
		this._searchDisposables.AddTo(this.CompositeDisposable);
		this._batchUpdated.AddTo(this.CompositeDisposable);
		this.SearchElapsedMilliseconds.AddTo(this.CompositeDisposable);
		this.CanLoadMore.AddTo(this.CompositeDisposable);
		this.TotalCount.AddTo(this.CompositeDisposable);
		this.LoadedGroupState.AddTo(this.CompositeDisposable);
		this.IsSearching.AddTo(this.CompositeDisposable);

		// Dispatcher の統合ストリームを監視する。
		// Switch により、新しい検索リクエストが来たら前の検索タスクを自動キャンセルする。
		dispatcher.SearchRequested
			.SubscribeAwait(async (_, ct) => {
				await this.SearchAsync(ct).ConfigureAwait(false);
			}, AwaitOperation.Switch, false)
			.AddTo(this.CompositeDisposable);

		// 再解析完了時は検索全体を再実行せず、読み込み済みモデルをインプレース更新する。
		// 最後の 1 件が反映された直後に BatchUpdated を 1 回発行できるよう、同じ直列ストリームで処理する。
		Observable.Merge<object>(
				FileNotifications.FileReanalyzed.Select(static x => (object)x),
				FileNotifications.ReanalysisBatchCompleted.Select(static x => (object)x))
			.SubscribeAwait(async (message, _) => {
				switch (message) {
					case MediaItem record:
						await this.ApplyReanalyzedRecordAsync(record).ConfigureAwait(false);
						break;
					case Unit:
						await this.NotifyReanalysisBatchCompletedAsync().ConfigureAwait(false);
						break;
				}
			}, AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);

		// サムネイルの作り直しも同じく、読み込み済みモデルをインプレース更新する。
		FileNotifications.ThumbnailRegenerated
			.SubscribeAwait(async (thumbnail, ct) => {
				await this.ApplyRegeneratedThumbnailAsync(thumbnail, ct).ConfigureAwait(false);
			}, AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);

		// クラウドにしかないかどうかの変化も同じく、読み込み済みモデルをインプレース更新する。
		FileNotifications.CloudOnlyStatesChanged
			.SubscribeAwait(async (states, ct) => {
				await this.ApplyCloudOnlyStatesAsync(states, ct).ConfigureAwait(false);
			}, AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);

		// 閲覧履歴の消去も同じく、読み込み済みモデルをインプレース更新する。
		FileNotifications.ViewHistoryCleared
			.SubscribeAwait(async (_, ct) => {
				await this.ClearLastViewedTimesAsync(ct).ConfigureAwait(false);
			}, AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);

		// カスタムプロパティの値の変更も同じく、読み込み済みモデルをインプレース更新する。
		FileNotifications.CustomPropertiesUpdated
			.SubscribeAwait(async (values, ct) => {
				await this.ApplyCustomPropertyValuesAsync(values, ct).ConfigureAwait(false);
			}, AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);

		// 評価とキーワードの取り込みも同じく、読み込み済みモデルをインプレース更新する。
		FileNotifications.AnnotationsImported
			.SubscribeAwait(async (annotations, ct) => {
				await this.ApplyImportedAnnotationsAsync(annotations, ct).ConfigureAwait(false);
			}, AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);

		// カスタムプロパティの値は、カード・ツールチップ・ステータスバーに出す設定のときだけ一覧と一緒に読む。
		// 出す設定に変わったら、読み込み済みのファイルの値を足りない分だけ読む。
		if (displayItemsConfig is not null) {
			Observable.Merge(
					displayItemsConfig.OverlayItems.AsUnitObservable(),
					displayItemsConfig.InfoRows.AsUnitObservable(),
					displayItemsConfig.ToolTipItems.AsUnitObservable(),
					displayItemsConfig.StatusBarItems.AsUnitObservable())
				.Select(_ => DisplayItemCatalog.UsesCustomProperties(displayItemsConfig))
				.DistinctUntilChanged()
				.Where(x => x)
				.SubscribeAwait(async (_, ct) => {
					await this.LoadCustomPropertyValuesAsync(ct).ConfigureAwait(false);
				}, AwaitOperation.Sequential, false)
				.AddTo(this.CompositeDisposable);
		}
	}

	/// <summary>検索結果ファイルリスト</summary>
	public ObservableList<IMediaItemModel> Files { get; } = [];

	/// <summary>一括再解析のまとまり完了または閲覧履歴消去の反映後に UI スレッドで発行される通知</summary>
	public Observable<Unit> BatchUpdated {
		get {
			return this._batchUpdated.AsObservable();
		}
	}

	/// <summary>現在の検索ワード（トークン）条件リスト</summary>
	public ObservableList<ISearchCondition> SearchConditions {
		get {
			return this._searchConditionManager.SearchConditions;
		}
	}

	/// <summary>検索条件候補リスト（サジェスト用）</summary>
	public ObservableList<ISearchCondition> SearchConditionCandidates {
		get {
			return this._searchConditionManager.SearchConditionCandidates;
		}
	}

	/// <summary>
	/// 検索欄の入力に一致する候補を、出す順に並べて件数を絞って取得します。
	/// </summary>
	/// <param name="word">検索欄の入力。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>出す候補。入力が空の場合は空。</returns>
	public IReadOnlyList<SearchConditionSuggestion> GetSearchSuggestions(string word, IStringProvider stringProvider) {
		return this._searchConditionManager.GetSuggestions(word, stringProvider);
	}

	/// <summary>
	/// 何も入力していないときに出す、最近使った条件の候補を新しい順に取得します。
	/// </summary>
	/// <param name="appliedConditions">入力先の行に既にある条件。同じ内容のものは候補に出さない。</param>
	/// <returns>出す候補。</returns>
	public IReadOnlyList<SearchConditionSuggestion> GetRecentSearchSuggestions(IEnumerable<ISearchCondition> appliedConditions) {
		return this._searchConditionManager.GetRecentSuggestions(appliedConditions);
	}

	/// <summary>
	/// 検索欄で使った条件を、最近使った条件として記録します。
	/// </summary>
	/// <param name="condition">使った条件。</param>
	public void RecordRecentSearchCondition(ISearchCondition condition) {
		this._searchConditionManager.RecordRecentCondition(condition);
	}

	/// <summary>最後の検索にかかった時間（ミリ秒）</summary>
	public ReactiveProperty<long?> SearchElapsedMilliseconds { get; } = new();

	/// <summary>追加読み込みが可能かどうか</summary>
	public ReactiveProperty<bool> CanLoadMore { get; } = new(false);

	/// <summary>全件数（上限に達した場合のみ取得）</summary>
	public ReactiveProperty<int?> TotalCount { get; } = new();

	/// <summary>現在ロード中のリストに適用されているグルーピング状態スナップショット</summary>
	public ReactiveProperty<LoadedGroupState> LoadedGroupState { get; } = new(new LoadedGroupState(GroupKey.None, DateTime.Today));

	/// <summary>初回検索（追加読み込みは含まない）を実行中かどうか</summary>
	public ReactiveProperty<bool> IsSearching { get; } = new(false);

	/// <summary>
	/// 検索を実行する。Switch により呼び出し元のキャンセルトークンが連携されるため、
	/// 古い検索タスクは自動的にキャンセルされる。
	/// </summary>
	private async ValueTask SearchAsync(CancellationToken token) {
		this.UpdateSearchingCount(+1);
		try {
			await this.LoadInternalAsync(true, token).ConfigureAwait(false);
		} finally {
			this.UpdateSearchingCount(-1);
		}
	}

	/// <summary>実行中の検索数を増減し、<see cref="IsSearching"/> を更新する。</summary>
	private void UpdateSearchingCount(int delta) {
		lock (this._searchingGate) {
			this._activeSearchCount += delta;
			if (!this.IsSearching.IsDisposed) {
				this.IsSearching.Value = this._activeSearchCount > 0;
			}
		}
	}

	/// <summary>
	/// 追加の検索を実行する。
	/// </summary>
	public async ValueTask LoadMoreAsync(CancellationToken token) {
		await this.LoadInternalAsync(false, token).ConfigureAwait(false);
	}

	private async ValueTask LoadInternalAsync(bool isInitial, CancellationToken token) {
		using var _ = await this._asyncLock.LockAsync(token).ConfigureAwait(false);
		if (!isInitial && !this.CanLoadMore.Value) {
			return;
		}
		this.SearchElapsedMilliseconds.Value = null;
		if (isInitial) {
			this.TotalCount.Value = null;
			this.CanLoadMore.Value = false;
			var groupKey = this._groupSelector?.CurrentGroupKey.Value ?? GroupKey.None;
			var referenceDate = this._groupSelector?.RefreshReferenceDate() ?? DateTime.Today;
			var direction = this._groupSelector?.Direction.Value ?? ListSortDirection.Ascending;
			var nextGroupState = new LoadedGroupState(groupKey, referenceDate, direction);
			await this.ClearFilesAsync(nextGroupState).ConfigureAwait(false);
		}
		var session = this._searchDisposables.Disposable as CompositeDisposable ?? new CompositeDisposable();
		if (this._searchDisposables.Disposable != session) {
			this._searchDisposables.Disposable = session;
		}

		var batch = new List<IMediaItemModel>();
		try {
			await Task.Run(async () => {
				var stopwatch = Stopwatch.StartNew();

				var initialLoadCount = this._searchConfig.InitialLoadCount.Value;
				var incrementalLoadCount = this._searchConfig.IncrementalLoadCount.Value;
				var maxLoadCount = this._searchConfig.MaxLoadCount.Value;

				if (isInitial) {
					// 検索のあとに登録されたファイルが並び順の途中から加わらないよう、読み込み対象を検索開始時点の ID までに固定する
					this._snapshotMaxMediaItemId = await this._filesLoader.GetMaxMediaItemIdAsync(token).ConfigureAwait(false);
				}

				var stream = this._filesLoader.GetFilesStreamAsync(this.SearchConditions, this._loadedIds, maxLoadCount, this._snapshotMaxMediaItemId, token);

				var totalLoaded = 0;
				var batchLimit = isInitial ? initialLoadCount : incrementalLoadCount;

				async Task FlushAsync() {
					if (batch.Count > 0) {
						await this._uiDispatcher.RunAsync(() => {
							foreach (var file in batch) {
								this._loadedFilesById[file.Id] = file;
							}
							this.Files.AddRange(batch);
						}).ConfigureAwait(false);
						batch.Clear();
					}
				}

				await foreach (var fileModel in stream.WithCancellation(token)) {
					totalLoaded++;
					this._loadedIds.Add(fileModel.Id);
					batch.Add(fileModel.AddTo(session));

					if (batch.Count >= batchLimit) {
						await FlushAsync().ConfigureAwait(false);
						batchLimit = incrementalLoadCount;
					}
				}

				await FlushAsync().ConfigureAwait(false);

				if (isInitial) {
					if (totalLoaded == maxLoadCount) {
						this.TotalCount.Value = await this._filesLoader.GetTotalCountAsync(this.SearchConditions, this._snapshotMaxMediaItemId, token).ConfigureAwait(false);
					} else {
						this.TotalCount.Value = totalLoaded;
					}
				}

				// 今回の読み込みが上限の件数に達し、読み込み済みの件数が全体件数より少なければ、まだ続きがある
				// （検索後にファイルが削除されると全体件数に届かないため、上限に達しなかったら打ち切る）
				this.CanLoadMore.Value = totalLoaded == maxLoadCount && this.TotalCount.Value > this._loadedIds.Count && (isInitial || totalLoaded > 0);

				stopwatch.Stop();
				this.SearchElapsedMilliseconds.Value = stopwatch.ElapsedMilliseconds;

			}, token).ConfigureAwait(false);
		} catch (OperationCanceledException) when (token.IsCancellationRequested) {
			// 新しい検索によりキャンセルされた場合は何もしない
		} finally {
			// 表示に反映できなかったファイルは読み込み済みから外し、次の追加読み込みで改めて読み込む
			foreach (var file in batch) {
				this._loadedIds.Remove(file.Id);
				file.Dispose();
			}
		}
	}

	/// <summary>
	/// 再解析されたレコードの内容を、現在の検索結果に読み込み済みのモデルへインプレース反映します。
	/// </summary>
	/// <param name="record">更新されたメディアアイテムのデータベースレコード。</param>
	private async Task ApplyReanalyzedRecordAsync(MediaItem record) {
		if (this._mediaItemTypeService is null || this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		await this._uiDispatcher.RunAsync(() => {
			if (this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			if (this._loadedFilesById.TryGetValue(record.MediaItemId, out var target)) {
				this._mediaItemTypeService.UpdateMediaItemModelFromRecord(target, record);
				this._hasReanalyzedInBatch = true;
			}
		}).ConfigureAwait(false);
	}

	/// <summary>
	/// 一括再解析のまとまりの中で読み込み済みモデルを更新していた場合に、<see cref="BatchUpdated"/> を 1 回発行します。
	/// </summary>
	private async Task NotifyReanalysisBatchCompletedAsync() {
		if (!this._hasReanalyzedInBatch || this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		this._hasReanalyzedInBatch = false;
		await this._uiDispatcher.RunAsync(() => {
			if (this.DisposeState == DisposeState.NotDisposed) {
				this._batchUpdated.OnNext(Unit.Default);
			}
		}).ConfigureAwait(false);
	}

	/// <summary>
	/// 作り直されたサムネイルを、現在の検索結果に読み込み済みのモデルへ反映します。
	/// </summary>
	/// <param name="thumbnail">作り直されたサムネイルの情報。</param>
	/// <param name="token">キャンセルトークン。</param>
	private async Task ApplyRegeneratedThumbnailAsync(MediaItemThumbnail thumbnail, CancellationToken token) {
		// 検索の読み込み中は、作り直す前の内容で読み込んだファイルがまだ一覧に加わっていないことがある。
		// サイズが変わると古いサムネイルのファイルは消えるため、取りこぼさないよう読み込みが終わるのを待ってから反映する
		using var _ = await this._asyncLock.LockAsync(token).ConfigureAwait(false);
		if (!this._loadedIds.Contains(thumbnail.MediaItemId)) {
			return;
		}
		await this._uiDispatcher.RunAsync(() => {
			if (this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			if (this._loadedFilesById.TryGetValue(thumbnail.MediaItemId, out var target)) {
				thumbnail.ApplyTo(target);
			}
		}).ConfigureAwait(false);
	}

	/// <summary>
	/// 取り込んだ評価とタグを、現在の検索結果に読み込み済みのモデルへ反映します。
	/// </summary>
	/// <param name="annotations">取り込んだ内容。</param>
	/// <param name="token">キャンセルトークン。</param>
	private async Task ApplyImportedAnnotationsAsync(ImportedAnnotations annotations, CancellationToken token) {
		// 検索の読み込み中は、取り込む前の内容で読み込んだファイルがまだ一覧に加わっていないことがある
		using var _ = await this._asyncLock.LockAsync(token).ConfigureAwait(false);
		await this._uiDispatcher.RunAsync(() => {
			if (this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			var targets = annotations.Rates.Keys
				.Union(annotations.Tags.Keys)
				.Select(this._loadedFilesById.GetValueOrDefault)
				.OfType<IMediaItemModel>()
				.ToArray();
			if (targets.Length == 0) {
				return;
			}
			foreach (var file in targets) {
				// 取り込みのあとに付けた評価は上書きしない
				if (RateDisplayUtility.IsUnrated(file.Rate) && annotations.Rates.TryGetValue(file.Id, out var rate)) {
					file.Rate = rate;
				}
				if (annotations.Tags.TryGetValue(file.Id, out var tags)) {
					file.Tags.AddRange(tags.Where(tag => !file.Tags.Any(x => x.TagId == tag.TagId)).ToArray());
				}
				file.NotifyChanged();
			}
			this._batchUpdated.OnNext(Unit.Default);
		}).ConfigureAwait(false);
	}

	/// <summary>
	/// 変わったカスタムプロパティの値を、値を読み込んでいるモデルに反映します。
	/// </summary>
	/// <param name="values">変わったファイルの ID と、新しい値すべて。</param>
	/// <param name="token">キャンセルトークン。</param>
	private async Task ApplyCustomPropertyValuesAsync(IReadOnlyDictionary<long, CustomPropertyValueSet> values, CancellationToken token) {
		// 検索の読み込み中は、変わる前の値で読み込んだファイルがまだ一覧に加わっていないことがある
		using var _ = await this._asyncLock.LockAsync(token).ConfigureAwait(false);
		await this.UpdateCustomPropertyValuesAsync(values, x => x.CustomPropertyValues is not null).ConfigureAwait(false);
	}

	/// <summary>
	/// カスタムプロパティの値をまだ読み込んでいないモデルの値を読み込みます。
	/// </summary>
	/// <param name="token">キャンセルトークン。</param>
	private async Task LoadCustomPropertyValuesAsync(CancellationToken token) {
		using var _ = await this._asyncLock.LockAsync(token).ConfigureAwait(false);
		if (this._customPropertyValues is not { } customPropertyValues || this._loadedIds.Count == 0) {
			return;
		}
		var values = await customPropertyValues.ReadAsync([.. this._loadedIds], token).ConfigureAwait(false);
		await this.UpdateCustomPropertyValuesAsync(values, x => x.CustomPropertyValues is null).ConfigureAwait(false);
	}

	/// <summary>
	/// 読み込み済みモデルのカスタムプロパティの値を書き換えて、変更を通知します。
	/// </summary>
	/// <param name="values">ファイルの ID と値。</param>
	/// <param name="predicate">書き換えるモデルの条件。</param>
	private Task UpdateCustomPropertyValuesAsync(IReadOnlyDictionary<long, CustomPropertyValueSet> values, Func<IMediaItemModel, bool> predicate) {
		return this._uiDispatcher.RunAsync(() => {
			if (this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			foreach (var (id, value) in values) {
				if (this._loadedFilesById.TryGetValue(id, out var file) && predicate(file)) {
					file.CustomPropertyValues = value;
					file.NotifyChanged();
				}
			}
		});
	}

	/// <summary>
	/// 読み込み済みモデルの最終閲覧日時を空にします。消去のあとに開いたファイルの日時も空になりますが、次の検索で正しい値になります。
	/// </summary>
	/// <param name="token">キャンセルトークン。</param>
	private async Task ClearLastViewedTimesAsync(CancellationToken token) {
		// 検索の読み込み中は、消去する前の内容で読み込んだファイルがまだ一覧に加わっていないことがある
		using var _ = await this._asyncLock.LockAsync(token).ConfigureAwait(false);
		await this._uiDispatcher.RunAsync(() => {
			if (this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			var targets = this.Files.Where(x => x.LastViewedTime is not null).ToArray();
			if (targets.Length == 0) {
				return;
			}
			foreach (var file in targets) {
				file.LastViewedTime = null;
				file.NotifyChanged();
			}
			this._batchUpdated.OnNext(Unit.Default);
		}).ConfigureAwait(false);
	}

	/// <summary>
	/// 中身がクラウドにしかないかどうかの変化を、現在の検索結果に読み込み済みのモデルへ反映します。
	/// </summary>
	/// <param name="states">変わったファイルの ID と、クラウドにしかないかどうか。</param>
	/// <param name="token">キャンセルトークン。</param>
	private async Task ApplyCloudOnlyStatesAsync(IReadOnlyDictionary<long, bool> states, CancellationToken token) {
		// 検索の読み込み中は、変わる前の状態で読み込んだファイルがまだ一覧に加わっていないことがある
		using var _ = await this._asyncLock.LockAsync(token).ConfigureAwait(false);
		await this._uiDispatcher.RunAsync(() => {
			if (this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			var isUpdated = false;
			foreach (var (id, isCloudOnly) in states) {
				if (this._loadedFilesById.TryGetValue(id, out var file) && file.IsCloudOnly != isCloudOnly) {
					file.IsCloudOnly = isCloudOnly;
					file.NotifyChanged();
					isUpdated = true;
				}
			}
			if (isUpdated) {
				this._batchUpdated.OnNext(Unit.Default);
			}
		}).ConfigureAwait(false);
	}

	/// <summary>ファイルリストをクリアし、セッションのリソースを破棄してグルーピング状態を更新する。</summary>
	private async Task ClearFilesAsync(LoadedGroupState nextGroupState) {
		this._searchDisposables.Disposable = new CompositeDisposable();
		this._loadedIds.Clear();
		this._snapshotMaxMediaItemId = null;
		await this._uiDispatcher.RunAsync(() => {
			this._loadedFilesById.Clear();
			this.Files.Clear();
			this.LoadedGroupState.Value = nextGroupState;
		}).ConfigureAwait(false);
	}
}