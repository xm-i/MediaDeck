using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Core.Primitives;
using MediaDeck.Core.Stores.State;

namespace MediaDeck.Core.Models.Repositories;

/// <summary>
/// アルバムの階層構造および検索候補への反映を管理するリポジトリ。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class AlbumRepository : RepositoryBase {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ISearchConditionNotificationDispatcher _searchConditionNotificationDispatcher;
	private readonly TabStateModel _tabState;
	private readonly TreeExpansionTracker _expansionTracker;
	private readonly IUiDispatcher _uiDispatcher;
	private readonly IDatabaseWriteCoordinator _databaseWriteCoordinator;
	private readonly IStateStore _stateStore;
	private readonly ISearchConditionSerializer _searchConditionSerializer;
	private readonly AlbumRenameGate _renameGate;
	private readonly AsyncLock _asyncLock = new();
	private ValueCountPair<string>[] _currentAlbumStatusList = [];
	private string[] _currentSmartAlbumPaths = [];

	/// <summary>
	/// <see cref="AlbumRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリ。</param>
	/// <param name="searchConditionNotificationDispatcher">検索条件通知ディスパッチャ。</param>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="uiDispatcher">UI スレッドディスパッチャー。</param>
	/// <param name="databaseWriteCoordinator">データベース書き込み直列化サービス。</param>
	/// <param name="stateStore">全タブの状態を保持する状態ストア。</param>
	/// <param name="searchConditionSerializer">スマートアルバムの検索条件の保存・復元に使うサービス。</param>
	/// <param name="renameGate">リネームの途中の状態をツリーに反映しないための関所。</param>
	public AlbumRepository(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		ISearchConditionNotificationDispatcher searchConditionNotificationDispatcher,
		TabStateModel tabState,
		IUiDispatcher uiDispatcher,
		IDatabaseWriteCoordinator databaseWriteCoordinator,
		IStateStore stateStore,
		ISearchConditionSerializer searchConditionSerializer,
		AlbumRenameGate renameGate) {
		this._dbFactory = dbFactory;
		this._renameGate = renameGate;
		this._searchConditionSerializer = searchConditionSerializer;
		this._stateStore = stateStore;
		this._databaseWriteCoordinator = databaseWriteCoordinator;
		this._searchConditionNotificationDispatcher = searchConditionNotificationDispatcher;
		this._tabState = tabState;
		this._expansionTracker = new TreeExpansionTracker(tabState.ExpandedAlbumPaths, StringComparer.OrdinalIgnoreCase);
		this._uiDispatcher = uiDispatcher;
		this.RootAlbum = new ReactiveProperty<AlbumObject>().AddTo(this.CompositeDisposable);
		FileNotifications
			.FileRegistered
			.ThrottleLast(TimeSpan.FromSeconds(10))
			.SubscribeAwait(async (_, ct) => {
				try {
					await this.Load(ct).ConfigureAwait(false);
				} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
				}
			}, AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);
		// 登録を削除したファイルはアルバムからも外れるため、件数を読み直す
		FileNotifications
			.FilesChanged
			.ThrottleLast(TimeSpan.FromMilliseconds(500))
			.SubscribeAwait(async (_, ct) => {
				try {
					await this.Load(ct).ConfigureAwait(false);
				} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
				}
			}, AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);
		AlbumNotifications
			.AlbumUpdated
			.Where(sender => !ReferenceEquals(sender, this))
			.SubscribeAwait(async (_, ct) => {
				try {
					await this.Load(ct).ConfigureAwait(false);
				} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
				}
			}, AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);
		AlbumNotifications
			.AlbumPathChanged
			.Subscribe(this.ApplyAlbumPathChangeToSearchConditions)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ルートアルバムを取得します。
	/// </summary>
	public ReactiveProperty<AlbumObject> RootAlbum {
		get;
	}

	/// <summary>
	/// データベースからアルバム階層をバックグラウンドで読み込み、UI スレッド上でツリーを反映します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>読み込み処理を表すタスク。</returns>
	public override async Task Load(CancellationToken cancellationToken = default) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		cancellationToken.ThrowIfCancellationRequested();

		using var _ = await this._asyncLock.LockAsync(cancellationToken).ConfigureAwait(false);
		long renameVersion;
		do {
			renameVersion = await this._renameGate.WaitForIdleAsync(cancellationToken).ConfigureAwait(false);
		} while (!await this.TryLoadAsync(renameVersion, cancellationToken).ConfigureAwait(false));
	}

	/// <summary>
	/// アルバム階層を 1 回読み込み、UI スレッド上でツリーを反映します。<see cref="_asyncLock"/> を取得した状態で呼び出します。
	/// </summary>
	/// <param name="renameVersion">読み込みを始める時点の <see cref="AlbumRenameGate"/> の版。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>読み込んでいる間にリネームが始まり、反映しなかった場合は <c>false</c>。それ以外は <c>true</c>。</returns>
	private async Task<bool> TryLoadAsync(long renameVersion, CancellationToken cancellationToken) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return true;
		}
		cancellationToken.ThrowIfCancellationRequested();

		var loadResult = await Task.Run(async () => {
			await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

			// 全アルバムと、それぞれの直接登録メディア件数（スマートアルバムはファイルを登録しないので 0 件）
			var albums = await db.Albums
				.Select(a => new { a.Path, Count = a.MediaItemAlbums.Count(), IsSmart = a.SmartSearchConditionJson != null })
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false);

			var list = albums
				.Select(x => new ValueCountPair<string>(x.Path, x.Count))
				.OrderBy(x => x.Value)
				.ToList();
			var smartPaths = albums
				.Where(x => x.IsSmart)
				.Select(x => x.Path)
				.Order(StringComparer.Ordinal)
				.ToArray();

			var statusArray = list.ToArray();
			if (statusArray.SequenceEqual(this._currentAlbumStatusList) && smartPaths.SequenceEqual(this._currentSmartAlbumPaths)) {
				return new AlbumLoadResult(false, statusArray, smartPaths, null);
			}

			var rootAlbum = BuildAlbumTree(list, cancellationToken);
			rootAlbum.MarkSmartAlbums(smartPaths.ToHashSet(StringComparer.Ordinal));
			return new AlbumLoadResult(true, statusArray, smartPaths, rootAlbum);
		}, cancellationToken).ConfigureAwait(false);

		if (!loadResult.Changed) {
			if (this.RootAlbum.Value != null) {
				return true;
			}
			if (this.DisposeState != DisposeState.NotDisposed) {
				return true;
			}
			cancellationToken.ThrowIfCancellationRequested();

			var emptyRoot = new AlbumObject(null, "", []);
			await this._uiDispatcher.RunAsync(() => {
				if (this.DisposeState != DisposeState.NotDisposed || cancellationToken.IsCancellationRequested) {
					return;
				}
				this.RootAlbum.Value ??= emptyRoot;
			}).ConfigureAwait(false);
			cancellationToken.ThrowIfCancellationRequested();
			return true;
		}

		if (this.DisposeState != DisposeState.NotDisposed) {
			return true;
		}
		cancellationToken.ThrowIfCancellationRequested();

		var newRoot = loadResult.RootAlbum!;
		var isStale = false;
		await this._uiDispatcher.RunAsync(() => {
			if (this.DisposeState != DisposeState.NotDisposed || cancellationToken.IsCancellationRequested) {
				return;
			}
			if (!this._renameGate.IsCurrent(renameVersion)) {
				// リネームの前と後の状態が混ざると、名前を変えたアルバムの展開状態が失われるため、反映せずに読み直す
				isStale = true;
				return;
			}
			this._currentAlbumStatusList = loadResult.StatusList;
			this._currentSmartAlbumPaths = loadResult.SmartAlbumPaths;
			var currentRoot = this.RootAlbum.Value;
			if (currentRoot is not { ChildAlbums.Count: > 0 }) {
				// 初回表示では、タブ状態に保存された展開状態と、検索条件のアルバムまでの展開を反映する
				this._expansionTracker.Apply(newRoot);
				this.Restore(newRoot);
				this._expansionTracker.Track(newRoot);
				this.RootAlbum.Value = newRoot;
				return;
			}
			// 2 回目以降はツリーを差し替えず差分で反映する。差し替えると TreeView が作り直され、開いていたアルバムが閉じてしまうため
			currentRoot.MergeFrom(newRoot);
			this._expansionTracker.Apply(currentRoot);
			this._expansionTracker.Track(currentRoot);
			// 同じインスタンスのままでは通知されないため、件数の変化などを購読側へ明示的に知らせる
			this.RootAlbum.ForceNotify();
		}).ConfigureAwait(false);
		cancellationToken.ThrowIfCancellationRequested();
		return !isStale;
	}

	/// <summary>
	/// 集計済みのアルバム一覧から中間分岐ノードを補完してルートアルバムを構築します。
	/// </summary>
	/// <param name="list">アルバムパスと登録件数のペア一覧。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>構築されたルートアルバムオブジェクト。</returns>
	private static AlbumObject BuildAlbumTree(List<ValueCountPair<string>> list, CancellationToken cancellationToken) {
		var all = list.Select(x => (x.Value, x.Count, Split: x.Value.Split(AlbumObject.Separator))).ToArray();
		var maxPathDepth = all.Length == 0 ? 0 : all.Max(x => x.Split.Length);

		// ルート
		list.Add(new("", list.Sum(x => x.Count)));

		// 中間ノード補完
		for (var depth = 1; depth <= maxPathDepth; depth++) {
			cancellationToken.ThrowIfCancellationRequested();

			var target = all.Where(x => x.Split.Length > depth).ToArray();
			list.AddRange(target
				.Select(x => (
					item: x,
					joined: string.Join(AlbumObject.Separator, x.Split[0..depth]),
					joinedPlus: string.Join(AlbumObject.Separator, x.Split[0..(depth + 1)])))
				.Where(x => !all.Any(y => y.Value == x.joined))
				.GroupBy(x => x.joined)
				.Where(x => x.DistinctBy(x => x.joinedPlus).Count() >= 2)
				.Select(x => new ValueCountPair<string>(x.Key, 0)));
		}

		return new AlbumObject(null, "", [.. list.OrderBy(x => x.Value)]);
	}

	/// <summary>
	/// ルートを除くすべてのアルバムを、親から順に取得します。
	/// </summary>
	/// <returns>アルバムの列挙子。未ロードの場合は空の列挙子を返します。</returns>
	public IEnumerable<AlbumObject> GetAllAlbums() {
		return this.RootAlbum.Value is { } root ? GetDescendants(root) : [];

		static IEnumerable<AlbumObject> GetDescendants(AlbumObject album) {
			return album.ChildAlbums.SelectMany(x => GetDescendants(x).Prepend(x));
		}
	}

	/// <summary>
	/// 選択されたアルバムを検索条件として設定します。
	/// </summary>
	/// <param name="albumObject">対象アルバム。</param>
	/// <param name="includeSubAlbums">サブアルバムを含めるかどうか。</param>
	/// <param name="target">適用先の行指定（省略時は先頭行）。</param>
	public void SetRepositoryCandidate(AlbumObject albumObject, bool includeSubAlbums, SearchConditionRowTarget? target = null) {
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(x => {
			SearchConditionRows.ApplyToTarget(
				x,
				target ?? SearchConditionRowTarget.FirstRow,
				c => c is IRepositorySearchCondition,
				() => new AlbumSearchCondition { AlbumPath = albumObject.AlbumPath, IncludeSubAlbums = includeSubAlbums });
		});
	}

	/// <summary>
	/// 指定されたアルバムに対応する検索条件の「サブアルバムを含む」設定を更新します。
	/// </summary>
	/// <param name="albumObject">対象アルバム。</param>
	/// <param name="includeSubAlbums">サブアルバムを含めるかどうか。</param>
	/// <param name="fallbackToFirstRowIfSingleRow">一致するアルバム条件が無い場合、1 行だけのときに先頭行を置き換えるかどうか。</param>
	public void UpdateIncludeSubAlbums(AlbumObject albumObject, bool includeSubAlbums, bool fallbackToFirstRowIfSingleRow) {
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(conditions =>
			ApplyIncludeSubAlbums(conditions, albumObject.AlbumPath, includeSubAlbums, fallbackToFirstRowIfSingleRow));
	}

	/// <summary>
	/// 検索条件一覧内の指定アルバム条件の <see cref="AlbumSearchCondition.IncludeSubAlbums"/> を更新します。
	/// </summary>
	/// <param name="conditions">検索条件一覧。</param>
	/// <param name="albumPath">対象のアルバムパス。</param>
	/// <param name="includeSubAlbums">サブアルバムを含めるかどうか。</param>
	/// <param name="fallbackToFirstRowIfSingleRow">一致する条件が無い場合、1 行だけのときに先頭行を置き換えるかどうか。</param>
	/// <returns>条件を変更した場合は <c>true</c>。</returns>
	public static bool ApplyIncludeSubAlbums(IList<ISearchCondition> conditions, string albumPath, bool includeSubAlbums, bool fallbackToFirstRowIfSingleRow) {
		var found = false;
		var changed = false;
		for (var i = 0; i < conditions.Count; i++) {
			if (conditions[i] is AlbumSearchCondition album && string.Equals(album.AlbumPath, albumPath, StringComparison.Ordinal)) {
				found = true;
				if (album.IncludeSubAlbums != includeSubAlbums) {
					conditions[i] = new AlbumSearchCondition {
						AlbumPath = album.AlbumPath,
						IncludeSubAlbums = includeSubAlbums,
					};
					changed = true;
				}
			}
		}
		if (found) {
			return changed;
		}
		if (fallbackToFirstRowIfSingleRow && SearchConditionRows.GetRowCount(conditions) == 1) {
			SearchConditionRows.ReplaceInRow(
				conditions,
				0,
				c => c is IRepositorySearchCondition,
				new AlbumSearchCondition { AlbumPath = albumPath, IncludeSubAlbums = includeSubAlbums });
			return true;
		}
		return false;
	}

	/// <summary>
	/// 指定 Path のアルバムを取得。存在しない場合は新規作成。
	/// </summary>
	/// <param name="path">アルバムパス。</param>
	/// <returns>取得または作成された <see cref="Album"/>。</returns>
	public async Task<Album> GetOrCreateAsync(string path) {
		path = NormalizePath(path);
		var (album, created) = await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			var existing = await db.Albums.FirstOrDefaultAsync(a => a.Path == path, ct);
			if (existing != null) {
				return (existing, false);
			}
			var newAlbum = new Album { Path = path };
			db.Albums.Add(newAlbum);
			await db.SaveChangesAsync(ct);
			return (newAlbum, true);
		});
		if (!created) {
			return album;
		}
		await this.Load();
		AlbumNotifications.AlbumUpdated.OnNext(this);
		return album;
	}

	/// <summary>
	/// 指定 Path の単アルバムを削除します。配下にサブアルバムが存在する場合は削除しません。
	/// </summary>
	/// <param name="path">削除するアルバムのパス。</param>
	/// <returns>削除できた場合は <c>true</c>、対象が存在しないか子アルバムがあるため削除できなかった場合は <c>false</c>。</returns>
	public async Task<bool> DeleteAlbumAsync(string path) {
		path = NormalizePath(path);
		var prefix = $"{path}{AlbumObject.Separator}";
		var deleted = await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);

			if (await db.Albums.AnyAsync(a => a.Path.StartsWith(prefix), ct)) {
				return false;
			}

			var album = await db.Albums
				.Include(a => a.MediaItemAlbums)
				.FirstOrDefaultAsync(a => a.Path == path, ct);
			if (album == null) {
				return false;
			}

			db.Albums.Remove(album);
			await db.SaveChangesAsync(ct);
			return true;
		});

		await this.Load();
		if (deleted) {
			await this.PublishAlbumPathChangeAsync(new AlbumPathChange(path, null));
			AlbumNotifications.AlbumUpdated.OnNext(this);
		}
		return deleted;
	}

	/// <summary>
	/// 指定 Path のアルバム（配下のサブアルバムを含む）を新しい Path にリネームします。
	/// このアルバムを検索条件に使っているスマートアルバムの条件も、新しい Path に書き換えます。
	/// </summary>
	/// <param name="oldPath">変更前のアルバムパス。</param>
	/// <param name="newPath">変更後のアルバムパス。</param>
	/// <returns>リネーム処理の結果。</returns>
	public async Task<AlbumRenameResult> RenameAlbumAsync(string oldPath, string newPath) {
		oldPath = NormalizePath(oldPath);
		newPath = NormalizePath(newPath);

		if (string.Equals(oldPath, newPath, StringComparison.Ordinal)) {
			return AlbumRenameResult.Success;
		}

		var oldPrefix = $"{oldPath}{AlbumObject.Separator}";
		if (newPath.StartsWith(oldPrefix, StringComparison.OrdinalIgnoreCase)) {
			return AlbumRenameResult.InvalidDestinationUnderSource;
		}

		AlbumRenameResult result;
		// 別のタブの操作などでツリーが読み直され、DB と展開状態のパスの片方だけが新しい状態で反映されるのを防ぐ
		using (this._renameGate.BeginRename()) {
			result = await this._databaseWriteCoordinator.ExecuteAsync(
				ct => this.RenameAlbumCoreAsync(oldPath, newPath, oldPrefix, ct));

			if (result == AlbumRenameResult.Success) {
				// 再読み込みで旧パスの展開状態が取り除かれる前に、新しいパスへ書き換えておく
				await this.ApplyAlbumPathChangeToExpandedPathsAsync(oldPath, newPath);
			}
		}
		// 見つからなかった場合も、他画面での変更を反映するため再読み込みする（重複などの検証エラー時は再読み込みしない）
		if (result is AlbumRenameResult.Success or AlbumRenameResult.NotFound) {
			await this.Load();
		}
		if (result == AlbumRenameResult.Success) {
			await this.PublishAlbumPathChangeAsync(new AlbumPathChange(oldPath, newPath));
			AlbumNotifications.AlbumUpdated.OnNext(this);
		}
		return result;
	}

	/// <summary>
	/// アルバムのリネームを検証して DB に保存します。書き込みロック内で呼び出します。
	/// </summary>
	/// <param name="oldPath">正規化済みの変更前アルバムパス。</param>
	/// <param name="newPath">正規化済みの変更後アルバムパス。</param>
	/// <param name="oldPrefix">変更前アルバムのサブアルバムを判定するためのプレフィックス。</param>
	/// <param name="ct">キャンセルトークン。</param>
	/// <returns>リネーム処理の結果。</returns>
	private async Task<AlbumRenameResult> RenameAlbumCoreAsync(string oldPath, string newPath, string oldPrefix, CancellationToken ct) {
		await using var db = await this._dbFactory.CreateDbContextAsync(ct);
		var allAlbums = await db.Albums.ToListAsync(ct);

		var targets = allAlbums
			.Where(a => string.Equals(a.Path, oldPath, StringComparison.OrdinalIgnoreCase)
				|| a.Path.StartsWith(oldPrefix, StringComparison.OrdinalIgnoreCase))
			.ToList();

		if (targets.Count == 0) {
			return AlbumRenameResult.NotFound;
		}

		var targetSet = targets.ToHashSet();
		var otherPaths = allAlbums
			.Where(a => !targetSet.Contains(a))
			.Select(a => a.Path)
			.ToHashSet(StringComparer.OrdinalIgnoreCase);

		var newPrefix = $"{newPath}{AlbumObject.Separator}";
		if (!string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase)) {
			if (otherPaths.Contains(newPath)) {
				return AlbumRenameResult.DuplicatePath;
			}

			var newDirectChildrenCount = otherPaths
				.Where(p => p.StartsWith(newPrefix, StringComparison.OrdinalIgnoreCase))
				.Select(p => {
					var rest = p[newPrefix.Length..];
					var slashIndex = rest.IndexOf(AlbumObject.Separator);
					return slashIndex >= 0 ? rest[..slashIndex] : rest;
				})
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.Count();
			if (newDirectChildrenCount >= 2) {
				return AlbumRenameResult.DuplicatePath;
			}
		}

		var updates = new List<(Album Album, string UpdatedPath)>(targets.Count);
		var updatedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var album in targets) {
			var updatedPath = string.Equals(album.Path, oldPath, StringComparison.OrdinalIgnoreCase)
				? newPath
				: $"{newPath}{album.Path[oldPath.Length..]}";
			// 大文字と小文字だけが違うアルバム同士は、変更すると同じパスになることがある
			if (otherPaths.Contains(updatedPath) || !updatedPaths.Add(updatedPath)) {
				return AlbumRenameResult.DuplicatePath;
			}
			updates.Add((album, updatedPath));
		}

		foreach (var (album, updatedPath) in updates) {
			album.Path = updatedPath;
		}
		this.RewriteSmartAlbumConditions(allAlbums, oldPath, newPath);

		await db.SaveChangesAsync(ct);
		return AlbumRenameResult.Success;
	}

	/// <summary>
	/// アルバムのリネームを、スマートアルバムに保存した検索条件にも反映します。
	/// 変更前のパスが残ると、そのスマートアルバムが 0 件になるため。
	/// </summary>
	/// <param name="albums">すべてのアルバム。</param>
	/// <param name="oldPath">変更前のアルバムパス。</param>
	/// <param name="newPath">変更後のアルバムパス。</param>
	private void RewriteSmartAlbumConditions(IEnumerable<Album> albums, string oldPath, string newPath) {
		foreach (var album in albums) {
			if (album.SmartSearchConditionJson == null) {
				continue;
			}
			var conditions = this._searchConditionSerializer.Deserialize(album.SmartSearchConditionJson).ToList();
			// 読めなかった条件や関係のない条件は、保存されている内容のまま残す
			if (AlbumSearchCondition.ApplyAlbumPathChange(conditions, oldPath, newPath)) {
				album.SmartSearchConditionJson = this._searchConditionSerializer.Serialize(conditions);
			}
		}
	}

	/// <summary>
	/// 指定したメディアアイテム群を、指定 Path のアルバムへ追加する。
	/// アルバムが存在しなければ新規作成する。
	/// </summary>
	/// <param name="albumPath">アルバムパス。</param>
	/// <param name="mediaItemIds">追加するメディアアイテム ID 一覧。</param>
	public async Task AddItemsAsync(string albumPath, IEnumerable<long> mediaItemIds) {
		var path = NormalizePath(albumPath);
		var ids = mediaItemIds.Distinct().ToArray();
		await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			// ファイルの追加に失敗したとき、空のアルバムだけが残らないようにする
			await using var transaction = await db.Database.BeginTransactionAsync(ct);
			var album = await db.Albums.FirstOrDefaultAsync(a => a.Path == path, ct);
			if (album == null) {
				album = new Album { Path = path };
				db.Albums.Add(album);
				await db.SaveChangesAsync(ct);
			}
			if (album.SmartSearchConditionJson != null) {
				// スマートアルバムには検索条件で集まるので、ファイルを直接は登録しない
				return;
			}
			album.LastAccessedTime = DateTime.UtcNow;

			var existingIds = new HashSet<long>();
			var registeredIds = new HashSet<long>();
			foreach (var chunk in ids.Chunk(DatabaseQueryLimits.IdChunkSize)) {
				registeredIds.UnionWith(await db.MediaItems
					.Where(x => chunk.Contains(x.MediaItemId))
					.Select(x => x.MediaItemId)
					.ToListAsync(ct));
				existingIds.UnionWith(await db.MediaItemAlbums
					.Where(mia => mia.AlbumId == album.AlbumId && chunk.Contains(mia.MediaItemId))
					.Select(mia => mia.MediaItemId)
					.ToListAsync(ct));
			}

			if (registeredIds.Count > 0) {
				// 選択に登録を削除済みのファイルが混ざっていても、残りは追加する。
				// 1 件も残っていない場合は、追加できなかったことが分かるよう外部キーの違反で失敗させる
				ids = [.. ids.Where(registeredIds.Contains)];
			}
			foreach (var id in ids.Except(existingIds)) {
				db.MediaItemAlbums.Add(new MediaItemAlbum {
					AlbumId = album.AlbumId,
					MediaItemId = id,
				});
			}
			await db.SaveChangesAsync(ct);
			await transaction.CommitAsync(ct);
		});
		await this.Load();
		AlbumNotifications.AlbumUpdated.OnNext(this);
	}

	/// <summary>
	/// 検索条件を保存したスマートアルバムを作成します。
	/// </summary>
	/// <param name="path">アルバムパス。</param>
	/// <param name="conditions">保存する検索条件。</param>
	/// <returns>作成できた場合は <c>true</c>、同じパスのアルバムが既にある場合は <c>false</c>。</returns>
	public async Task<bool> CreateSmartAlbumAsync(string path, IEnumerable<ISearchCondition> conditions) {
		path = NormalizePath(path);
		var json = this._searchConditionSerializer.Serialize(conditions);
		var created = await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			if (await db.Albums.AnyAsync(a => a.Path == path, ct)) {
				return false;
			}
			db.Albums.Add(new Album { Path = path, SmartSearchConditionJson = json });
			await db.SaveChangesAsync(ct);
			return true;
		});
		if (created) {
			await this.Load();
			AlbumNotifications.AlbumUpdated.OnNext(this);
		}
		return created;
	}

	/// <summary>
	/// スマートアルバムの検索条件を置き換えます。
	/// </summary>
	/// <param name="path">スマートアルバムのパス。</param>
	/// <param name="conditions">新しい検索条件。</param>
	/// <returns>置き換えた場合は <c>true</c>、スマートアルバムが見つからない場合は <c>false</c>。</returns>
	public async Task<bool> UpdateSmartAlbumConditionsAsync(string path, IEnumerable<ISearchCondition> conditions) {
		path = NormalizePath(path);
		var json = this._searchConditionSerializer.Serialize(conditions);
		return await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			var album = await db.Albums.FirstOrDefaultAsync(a => a.Path == path && a.SmartSearchConditionJson != null, ct);
			if (album == null) {
				return false;
			}
			album.SmartSearchConditionJson = json;
			await db.SaveChangesAsync(ct);
			return true;
		});
	}

	/// <summary>
	/// スマートアルバムに保存した検索条件を取得します。
	/// </summary>
	/// <param name="path">スマートアルバムのパス。</param>
	/// <returns>検索条件。スマートアルバムが見つからない場合は <c>null</c>。</returns>
	public async Task<IReadOnlyList<ISearchCondition>?> GetSmartAlbumConditionsAsync(string path) {
		path = NormalizePath(path);
		var json = await this._databaseWriteCoordinator.ExecuteAsync(async ct => {
			await using var db = await this._dbFactory.CreateDbContextAsync(ct);
			var album = await db.Albums.FirstOrDefaultAsync(a => a.Path == path && a.SmartSearchConditionJson != null, ct);
			if (album == null) {
				return null;
			}
			album.LastAccessedTime = DateTime.UtcNow;
			await db.SaveChangesAsync(ct);
			return album.SmartSearchConditionJson;
		});
		return json == null ? null : this._searchConditionSerializer.Deserialize(json);
	}

	/// <summary>
	/// スマートアルバムを開きます。このタブの検索条件を、保存した検索条件に置き換えて検索します。
	/// </summary>
	/// <param name="path">スマートアルバムのパス。</param>
	/// <returns>開けた場合は <c>true</c>。</returns>
	public async Task<bool> OpenSmartAlbumAsync(string path) {
		var conditions = await this.GetSmartAlbumConditionsAsync(path);
		if (conditions == null) {
			return false;
		}
		await this._uiDispatcher.RunAsync(() => {
			this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(list => {
				list.Clear();
				list.AddRange(conditions);
			});
		});
		return true;
	}

	/// <summary>
	/// 全アルバムを最近使用順で取得。
	/// </summary>
	public async Task<IReadOnlyList<Album>> GetRecentAlbumsAsync(int max = 20) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.Albums
			.AsNoTracking()
			.Where(a => a.SmartSearchConditionJson == null)
			.OrderByDescending(a => a.LastAccessedTime)
			.Take(max)
			.ToListAsync();
	}

	/// <summary>
	/// アルバムパスを正規化します（前後の空白・区切り文字を除去し、バックスラッシュを区切り文字へ統一します）。
	/// </summary>
	/// <param name="path">正規化対象のアルバムパス。</param>
	/// <returns>正規化されたアルバムパス。</returns>
	/// <exception cref="ArgumentException">正規化後のパスが空の場合にスローされます。</exception>
	public static string NormalizePath(string path) {
		path = (path ?? "").Trim().Replace('\\', AlbumObject.Separator);
		path = path.Trim(AlbumObject.Separator);
		if (string.IsNullOrEmpty(path)) {
			throw new ArgumentException("Album path must not be empty.");
		}
		return path;
	}

	/// <summary>
	/// アルバムのパス変更を UI スレッドで通知し、開いていないタブを含む全タブの検索条件に反映します。
	/// 変更前のパスのまま検索条件が残ると、該当ファイルが 0 件になったり、存在しないアルバムが条件に表示され続けたりするため。
	/// </summary>
	/// <param name="change">アルバムパスの変更内容。</param>
	private Task PublishAlbumPathChangeAsync(AlbumPathChange change) {
		return this._uiDispatcher.RunAsync(() => {
			// 読み込み済みのタブは、各タブの AlbumRepository が検索条件を書き換えて再検索する
			AlbumNotifications.AlbumPathChanged.OnNext(change);
			// まだ読み込まれていないタブは、保存されているタブ状態を直接書き換える（読み込み済みのタブは書き換え済みのため変化しない）
			foreach (var tab in this._stateStore.RootState.Tabs) {
				AlbumSearchCondition.ApplyAlbumPathChange(tab.SearchState.SearchCondition, change.OldPath, change.NewPath);
			}
		});
	}

	/// <summary>
	/// アルバムのパス変更を、開いていないタブを含む全タブの展開状態に UI スレッドで反映します。
	/// </summary>
	/// <param name="oldPath">変更前のアルバムパス。</param>
	/// <param name="newPath">変更後のアルバムパス。</param>
	private Task ApplyAlbumPathChangeToExpandedPathsAsync(string oldPath, string newPath) {
		return this._uiDispatcher.RunAsync(() => {
			foreach (var tab in this._stateStore.RootState.Tabs.Append(this._tabState).Distinct()) {
				TreeExpansionTracker.ApplyPathChange(tab.ExpandedAlbumPaths, oldPath, newPath, AlbumObject.Separator, StringComparison.OrdinalIgnoreCase);
			}
		});
	}

	/// <summary>
	/// このタブの検索条件が変更されたアルバムを指している場合に、検索条件を書き換えて再検索を依頼します。
	/// </summary>
	/// <param name="change">アルバムパスの変更内容。</param>
	private void ApplyAlbumPathChangeToSearchConditions(AlbumPathChange change) {
		if (!this._tabState.SearchState.SearchCondition.OfType<AlbumSearchCondition>().Any(x => x.IsSelfOrDescendantOf(change.OldPath))) {
			return;
		}
		this._searchConditionNotificationDispatcher.RewriteRequest.OnNext(x => AlbumSearchCondition.ApplyAlbumPathChange(x, change.OldPath, change.NewPath));
	}

	/// <summary>
	/// タブ状態に保存されたアルバム検索条件に従ってツリーの展開状態を復元します。
	/// </summary>
	/// <param name="rootAlbum">展開状態を復元するルートアルバム。</param>
	private void Restore(AlbumObject rootAlbum) {
		var condition = this._tabState.SearchState.SearchCondition.OfType<AlbumSearchCondition>().FirstOrDefault();
		if (condition == null) {
			return;
		}
		var parent = rootAlbum;
		while (true) {
			var previousParent = parent;
			foreach (var child in parent.ChildAlbums) {
				if (condition.IsSelfOrDescendantOf(child.AlbumPath)) {
					child.IsExpanded = true;
					parent = child;
					break;
				}
			}
			if (previousParent == parent) {
				break;
			}
		}
	}

	/// <summary>
	/// バックグラウンド読み込み処理の結果を保持します。
	/// </summary>
	/// <param name="Changed">前回状態から変更があったかどうか。</param>
	/// <param name="StatusList">最新のアルバム状態一覧。</param>
	/// <param name="SmartAlbumPaths">スマートアルバムのパス一覧。</param>
	/// <param name="RootAlbum">構築されたルートアルバム（変更なし時は <c>null</c>）。</param>
	private readonly record struct AlbumLoadResult(bool Changed, ValueCountPair<string>[] StatusList, string[] SmartAlbumPaths, AlbumObject? RootAlbum);
}