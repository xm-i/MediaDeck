using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Core.Primitives;
using MediaDeck.Core.Services.FileChangeMonitor;

namespace MediaDeck.Core.Models.Repositories;

/// <summary>
/// フォルダの階層構造および検索候補への反映を管理するリポジトリ。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class FolderRepository : RepositoryBase {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ISearchConditionNotificationDispatcher _searchConditionNotificationDispatcher;
	private readonly TabStateModel _tabState;
	private readonly IUiDispatcher _uiDispatcher;
	private readonly AsyncLock _asyncLock = new();
	private readonly TreeExpansionTracker _expansionTracker;
	private ValueCountPair<string>[] _currentDirectoryStatusList = [];

	/// <summary>
	/// <see cref="FolderRepository"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリ。</param>
	/// <param name="searchConditionNotificationDispatcher">検索条件通知ディスパッチャ。</param>
	/// <param name="tabState">タブ状態モデル。</param>
	/// <param name="uiDispatcher">UI スレッドディスパッチャー。</param>
	public FolderRepository(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		ISearchConditionNotificationDispatcher searchConditionNotificationDispatcher,
		TabStateModel tabState,
		IUiDispatcher uiDispatcher) {
		this._dbFactory = dbFactory;
		this._searchConditionNotificationDispatcher = searchConditionNotificationDispatcher;
		this._tabState = tabState;
		this._uiDispatcher = uiDispatcher;
		this._expansionTracker = new TreeExpansionTracker(tabState.ExpandedFolderPaths, StringComparer.Ordinal);
		this.RootFolder = new ReactiveProperty<FolderObject>().AddTo(this.CompositeDisposable);
		FileNotifications
			.FileRegistered
			// スキャン中は登録のたびに通知されるため、集計クエリが連続しないよう間引く
			.ThrottleLast(TimeSpan.FromSeconds(1))
			.SubscribeAwait(async (_, ct) => {
				try {
					await this.Load(ct).ConfigureAwait(false);
				} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
				}
			}, AwaitOperation.Sequential, false)
			.AddTo(this.CompositeDisposable);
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
	}

	/// <summary>
	/// ルートフォルダを取得します。
	/// </summary>
	public ReactiveProperty<FolderObject> RootFolder {
		get;
	}

	/// <summary>
	/// データベースからフォルダ階層をバックグラウンドで読み込み、UI スレッド上でツリーを反映します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>読み込み処理を表すタスク。</returns>
	public override async Task Load(CancellationToken cancellationToken = default) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		cancellationToken.ThrowIfCancellationRequested();

		using var _ = await this._asyncLock.LockAsync(cancellationToken).ConfigureAwait(false);
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		cancellationToken.ThrowIfCancellationRequested();

		var loadResult = await Task.Run(async () => {
			await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
			var list = (await db
					.MediaItems
					.GroupBy(x => x.DirectoryPath)
					.Select(x => new ValueCountPair<string>(x.Key, x.Count()))
					.ToListAsync(cancellationToken)
					.ConfigureAwait(false))
				.OrderBy(x => x.Value)
				.ToList();

			var directoryStatusList = list.ToArray();
			if (directoryStatusList.SequenceEqual(this._currentDirectoryStatusList)) {
				return new FolderLoadResult(false, directoryStatusList, null);
			}

			var rootFolder = BuildFolderTree(list, cancellationToken);
			return new FolderLoadResult(true, directoryStatusList, rootFolder);
		}, cancellationToken).ConfigureAwait(false);

		if (!loadResult.Changed) {
			if (this.RootFolder.Value != null) {
				return;
			}
			if (this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			cancellationToken.ThrowIfCancellationRequested();

			var emptyRoot = new FolderObject(null, "", []);
			await this._uiDispatcher.RunAsync(() => {
				if (this.DisposeState != DisposeState.NotDisposed || cancellationToken.IsCancellationRequested) {
					return;
				}
				this.RootFolder.Value ??= emptyRoot;
			}).ConfigureAwait(false);
			cancellationToken.ThrowIfCancellationRequested();
			return;
		}

		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		cancellationToken.ThrowIfCancellationRequested();

		var newRoot = loadResult.RootFolder!;
		await this._uiDispatcher.RunAsync(() => {
			if (this.DisposeState != DisposeState.NotDisposed || cancellationToken.IsCancellationRequested) {
				return;
			}
			this._currentDirectoryStatusList = loadResult.StatusList;
			var currentRoot = this.RootFolder.Value;
			if (currentRoot is not { ChildFolders.Count: > 0 }) {
				// 初回表示では、タブ状態に保存された展開状態と、検索条件のフォルダまでの展開を反映する
				this._expansionTracker.Apply(newRoot);
				this.Restore(newRoot);
				this._expansionTracker.Track(newRoot);
				this.RootFolder.Value = newRoot;
				return;
			}
			// 2 回目以降はツリーを差し替えず差分で反映する。差し替えると TreeView が作り直され、開いていたフォルダが閉じてしまうため
			currentRoot.MergeFrom(newRoot);
			this._expansionTracker.Apply(currentRoot);
			this._expansionTracker.Track(currentRoot);
			// 同じインスタンスのままでは通知されないため、件数の変化などを購読側へ明示的に知らせる
			this.RootFolder.ForceNotify();
		}).ConfigureAwait(false);
		cancellationToken.ThrowIfCancellationRequested();
	}

	/// <summary>
	/// 集計済みのフォルダ一覧から中間分岐ノードを補完してルートフォルダを構築します。
	/// </summary>
	/// <param name="list">ディレクトリパスとファイル件数のペア一覧。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>構築されたルートフォルダオブジェクト。</returns>
	private static FolderObject BuildFolderTree(List<ValueCountPair<string>> list, CancellationToken cancellationToken) {
		// ドライブ直下のファイルのフォルダ（"D:\"）は、ツリーの "D:" と別のフォルダとして並ばないようにそろえる
		list = [.. list.Select(x => new ValueCountPair<string>(Path.EndsInDirectorySeparator(x.Value) ? x.Value[..^1] : x.Value, x.Count))];
		var all = list.Select(x => (x.Value, x.Count, Split: x.Value.Split(Path.DirectorySeparatorChar))).ToArray();
		var existingPaths = new HashSet<string>(list.Select(x => x.Value), StringComparer.Ordinal);
		var maxPathDepth = all.Length == 0 ? 0 : all.Max(x => x.Split.Length);

		// ルート追加
		list.Add(new("", list.Sum(x => x.Count)));

		// 足りない部分を補足
		for (var depth = 1; depth <= maxPathDepth; depth++) {
			cancellationToken.ThrowIfCancellationRequested();

			// 最大の深さまで
			var target = all.Where(x => x.Split.Length > depth).ToArray(); // 深さが足りないものを除外
			list.AddRange(target
				.Select(x =>
				(
					item: x,
					joined: string.Join(Path.DirectorySeparatorChar, x.Split[0..depth]), // 対象の深さまでのパス
					joinedPlus: string.Join(Path.DirectorySeparatorChar, x.Split[0..(depth + 1)]) // 対象の深さ+1までのパス
				))
				.Where(x => !existingPaths.Contains(x.joined)) // 対象のパスがすでに含まれていたら除外
				.GroupBy(x => x.joined) // 対象の深さまでのパスでグループ化
				.Where(x => x.DistinctBy(x => x.joinedPlus).Count() >= 2) // 対象の深さから、2つ以上のフォルダに分岐している
				.Select(x => new ValueCountPair<string>(x.Key, 0)));
		}

		return new FolderObject(null, "", [.. list.OrderBy(x => x.Value)]);
	}

	/// <summary>
	/// 選択されたフォルダを検索条件として設定します。
	/// </summary>
	/// <param name="folderObject">対象フォルダ。</param>
	/// <param name="includeSubDirectory">サブディレクトリを含めるかどうか。</param>
	/// <param name="target">適用先の行指定（省略時は先頭行）。</param>
	public void SetRepositoryCandidate(FolderObject folderObject, bool includeSubDirectory, SearchConditionRowTarget? target = null) {
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(x => {
			SearchConditionRows.ApplyToTarget(
				x,
				target ?? SearchConditionRowTarget.FirstRow,
				c => c is IRepositorySearchCondition,
				() => new FolderSearchCondition { FolderPath = folderObject.FolderPath, IncludeSubDirectories = includeSubDirectory });
		});
	}

	/// <summary>
	/// 指定されたフォルダに対応する検索条件の「サブディレクトリを含む」設定を更新します。
	/// </summary>
	/// <param name="folderObject">対象フォルダ。</param>
	/// <param name="includeSubDirectory">サブディレクトリを含めるかどうか。</param>
	/// <param name="fallbackToFirstRowIfSingleRow">一致するフォルダ条件が無い場合、1 行だけのときに先頭行を置き換えるかどうか。</param>
	public void UpdateIncludeSubDirectories(FolderObject folderObject, bool includeSubDirectory, bool fallbackToFirstRowIfSingleRow) {
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(conditions =>
			ApplyIncludeSubDirectories(conditions, folderObject.FolderPath, includeSubDirectory, fallbackToFirstRowIfSingleRow));
	}

	/// <summary>
	/// 検索条件一覧内の指定フォルダ条件の <see cref="FolderSearchCondition.IncludeSubDirectories"/> を更新します。
	/// </summary>
	/// <param name="conditions">検索条件一覧。</param>
	/// <param name="folderPath">対象のフォルダパス。</param>
	/// <param name="includeSubDirectory">サブディレクトリを含めるかどうか。</param>
	/// <param name="fallbackToFirstRowIfSingleRow">一致する条件が無い場合、1 行だけのときに先頭行を置き換えるかどうか。</param>
	/// <returns>条件を変更した場合は <c>true</c>。</returns>
	public static bool ApplyIncludeSubDirectories(IList<ISearchCondition> conditions, string folderPath, bool includeSubDirectory, bool fallbackToFirstRowIfSingleRow) {
		var found = false;
		var changed = false;
		for (var i = 0; i < conditions.Count; i++) {
			if (conditions[i] is FolderSearchCondition folder && string.Equals(folder.FolderPath, folderPath, StringComparison.Ordinal)) {
				found = true;
				if (folder.IncludeSubDirectories != includeSubDirectory) {
					conditions[i] = new FolderSearchCondition {
						FolderPath = folder.FolderPath,
						IncludeSubDirectories = includeSubDirectory,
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
				new FolderSearchCondition { FolderPath = folderPath, IncludeSubDirectories = includeSubDirectory });
			return true;
		}
		return false;
	}

	/// <summary>
	/// すべてのフォルダを取得します。
	/// </summary>
	/// <returns>フォルダオブジェクトの列挙子。ルートフォルダが未ロードの場合は空の列挙子を返します。</returns>
	public IEnumerable<FolderObject> GetAllFolders() {
		var root = this.RootFolder.Value;
		if (root == null) {
			return [];
		}
		IEnumerable<FolderObject> func(FolderObject fo) => fo.ChildFolders.SelectMany(x => func(x)).Concat([fo]).OrderBy(x => x.FolderPath);
		return func(root);
	}

	/// <summary>
	/// タブ状態に保存されたフォルダ検索条件に従ってツリーの展開状態を復元します。
	/// </summary>
	/// <param name="rootFolder">展開状態を復元するルートフォルダ。</param>
	private void Restore(FolderObject rootFolder) {
		var condition = this._tabState.SearchState.SearchCondition.OfType<FolderSearchCondition>().FirstOrDefault();
		if (condition == null) {
			return;
		}
		var parent = rootFolder;
		while (true) {
			var previousParent = parent;
			foreach (var child in parent.ChildFolders) {
				// 区切り文字まで含めて比較しないと、"C:\Photos" の条件で "C:\Photo" フォルダまで展開されてしまう
				if (FileChangePathUtility.IsSelfOrDescendant(condition.FolderPath, child.FolderPath)) {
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
	/// <param name="StatusList">最新のディレクトリ状態一覧。</param>
	/// <param name="RootFolder">構築されたルートフォルダ（変更なし時は <c>null</c>）。</param>
	private readonly record struct FolderLoadResult(bool Changed, ValueCountPair<string>[] StatusList, FolderObject? RootFolder);
}