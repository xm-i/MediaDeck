using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.FolderManager;

using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.FileChangeMonitor;

/// <summary>
/// 累積されたリネーム操作を表す値型です。
/// </summary>
/// <param name="OldPath">変更前の正規化パス</param>
/// <param name="NewPath">変更後の正規化パス</param>
internal readonly record struct RenameOperation(string OldPath, string NewPath);

/// <summary>
/// 差分計算（Reconcile）への入力スナップショットです。
/// </summary>
/// <param name="DirtyPaths">変更通知を受けたパス集合</param>
/// <param name="RenameHistory">時系列のリネーム履歴</param>
/// <param name="ScopedExistingItems">再評価対象となる既存未処理アイテム</param>
/// <param name="UntouchedExistingItems">今回の評価対象外として維持する既存未処理アイテム</param>
/// <param name="ChangedCandidatePaths">内容変更通知（OnChanged）を受けたファイルパス集合</param>
internal sealed record ReconcileInput(
	HashSet<string> DirtyPaths,
	List<RenameOperation> RenameHistory,
	List<FileChangeItem> ScopedExistingItems,
	List<FileChangeItem> UntouchedExistingItems,
	HashSet<string>? ChangedCandidatePaths = null);

/// <summary>
/// 差分計算（Reconcile）の結果を表します。
/// </summary>
/// <param name="ReconciledItems">確定した変更アイテム一覧</param>
/// <param name="UpgradedUntouchedItems">クロスバッチで Moved へ昇格した既存アイテムの置換ペア</param>
/// <param name="RetryPaths">I/O ロック等により再試行が必要なパス一覧</param>
/// <param name="RetryRenames">再試行時に引き継ぐリネーム操作一覧</param>
/// <param name="ReanalyzeTargets">ファイル更新を検知したエラー状態アイテムと、ダウンロードされた未読み込みアイテムの再解析対象一覧</param>
/// <param name="CloudOnlyChanges">中身がクラウドにしかないかどうかが、DB の記録から変わったファイルの一覧</param>
internal sealed record ReconcileResult(
	List<FileChangeItem> ReconciledItems,
	List<(FileChangeItem OldItem, FileChangeItem NewItem)> UpgradedUntouchedItems,
	List<string> RetryPaths,
	List<RenameOperation> RetryRenames,
	List<(long MediaItemId, string FilePath)> ReanalyzeTargets,
	List<CloudOnlyChange> CloudOnlyChanges);

/// <summary>
/// データベース上の登録状態とファイルシステムの実態を比較し、確定したファイル変更差分を算出するクラスです。
/// </summary>
internal sealed class FileChangeReconciler {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ConfigModel _config;
	private readonly ILogger _logger;
	private readonly Func<string, bool> _tryConsumeRetrySlot;
	private readonly Action<string> _resetRetryCount;
	private readonly CloudOnlyFilePolicy _cloudOnlyFiles;

	/// <summary>
	/// ドライブや共有フォルダのルートに届くかどうかを確かめる処理を取得または設定します（テストで差し替えるため）。
	/// </summary>
	internal Func<string, bool> RootExists {
		get;
		set;
	} = Directory.Exists;

	/// <summary>
	/// <see cref="FileChangeReconciler"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">DBコンテキストファクトリー</param>
	/// <param name="config">設定モデル</param>
	/// <param name="logger">ロガー</param>
	/// <param name="tryConsumeRetrySlot">リトライ回数消費コールバック</param>
	/// <param name="resetRetryCount">リトライ回数リセットコールバック</param>
	/// <param name="cloudOnlyFiles">クラウドにしかないファイルの扱いを決めるクラス</param>
	public FileChangeReconciler(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		ConfigModel config,
		ILogger logger,
		Func<string, bool> tryConsumeRetrySlot,
		Action<string> resetRetryCount,
		CloudOnlyFilePolicy cloudOnlyFiles) {
		this._dbFactory = dbFactory;
		this._config = config;
		this._logger = logger;
		this._tryConsumeRetrySlot = tryConsumeRetrySlot;
		this._resetRetryCount = resetRetryCount;
		this._cloudOnlyFiles = cloudOnlyFiles;
	}

	/// <summary>
	/// DBとディスク実態の差分計算を実行します。
	/// </summary>
	/// <param name="input">差分計算への入力スナップショット</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>算出された変更差分およびリトライ情報</returns>
	public async Task<ReconcileResult> ReconcileAsync(ReconcileInput input, CancellationToken cancellationToken) {
		var configSnapshot = this.CaptureConfigSnapshot();
		var context = this.BuildSearchContext(input);

		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var dbItemsById = await this.FetchAffectedDbItemsAsync(db, context.CandidateOldPaths, cancellationToken).ConfigureAwait(false);
		var resolvedPathById = ResolveTargetPaths(dbItemsById, context, input.RenameHistory);

		var diskFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var diskFolderGroups = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		this.CollectDiskEntries(context.CandidateNewPaths, context.UntouchedNewPaths, configSnapshot, diskFiles, diskFolderGroups);

		var classification = this.ClassifyDbItems(dbItemsById, resolvedPathById, context, configSnapshot, diskFiles, diskFolderGroups);
		var reanalyzeTargets = new List<(long MediaItemId, string FilePath)>();
		var reanalyzeIds = new HashSet<long>();
		foreach (var item in classification.ReanalyzeTargets) {
			if (reanalyzeIds.Add(item.MediaItemId)) {
				reanalyzeTargets.Add(item);
			}
		}

		var remainingDiskFiles = await this.ExcludeRegisteredAndOverwrittenFilesAsync(
			db,
			diskFiles,
			diskFolderGroups,
			classification.EvaluatedDbPaths,
			classification.MissingDbItems,
			configSnapshot,
			reanalyzeTargets,
			reanalyzeIds,
			classification.CloudOnlyChanges,
			cancellationToken).ConfigureAwait(false);

		if (input.ChangedCandidatePaths is { Count: > 0 }) {
			await this.CollectChangedFileStatesAsync(
				db,
				input.ChangedCandidatePaths,
				classification.EvaluatedDbPaths,
				reanalyzeTargets,
				reanalyzeIds,
				classification.CloudOnlyChanges,
				cancellationToken).ConfigureAwait(false);
		}

		var addedEvaluation = this.EvaluateAddedAndCrossBatchMoves(
			remainingDiskFiles,
			diskFolderGroups,
			classification.MissingDbItems,
			input.UntouchedExistingItems,
			configSnapshot,
			classification.ReconciledItems,
			classification.RetryPaths,
			cancellationToken);

		EvaluateRemainingMissingItems(
			this.ExcludeItemsOnUnavailableDrives(classification.MissingDbItems),
			input.UntouchedExistingItems,
			addedEvaluation.MatchedUntouchedItems,
			addedEvaluation.UpgradedUntouchedItems,
			classification.ReconciledItems);

		return new ReconcileResult(
			classification.ReconciledItems,
			addedEvaluation.UpgradedUntouchedItems,
			classification.RetryPaths,
			classification.RetryRenames,
			reanalyzeTargets,
			classification.CloudOnlyChanges);
	}

	/// <summary>
	/// 入力スナップショットから DB 検索およびディスク走査用の対象パス集合を構築します。
	/// </summary>
	/// <param name="input">差分計算への入力スナップショット</param>
	/// <returns>構築された検索コンテキスト</returns>
	private ReconcileSearchContext BuildSearchContext(ReconcileInput input) {
		var candidateOldPaths = new HashSet<string>(input.DirtyPaths, StringComparer.OrdinalIgnoreCase);
		var candidateNewPaths = new HashSet<string>(input.DirtyPaths, StringComparer.OrdinalIgnoreCase);
		var existingByOldPath = new Dictionary<string, FileChangeItem>(StringComparer.OrdinalIgnoreCase);
		var existingDeletedIds = new HashSet<long>();

		foreach (var existing in input.ScopedExistingItems) {
			if (!string.IsNullOrEmpty(existing.OldPath)) {
				var normOld = FileChangePathUtility.NormalizePath(existing.OldPath);
				candidateOldPaths.Add(normOld);
				if (existing.ChangeType is FileChangeType.Renamed or FileChangeType.Moved) {
					existingByOldPath[normOld] = existing;
				}
			}
			if (existing.ChangeType == FileChangeType.Deleted && existing.MediaItemId.HasValue) {
				existingDeletedIds.Add(existing.MediaItemId.Value);
			}
			if (!string.IsNullOrEmpty(existing.NewPath)) {
				var normNew = FileChangePathUtility.NormalizePath(existing.NewPath);
				candidateOldPaths.Add(normNew);
				candidateNewPaths.Add(normNew);
			}
		}

		foreach (var op in input.RenameHistory) {
			candidateOldPaths.Add(op.OldPath);
			candidateNewPaths.Add(op.NewPath);
		}

		var untouchedMediaItemIds = input.UntouchedExistingItems
			.Where(x => x.MediaItemId.HasValue)
			.Select(x => x.MediaItemId!.Value)
			.ToHashSet();

		var untouchedNewPaths = input.UntouchedExistingItems
			.Where(x => !string.IsNullOrEmpty(x.NewPath))
			.Select(x => FileChangePathUtility.NormalizePath(x.NewPath))
			.ToHashSet(StringComparer.OrdinalIgnoreCase);

		return new ReconcileSearchContext(
			candidateOldPaths,
			candidateNewPaths,
			existingByOldPath,
			existingDeletedIds,
			untouchedMediaItemIds,
			untouchedNewPaths);
	}

	/// <summary>
	/// 影響範囲の DB レコードに対してリネーム履歴を時系列にリプレイし、上書き消失を考慮した期待パスを算出します。
	/// </summary>
	/// <param name="dbItemsById">DBレコード辞書</param>
	/// <param name="context">検索コンテキスト</param>
	/// <param name="renameHistory">時系列のリネーム履歴</param>
	/// <returns>メディアアイテムIDごとの解決済みパス辞書</returns>
	private static Dictionary<long, string> ResolveTargetPaths(
		Dictionary<long, MediaItem> dbItemsById,
		ReconcileSearchContext context,
		List<RenameOperation> renameHistory) {
		var states = new Dictionary<long, ReplayTrackState>();
		foreach (var dbItem in dbItemsById.Values) {
			if (context.UntouchedMediaItemIds.Contains(dbItem.MediaItemId)) {
				continue;
			}

			var dbNormPath = FileChangePathUtility.NormalizePath(dbItem.FilePath);
			if (context.ExistingDeletedIds.Contains(dbItem.MediaItemId)) {
				// 既に前バッチで消失済みとして扱われているレコードには後続リネームを適用しない
				states[dbItem.MediaItemId] = new ReplayTrackState(dbNormPath, dbNormPath, isOverwrittenOrDeleted: true);
				continue;
			}

			var initialPath = dbNormPath;
			if (context.ExistingByOldPath.TryGetValue(dbNormPath, out var seeded) && !string.IsNullOrEmpty(seeded.NewPath)) {
				initialPath = FileChangePathUtility.NormalizePath(seeded.NewPath);
			}
			states[dbItem.MediaItemId] = new ReplayTrackState(dbNormPath, initialPath, isOverwrittenOrDeleted: false);
		}

		// 全対象レコードをステップ単位で進め、別 DB レコードの上書き移動先となったレコードは以降のリネーム対象から外す
		foreach (var op in renameHistory) {
			var movedIds = new HashSet<long>();
			var movedTargetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

			foreach (var (id, state) in states) {
				if (state.IsOverwrittenOrDeleted) {
					continue;
				}
				if (string.Equals(state.CurrentPath, op.OldPath, StringComparison.OrdinalIgnoreCase)) {
					state.CurrentPath = op.NewPath;
					movedIds.Add(id);
					movedTargetPaths.Add(op.NewPath);
				} else if (FileChangePathUtility.IsSubPathOf(state.CurrentPath, op.OldPath)) {
					var replaced = FileChangePathUtility.ReplacePathPrefix(state.CurrentPath, op.OldPath, op.NewPath);
					state.CurrentPath = replaced;
					movedIds.Add(id);
					movedTargetPaths.Add(replaced);
				}
			}

			if (movedIds.Count == 0 || string.Equals(op.OldPath, op.NewPath, StringComparison.OrdinalIgnoreCase)) {
				continue;
			}

			foreach (var (id, state) in states) {
				if (state.IsOverwrittenOrDeleted || movedIds.Contains(id)) {
					continue;
				}
				if (movedTargetPaths.Contains(state.CurrentPath)) {
					state.IsOverwrittenOrDeleted = true;
					state.CurrentPath = state.OriginalDbPath;
				}
			}
		}

		var resolvedPathById = new Dictionary<long, string>(states.Count);
		foreach (var (id, state) in states) {
			resolvedPathById[id] = state.CurrentPath;
			context.CandidateNewPaths.Add(state.OriginalDbPath);
			context.CandidateNewPaths.Add(state.CurrentPath);
		}
		return resolvedPathById;
	}

	/// <summary>
	/// 影響を受ける DB レコードを完全一致およびフォルダプレフィックス検索で取得します。
	/// </summary>
	/// <param name="db">DBコンテキスト</param>
	/// <param name="candidateOldPaths">検索対象の旧パス集合</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>取得したメディアアイテム辞書</returns>
	private async Task<Dictionary<long, MediaItem>> FetchAffectedDbItemsAsync(
		MediaDeckDbContext db,
		HashSet<string> candidateOldPaths,
		CancellationToken cancellationToken) {
		var result = new Dictionary<long, MediaItem>();
		if (candidateOldPaths.Count == 0) {
			return result;
		}

		var exactMatchedPaths = await this.FetchDbItemsByExactPathAsync(db, candidateOldPaths, result, cancellationToken).ConfigureAwait(false);
		var folderPrefixes = CollectFolderPrefixes(candidateOldPaths, exactMatchedPaths);
		if (folderPrefixes.Count == 0) {
			return result;
		}

		await this.FetchDbItemsByFolderPrefixesAsync(db, folderPrefixes, result, cancellationToken).ConfigureAwait(false);
		return result;
	}

	/// <summary>
	/// パスの完全一致によって DB レコードを検索します。
	/// </summary>
	/// <param name="db">DBコンテキスト</param>
	/// <param name="candidatePaths">検索対象パス集合</param>
	/// <param name="result">検索結果を格納する辞書</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>通常ファイルとして完全一致したパス集合</returns>
	private async Task<HashSet<string>> FetchDbItemsByExactPathAsync(
		MediaDeckDbContext db,
		HashSet<string> candidatePaths,
		Dictionary<long, MediaItem> result,
		CancellationToken cancellationToken) {
		var exactMatchedPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var chunk in candidatePaths.Chunk(500)) {
			var chunkList = chunk.ToList();
			var matches = await db.MediaItems
				.AsNoTracking()
				.Where(m => chunkList.Contains(m.FilePath))
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false);

			foreach (var item in matches) {
				result[item.MediaItemId] = item;
				if (item.MediaType != MediaType.FolderGroup) {
					exactMatchedPaths.Add(FileChangePathUtility.NormalizePath(item.FilePath));
				}
			}
		}
		return exactMatchedPaths;
	}

	/// <summary>
	/// フォルダ検索が必要となる冗長性のないプレフィックス一覧を抽出します。
	/// </summary>
	/// <param name="candidateOldPaths">候補パス集合</param>
	/// <param name="exactMatchedPaths">通常ファイルとして既に一致済みのパス集合</param>
	/// <returns>絞り込まれたフォルダプレフィックス一覧</returns>
	private static List<string> CollectFolderPrefixes(HashSet<string> candidateOldPaths, HashSet<string> exactMatchedPaths) {
		// 通常のファイルとして一致しなかったパス（＝フォルダ削除・移動候補）および FolderGroup パスをプレフィックス検索対象とする
		var rawPrefixes = candidateOldPaths
			.Where(p => !exactMatchedPaths.Contains(p) && !File.Exists(p))
			.OrderBy(p => p.Length)
			.ToList();

		var folderPrefixes = new List<string>();
		foreach (var candidate in rawPrefixes) {
			if (!folderPrefixes.Any(existing => FileChangePathUtility.IsSelfOrDescendant(candidate, existing))) {
				folderPrefixes.Add(candidate);
			}
		}
		return folderPrefixes;
	}

	/// <summary>
	/// フォルダプレフィックス配下の DB レコードを取得して結果辞書へ追加します。
	/// </summary>
	/// <param name="db">DBコンテキスト</param>
	/// <param name="folderPrefixes">検索対象のフォルダプレフィックス一覧</param>
	/// <param name="result">検索結果を格納する辞書</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	private async Task FetchDbItemsByFolderPrefixesAsync(
		MediaDeckDbContext db,
		List<string> folderPrefixes,
		Dictionary<long, MediaItem> result,
		CancellationToken cancellationToken) {
		if (folderPrefixes.Count <= 5) {
			// 少数のプレフィックスは DB 側で絞り込み、非対象ファイルの単発削除等で全件パスをメモリへ展開しないようにする
			foreach (var prefix in folderPrefixes) {
				var (sepBack, sepFwd) = FileChangePathUtility.CreatePrefixPatterns(prefix);
				var underFolder = await db.MediaItems
					.AsNoTracking()
					.Where(m => m.DirectoryPath == prefix
						|| m.DirectoryPath.StartsWith(sepBack)
						|| m.DirectoryPath.StartsWith(sepFwd)
						|| m.FilePath.StartsWith(sepBack)
						|| m.FilePath.StartsWith(sepFwd))
					.ToListAsync(cancellationToken)
					.ConfigureAwait(false);

				foreach (var item in underFolder) {
					result.TryAdd(item.MediaItemId, item);
				}
			}
			return;
		}

		// 多数プレフィックス時は軽量射影の1回スキャンでまとめて判定し、N回テーブルスキャンを回避する
		var allPathRows = await db.MediaItems
			.AsNoTracking()
			.Select(m => new { m.MediaItemId, m.DirectoryPath, m.FilePath })
			.ToListAsync(cancellationToken)
			.ConfigureAwait(false);

		var matchedIds = allPathRows
			.Where(m => !result.ContainsKey(m.MediaItemId)
				&& folderPrefixes.Any(prefix =>
					FileChangePathUtility.IsSelfOrDescendant(m.DirectoryPath, prefix)
					|| FileChangePathUtility.IsSelfOrDescendant(m.FilePath, prefix)))
			.Select(m => m.MediaItemId)
			.ToList();

		foreach (var chunk in matchedIds.Chunk(500)) {
			var chunkList = chunk.ToList();
			var loaded = await db.MediaItems
				.AsNoTracking()
				.Where(m => chunkList.Contains(m.MediaItemId))
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false);

			foreach (var item in loaded) {
				result[item.MediaItemId] = item;
			}
		}
	}

	/// <summary>
	/// 候補パスのディスク上実態を走査し、実在ファイルと <see cref="MediaType.FolderGroup"/> 候補ディレクトリを収集します。
	/// </summary>
	/// <param name="candidateNewPaths">走査対象の候補パス集合</param>
	/// <param name="untouchedNewPaths">除外すべき未変更対象パス集合</param>
	/// <param name="configSnapshot">対象拡張子およびグループ化ルート設定のスナップショット</param>
	/// <param name="diskFiles">収集した実在ファイル集合</param>
	/// <param name="diskFolderGroups">収集したフォルダグループ候補ディレクトリ集合</param>
	private void CollectDiskEntries(
		HashSet<string> candidateNewPaths,
		HashSet<string> untouchedNewPaths,
		ConfigSnapshot configSnapshot,
		HashSet<string> diskFiles,
		HashSet<string> diskFolderGroups) {
		var enumFileOptions = new EnumerationOptions {
			IgnoreInaccessible = true,
			RecurseSubdirectories = true
		};
		var enumDirOptions = new EnumerationOptions {
			IgnoreInaccessible = true,
			RecurseSubdirectories = false
		};

		foreach (var path in candidateNewPaths) {
			if (File.Exists(path)) {
				diskFiles.Add(FileChangePathUtility.NormalizePath(path));
				continue;
			}
			if (!Directory.Exists(path)) {
				continue;
			}

			try {
				foreach (var file in Directory.EnumerateFiles(path, "*", enumFileOptions)) {
					diskFiles.Add(FileChangePathUtility.NormalizePath(file));
				}

				if (IsGroupingRoot(path, configSnapshot)) {
					foreach (var subDir in Directory.EnumerateDirectories(path, "*", enumDirOptions)) {
						if (!configSnapshot.ScanScope.IsExcludedDirectory(subDir)) {
							diskFolderGroups.Add(FileChangePathUtility.NormalizePath(subDir));
						}
					}
				} else if (IsGroupingRootChildDirectory(path, configSnapshot) && !configSnapshot.ScanScope.IsExcludedDirectory(path)) {
					diskFolderGroups.Add(FileChangePathUtility.NormalizePath(path));
				}
			} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
				this._logger.LogDebug(ex, "Failed to enumerate directory during change reconciliation: {Path}", path);
			}
		}

		foreach (var untouchedPath in untouchedNewPaths) {
			diskFiles.Remove(untouchedPath);
			diskFolderGroups.Remove(untouchedPath);
		}
	}

	/// <summary>
	/// 影響範囲の DB レコードを「変更なし」「リネーム／移動」「消失」へ分類し、ディスク上の実在パスを消費します。
	/// </summary>
	/// <param name="dbItemsById">DBレコード辞書</param>
	/// <param name="resolvedPathById">解決済みパス辞書</param>
	/// <param name="context">検索コンテキスト</param>
	/// <param name="configSnapshot">対象拡張子およびグループ化ルート設定のスナップショット</param>
	/// <param name="diskFiles">実在ファイル集合（消費されたものは除去）</param>
	/// <param name="diskFolderGroups">実在フォルダグループ候補集合（消費されたものは除去）</param>
	/// <returns>DBレコード分類結果</returns>
	private DbClassificationResult ClassifyDbItems(
		Dictionary<long, MediaItem> dbItemsById,
		Dictionary<long, string> resolvedPathById,
		ReconcileSearchContext context,
		ConfigSnapshot configSnapshot,
		HashSet<string> diskFiles,
		HashSet<string> diskFolderGroups) {
		var evaluatedDbPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		var pathChangedItems = new List<(MediaItem DbItem, string DbNormPath, string ResolvedPath)>();
		var pathUnchangedItems = new List<(MediaItem DbItem, string DbNormPath)>();

		foreach (var dbItem in dbItemsById.Values) {
			if (context.UntouchedMediaItemIds.Contains(dbItem.MediaItemId)) {
				continue;
			}
			var dbNormPath = FileChangePathUtility.NormalizePath(dbItem.FilePath);
			evaluatedDbPaths.Add(dbNormPath);
			var resolvedPath = resolvedPathById[dbItem.MediaItemId];
			if (!string.Equals(resolvedPath, dbNormPath, StringComparison.Ordinal)) {
				pathChangedItems.Add((dbItem, dbNormPath, resolvedPath));
			} else {
				pathUnchangedItems.Add((dbItem, dbNormPath));
			}
		}

		var reconciledItems = new List<FileChangeItem>();
		var missingDbItems = new List<MediaItem>();
		var retryPaths = new List<string>();
		var retryRenames = new List<RenameOperation>();
		var reanalyzeTargets = new List<(long MediaItemId, string FilePath)>();
		var cloudOnlyChanges = new List<CloudOnlyChange>();
		var claimedTargetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

		// パス変更（Renamed/Moved）を先に確定して遷移先を消費し、その後に元パスの残存有無を判定する
		this.ClassifyPathChangedItems(
			pathChangedItems,
			context.ExistingByOldPath,
			configSnapshot,
			diskFiles,
			diskFolderGroups,
			claimedTargetPaths,
			reconciledItems,
			missingDbItems,
			retryPaths,
			retryRenames);

		this.ClassifyPathUnchangedItems(
			pathUnchangedItems,
			configSnapshot,
			claimedTargetPaths,
			diskFiles,
			diskFolderGroups,
			missingDbItems,
			reanalyzeTargets,
			cloudOnlyChanges);

		return new DbClassificationResult(reconciledItems, missingDbItems, retryPaths, retryRenames, evaluatedDbPaths, reanalyzeTargets, cloudOnlyChanges);
	}

	/// <summary>
	/// リネーム履歴によりパスが変化した DB レコードを評価します。同一の移動先パスへ複数候補が競合した場合は勝者 1 件のみを採用します。
	/// </summary>
	private void ClassifyPathChangedItems(
		List<(MediaItem DbItem, string DbNormPath, string ResolvedPath)> pathChangedItems,
		Dictionary<string, FileChangeItem> existingByOldPath,
		ConfigSnapshot configSnapshot,
		HashSet<string> diskFiles,
		HashSet<string> diskFolderGroups,
		HashSet<string> claimedTargetPaths,
		List<FileChangeItem> reconciledItems,
		List<MediaItem> missingDbItems,
		List<string> retryPaths,
		List<RenameOperation> retryRenames) {
		foreach (var group in pathChangedItems.GroupBy(static x => x.ResolvedPath, StringComparer.OrdinalIgnoreCase)) {
			var candidates = group.ToList();
			(MediaItem DbItem, string DbNormPath, string ResolvedPath) winner;
			if (candidates.Count == 1) {
				winner = candidates[0];
			} else {
				winner = this.SelectWinningPathChangedItem(candidates, group.Key, existingByOldPath);
				foreach (var candidate in candidates) {
					if (candidate.DbItem.MediaItemId != winner.DbItem.MediaItemId) {
						missingDbItems.Add(candidate.DbItem);
					}
				}
			}

			this.EvaluatePathChangedWinner(
				winner,
				existingByOldPath,
				configSnapshot,
				diskFiles,
				diskFolderGroups,
				claimedTargetPaths,
				reconciledItems,
				missingDbItems,
				retryPaths,
				retryRenames);
		}
	}

	/// <summary>
	/// 同一の遷移先パスへ競合した複数候補の中から、ハッシュ・ファイルサイズ・既存状態に基づいて勝者 1 件を選定します。
	/// </summary>
	/// <param name="candidates">競合している DB レコード候補一覧</param>
	/// <param name="targetPath">競合している遷移先パス</param>
	/// <param name="existingByOldPath">既存の移動・リネーム未処理アイテム辞書</param>
	/// <returns>採用する勝者候補</returns>
	private (MediaItem DbItem, string DbNormPath, string ResolvedPath) SelectWinningPathChangedItem(
		List<(MediaItem DbItem, string DbNormPath, string ResolvedPath)> candidates,
		string targetPath,
		Dictionary<string, FileChangeItem> existingByOldPath) {
		string? targetHash = null;
		long? targetSize = null;
		if (File.Exists(targetPath)) {
			try {
				var fi = new FileInfo(targetPath);
				if (fi.Exists) {
					targetSize = fi.Length;
					// クラウドにしかないファイルは、ハッシュの計算でダウンロードが始まるため、ハッシュ以外の基準で決める
					targetHash = this._cloudOnlyFiles.IsCloudOnly(targetPath) ? null : FileHashUtility.ComputeFileHash(targetPath);
				}
			} catch {
				// 読み取り失敗時はサイズ・ハッシュ以外の基準で優先順位を決定する
			}
		}

		return candidates
			.OrderByDescending(c => !string.IsNullOrEmpty(targetHash)
				&& !string.IsNullOrEmpty(c.DbItem.PreHash)
				&& string.Equals(c.DbItem.PreHash, targetHash, StringComparison.OrdinalIgnoreCase))
			.ThenByDescending(c => targetSize.HasValue && c.DbItem.FileSize == targetSize.Value)
			.ThenByDescending(c => existingByOldPath.ContainsKey(c.DbNormPath))
			.ThenBy(c => c.DbItem.MediaItemId)
			.First();
	}

	/// <summary>
	/// 選定されたパス変更候補の実体存在を確認し、<see cref="FileChangeType.Renamed"/> / <see cref="FileChangeType.Moved"/> または消失へ分類します。
	/// </summary>
	private void EvaluatePathChangedWinner(
		(MediaItem DbItem, string DbNormPath, string ResolvedPath) entry,
		Dictionary<string, FileChangeItem> existingByOldPath,
		ConfigSnapshot configSnapshot,
		HashSet<string> diskFiles,
		HashSet<string> diskFolderGroups,
		HashSet<string> claimedTargetPaths,
		List<FileChangeItem> reconciledItems,
		List<MediaItem> missingDbItems,
		List<string> retryPaths,
		List<RenameOperation> retryRenames) {
		var (dbItem, dbNormPath, resolvedPath) = entry;
		var isDirectory = dbItem.MediaType == MediaType.FolderGroup;
		long targetFileSize = 0;
		var existsAtTarget = false;
		var ioBlocked = false;

		if (isDirectory) {
			existsAtTarget = Directory.Exists(resolvedPath);
		} else if (IsTargetFile(resolvedPath, configSnapshot)) {
			try {
				var fi = new FileInfo(resolvedPath);
				if (fi.Exists) {
					targetFileSize = fi.Length;
					existsAtTarget = true;
					this._resetRetryCount(resolvedPath);
				}
			} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
				if (this._tryConsumeRetrySlot(resolvedPath)) {
					ioBlocked = true;
				} else {
					this._logger.LogWarning(ex, "Exceeded retry limit while reading renamed file info; falling back to DB size: {Path}", resolvedPath);
					targetFileSize = dbItem.FileSize;
					existsAtTarget = File.Exists(resolvedPath);
				}
			}
		}

		if (ioBlocked) {
			retryPaths.Add(dbNormPath);
			retryPaths.Add(resolvedPath);
			retryRenames.Add(new RenameOperation(dbNormPath, resolvedPath));
			return;
		}

		if (!existsAtTarget || !claimedTargetPaths.Add(resolvedPath)) {
			missingDbItems.Add(dbItem);
			return;
		}

		var wasMoved = existingByOldPath.TryGetValue(dbNormPath, out var prev) && prev.ChangeType == FileChangeType.Moved;
		reconciledItems.Add(new FileChangeItem {
			MediaItemId = dbItem.MediaItemId,
			ChangeType = wasMoved ? FileChangeType.Moved : FileChangeType.Renamed,
			OldPath = dbItem.FilePath,
			NewPath = resolvedPath,
			FileSize = targetFileSize,
			OldHash = dbItem.PreHash ?? string.Empty,
			IsPending = false
		});

		if (isDirectory) {
			diskFolderGroups.Remove(resolvedPath);
		} else {
			diskFiles.Remove(resolvedPath);
		}
	}

	/// <summary>
	/// 元のパスから変化していない DB レコードの残存有無を判定します。
	/// </summary>
	private void ClassifyPathUnchangedItems(
		List<(MediaItem DbItem, string DbNormPath)> pathUnchangedItems,
		ConfigSnapshot configSnapshot,
		HashSet<string> claimedTargetPaths,
		HashSet<string> diskFiles,
		HashSet<string> diskFolderGroups,
		List<MediaItem> missingDbItems,
		List<(long MediaItemId, string FilePath)> reanalyzeTargets,
		List<CloudOnlyChange> cloudOnlyChanges) {
		foreach (var (dbItem, dbNormPath) in pathUnchangedItems) {
			var isDirectory = dbItem.MediaType == MediaType.FolderGroup;
			var existsAtOriginal = !claimedTargetPaths.Contains(dbNormPath) && (isDirectory
				? Directory.Exists(dbItem.FilePath)
				: (File.Exists(dbItem.FilePath) && IsTargetFile(dbItem.FilePath, configSnapshot)));

			if (!existsAtOriginal) {
				missingDbItems.Add(dbItem);
				continue;
			}

			// 変更なし（同一パス上の再作成・上書き保存を含む）
			if (isDirectory) {
				diskFolderGroups.Remove(dbNormPath);
			} else {
				diskFiles.Remove(dbNormPath);
				if (this.EvaluateFileState(dbItem, cloudOnlyChanges)) {
					reanalyzeTargets.Add((dbItem.MediaItemId, dbItem.FilePath));
				}
			}
		}
	}

	/// <summary>
	/// 未消費のディスクアイテムから対象外拡張子・既存DB登録済み・同一パス上書き保存（Atomic Save）を除外します。
	/// </summary>
	/// <param name="db">DBコンテキスト</param>
	/// <param name="diskFiles">未消費の実在ファイル集合</param>
	/// <param name="diskFolderGroups">未消費のフォルダグループ候補集合</param>
	/// <param name="evaluatedDbPaths">既に評価済みの DB パス集合</param>
	/// <param name="missingDbItems">消失した DB レコード一覧（同一パス上書き分を除去）</param>
	/// <param name="configSnapshot">対象拡張子およびグループ化ルート設定のスナップショット</param>
	/// <param name="reanalyzeTargets">再解析が必要なファイルの追加先</param>
	/// <param name="reanalyzeIds">再解析の対象に追加済みの ID 集合</param>
	/// <param name="cloudOnlyChanges">クラウドにしかないかどうかが変わったファイルの追加先</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>新規または移動先候補となる実在ファイルパス一覧</returns>
	private async Task<List<string>> ExcludeRegisteredAndOverwrittenFilesAsync(
		MediaDeckDbContext db,
		HashSet<string> diskFiles,
		HashSet<string> diskFolderGroups,
		HashSet<string> evaluatedDbPaths,
		List<MediaItem> missingDbItems,
		ConfigSnapshot configSnapshot,
		List<(long MediaItemId, string FilePath)> reanalyzeTargets,
		HashSet<long> reanalyzeIds,
		List<CloudOnlyChange> cloudOnlyChanges,
		CancellationToken cancellationToken) {
		var targetDiskFiles = diskFiles.Where(p => IsTargetFile(p, configSnapshot)).ToList();
		var uncheckedDiskPaths = targetDiskFiles
			.Concat(diskFolderGroups)
			.Where(p => !evaluatedDbPaths.Contains(p))
			.ToList();

		if (uncheckedDiskPaths.Count > 0) {
			var alreadyRegisteredPaths = await FetchExistingDbPathsAsync(db, uncheckedDiskPaths, cancellationToken).ConfigureAwait(false);
			targetDiskFiles.RemoveAll(p => alreadyRegisteredPaths.Contains(p));
			diskFolderGroups.RemoveWhere(p => alreadyRegisteredPaths.Contains(p));
		}

		// 同一パスでの削除+再作成（Atomic Saveの別パターン）を相殺
		var remainingDiskFiles = new List<string>(targetDiskFiles.Count);
		foreach (var diskFile in targetDiskFiles) {
			var samePathMissingIndex = missingDbItems.FindIndex(m =>
				m.MediaType != MediaType.FolderGroup &&
				string.Equals(FileChangePathUtility.NormalizePath(m.FilePath), diskFile, StringComparison.OrdinalIgnoreCase));

			if (samePathMissingIndex >= 0) {
				var missing = missingDbItems[samePathMissingIndex];
				if (this.EvaluateFileState(missing, cloudOnlyChanges) && reanalyzeIds.Add(missing.MediaItemId)) {
					reanalyzeTargets.Add((missing.MediaItemId, missing.FilePath));
				}
				missingDbItems.RemoveAt(samePathMissingIndex);
			} else {
				remainingDiskFiles.Add(diskFile);
			}
		}

		return remainingDiskFiles;
	}

	/// <summary>
	/// 変更通知（OnChanged）を受けたパスのうち、再解析が必要になったファイルと、クラウドにしかないかどうかが変わったファイルを収集します。
	/// </summary>
	private async Task CollectChangedFileStatesAsync(
		MediaDeckDbContext db,
		HashSet<string> changedCandidatePaths,
		HashSet<string> evaluatedDbPaths,
		List<(long MediaItemId, string FilePath)> reanalyzeTargets,
		HashSet<long> reanalyzeIds,
		List<CloudOnlyChange> cloudOnlyChanges,
		CancellationToken cancellationToken) {
		var uncheckedPaths = changedCandidatePaths
			.Where(p => !evaluatedDbPaths.Contains(p))
			.ToList();
		if (uncheckedPaths.Count == 0) {
			return;
		}

		foreach (var chunk in uncheckedPaths.Chunk(500)) {
			var chunkList = chunk.ToList();
			// 正常なファイルの分も読むため、メタデータなどの大きな列は読まない
			var changedItems = await db.MediaItems
				.AsNoTracking()
				.Where(m => chunkList.Contains(m.FilePath) && m.MediaType != MediaType.FolderGroup)
				.Select(m => new MediaItem {
					MediaItemId = m.MediaItemId,
					MediaType = m.MediaType,
					FilePath = m.FilePath,
					DirectoryPath = m.DirectoryPath,
					Description = string.Empty,
					IsUnderFolderGroup = m.IsUnderFolderGroup,
					FileSize = m.FileSize,
					ModifiedTime = m.ModifiedTime,
					HealthStatus = m.HealthStatus,
					IsCloudOnly = m.IsCloudOnly
				})
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false);

			foreach (var dbItem in changedItems) {
				if (this.EvaluateFileState(dbItem, cloudOnlyChanges) && reanalyzeIds.Add(dbItem.MediaItemId)) {
					reanalyzeTargets.Add((dbItem.MediaItemId, dbItem.FilePath));
				}
			}
		}
	}

	/// <summary>
	/// 登録済みのファイルの今の状態を調べ、クラウドにしかないかどうかが変わっていれば記録し、再解析が必要かどうかを判定します。
	/// 再解析するのは、エラー状態でサイズまたは更新日時が変わったファイルと、未読み込みでダウンロードされたファイルです。
	/// </summary>
	/// <param name="dbItem">登録済みのファイル</param>
	/// <param name="cloudOnlyChanges">クラウドにしかないかどうかが変わったファイルの追加先</param>
	/// <returns>再解析が必要な場合は <c>true</c></returns>
	private bool EvaluateFileState(MediaItem dbItem, List<CloudOnlyChange> cloudOnlyChanges) {
		if (!File.Exists(dbItem.FilePath)) {
			return false;
		}
		var isCloudOnly = this._cloudOnlyFiles.IsCloudOnly(dbItem.FilePath);
		if (isCloudOnly != dbItem.IsCloudOnly) {
			cloudOnlyChanges.Add(new(dbItem.MediaItemId, dbItem.FilePath, isCloudOnly));
		}
		return dbItem.HealthStatus switch {
			// クラウドにしかないまま更新されたものは、ダウンロードしてよい設定でなければ読まない
			FileHealthStatus.ReadError => HasFileMetadataChanged(dbItem) && (!isCloudOnly || this._cloudOnlyFiles.CanDownloadInBackground),
			FileHealthStatus.NotRead => !isCloudOnly,
			_ => false
		};
	}

	/// <summary>
	/// ディスク上のファイルサイズまたは更新日時が DB 記録から変化しているかどうかを判定します。
	/// </summary>
	private static bool HasFileMetadataChanged(MediaItem dbItem) {
		var fi = new FileInfo(dbItem.FilePath);
		if (!fi.Exists) {
			return false;
		}
		return fi.Length != dbItem.FileSize || fi.LastWriteTime != dbItem.ModifiedTime;
	}

	/// <summary>
	/// 未登録ファイルのハッシュを計算し、消失レコードとの <see cref="FileChangeType.Moved"/> ペアリングおよび <see cref="FileChangeType.Added"/> 生成を行います。
	/// 登録フォルダーの設定で対象から外したサブフォルダーのファイルは <see cref="FileChangeType.Added"/> にしません。
	/// 登録済みのファイルがそこへ移された場合は、見失わないように <see cref="FileChangeType.Moved"/> として扱います。
	/// クラウドにしかないファイルは、ハッシュの計算でダウンロードが始まるため、名前・サイズ・更新日時でペアリングします。
	/// スキャンの対象にしない設定の場合は、対象から外したサブフォルダーのファイルと同じく扱います。
	/// </summary>
	private AddedEvaluationResult EvaluateAddedAndCrossBatchMoves(
		List<string> remainingDiskFiles,
		HashSet<string> diskFolderGroups,
		List<MediaItem> missingDbItems,
		List<FileChangeItem> untouchedExistingItems,
		ConfigSnapshot configSnapshot,
		List<FileChangeItem> reconciledItems,
		List<string> retryPaths,
		CancellationToken cancellationToken) {
		var upgradedUntouchedItems = new List<(FileChangeItem OldItem, FileChangeItem NewItem)>();
		var matchedUntouchedItems = new HashSet<FileChangeItem>();
		var newAddedItems = new List<FileChangeItem>();

		foreach (var newFilePath in remainingDiskFiles) {
			cancellationToken.ThrowIfCancellationRequested();

			var isCloudOnly = this._cloudOnlyFiles.IsCloudOnly(newFilePath);
			var isExcluded = configSnapshot.ScanScope.IsExcludedFile(newFilePath)
				|| (isCloudOnly && configSnapshot.CloudOnlyFileScanMode == CloudOnlyFileScanMode.Exclude);
			if (isExcluded && !HasMissingItemOfSameSize(newFilePath, missingDbItems, untouchedExistingItems)) {
				// 移動先の候補にもならないため、時間のかかるハッシュの計算を省く
				continue;
			}

			long fileSize;
			var newHash = string.Empty;
			if (isCloudOnly) {
				fileSize = GetFileSize(newFilePath);
				if (fileSize < 0) {
					continue;
				}
			} else if (!this.TryReadFileSizeAndHash(newFilePath, out fileSize, out newHash, out var retryNeeded)) {
				if (retryNeeded) {
					retryPaths.Add(newFilePath);
					continue;
				}
				if (!isExcluded && fileSize >= 0 && string.IsNullOrEmpty(newHash)) {
					// リトライ上限到達または読み取りフォールバック時はハッシュなしで Added とする
					newAddedItems.Add(new FileChangeItem {
						MediaItemId = null,
						ChangeType = FileChangeType.Added,
						OldPath = string.Empty,
						NewPath = newFilePath,
						FileSize = fileSize,
						ModifiedTime = GetModifiedTime(newFilePath),
						NewHash = string.Empty,
						IsPending = false
					});
				}
				continue;
			}

			var newFile = new FileMatchKey(newFilePath, fileSize, newHash, GetModifiedTime(newFilePath), isCloudOnly);
			var matchedMissing = FindBestMissingMatch(missingDbItems, newFile);
			if (matchedMissing != null) {
				missingDbItems.Remove(matchedMissing);
				reconciledItems.Add(new FileChangeItem {
					MediaItemId = matchedMissing.MediaItemId,
					ChangeType = FileChangeType.Moved,
					OldPath = matchedMissing.FilePath,
					NewPath = newFilePath,
					FileSize = fileSize,
					OldHash = matchedMissing.PreHash ?? string.Empty,
					NewHash = newHash,
					IsPending = false
				});
				continue;
			}

			var matchedUntouchedDeleted = FindBestUntouchedDeletedMatch(untouchedExistingItems, matchedUntouchedItems, newFile);
			if (matchedUntouchedDeleted != null) {
				matchedUntouchedItems.Add(matchedUntouchedDeleted);
				upgradedUntouchedItems.Add((matchedUntouchedDeleted, new FileChangeItem {
					MediaItemId = matchedUntouchedDeleted.MediaItemId,
					ChangeType = FileChangeType.Moved,
					OldPath = matchedUntouchedDeleted.OldPath,
					NewPath = newFilePath,
					FileSize = fileSize,
					OldHash = matchedUntouchedDeleted.OldHash,
					NewHash = newHash,
					IsPending = false
				}));
				continue;
			}

			if (isExcluded) {
				continue;
			}

			newAddedItems.Add(new FileChangeItem {
				MediaItemId = null,
				ChangeType = FileChangeType.Added,
				OldPath = string.Empty,
				NewPath = newFilePath,
				FileSize = fileSize,
				ModifiedTime = newFile.ModifiedTime,
				IsMatchedWithoutHash = isCloudOnly,
				NewHash = newHash,
				IsPending = false
			});
		}

		reconciledItems.AddRange(newAddedItems);

		foreach (var newDirPath in diskFolderGroups) {
			reconciledItems.Add(new FileChangeItem {
				MediaItemId = null,
				ChangeType = FileChangeType.Added,
				OldPath = string.Empty,
				NewPath = newDirPath,
				FileSize = 0,
				IsPending = false
			});
		}

		return new AddedEvaluationResult(upgradedUntouchedItems, matchedUntouchedItems);
	}

	/// <summary>
	/// 消失したアイテムの中に、ファイルとサイズが同じもの（移動元の候補）があるかを判定します。
	/// </summary>
	/// <param name="filePath">実在するファイルのパス</param>
	/// <param name="missingDbItems">消失した DB レコード一覧</param>
	/// <param name="untouchedExistingItems">今回の評価対象外として維持する既存未処理アイテム</param>
	/// <returns>移動元の候補がある場合は <c>true</c></returns>
	private static bool HasMissingItemOfSameSize(string filePath, List<MediaItem> missingDbItems, List<FileChangeItem> untouchedExistingItems) {
		var deletedItems = untouchedExistingItems.Where(x => x.ChangeType == FileChangeType.Deleted);
		if (missingDbItems.Count == 0 && !deletedItems.Any()) {
			return false;
		}
		var fileSize = GetFileSize(filePath);
		if (fileSize < 0) {
			return false;
		}
		return missingDbItems.Exists(x => x.FileSize == fileSize) || deletedItems.Any(x => x.FileSize == fileSize);
	}

	/// <summary>
	/// ファイルサイズを取得します。中身は読みません。
	/// </summary>
	/// <param name="filePath">対象ファイルパス</param>
	/// <returns>ファイルサイズ。取得できない場合は -1</returns>
	private static long GetFileSize(string filePath) {
		try {
			return new FileInfo(filePath).Length;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return -1;
		}
	}

	/// <summary>
	/// ファイルの更新日時を取得します。
	/// </summary>
	/// <param name="filePath">対象ファイルパス</param>
	/// <returns>更新日時。取得できない場合は <c>null</c></returns>
	private static DateTime? GetModifiedTime(string filePath) {
		try {
			var fileInfo = new FileInfo(filePath);
			return fileInfo.Exists ? fileInfo.LastWriteTime : null;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return null;
		}
	}

	/// <summary>
	/// 新規候補ファイルのサイズとハッシュを安全に読み取ります。ロック中はリトライ可否を返します。
	/// </summary>
	/// <param name="filePath">対象ファイルパス</param>
	/// <param name="fileSize">取得したファイルサイズ（読み取り不可でスキップする場合は -1）</param>
	/// <param name="fileHash">計算したハッシュ値</param>
	/// <param name="retryNeeded">次回リトライが必要な場合は true</param>
	/// <returns>サイズとハッシュの両方を取得できた場合は true</returns>
	private bool TryReadFileSizeAndHash(string filePath, out long fileSize, out string fileHash, out bool retryNeeded) {
		fileSize = -1;
		fileHash = string.Empty;
		retryNeeded = false;

		try {
			var fileInfo = new FileInfo(filePath);
			if (!fileInfo.Exists) {
				return false;
			}
			fileSize = fileInfo.Length;
			fileHash = FileHashUtility.ComputeFileHash(filePath);
			this._resetRetryCount(filePath);
			return true;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			if (this._tryConsumeRetrySlot(filePath)) {
				retryNeeded = true;
				return false;
			}

			this._logger.LogWarning(ex, "Exceeded retry limit while reading file hash; adding without hash: {Path}", filePath);
			try {
				var fi = new FileInfo(filePath);
				if (!fi.Exists) {
					fileSize = -1;
					return false;
				}
				fileSize = fi.Length;
			} catch {
				// サイズ取得失敗時は実在確認できた場合のみ0として扱う
				fileSize = File.Exists(filePath) ? 0 : -1;
			}
			return false;
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to inspect added file: {Path}", filePath);
			return false;
		}
	}

	/// <summary>
	/// 切断されたドライブや共有フォルダにあるアイテムを、消失したものから除きます。
	/// ファイルが残っていても無いように見えるため、「削除」として反映すると、タグや評価が失われてしまいます。
	/// </summary>
	/// <param name="missingDbItems">ファイルが見つからないアイテム。</param>
	/// <returns>ドライブや共有フォルダに届いていて、ファイルだけが無いアイテム。</returns>
	private List<MediaItem> ExcludeItemsOnUnavailableDrives(List<MediaItem> missingDbItems) {
		var unavailableRoots = missingDbItems
			.Select(x => GetRoot(x.FilePath))
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.Where(x => !this.RootExists(x))
			.ToHashSet(StringComparer.OrdinalIgnoreCase);
		if (unavailableRoots.Count == 0) {
			return missingDbItems;
		}
		this._logger.LogWarning("ドライブまたは共有フォルダに接続できないため、削除されたかどうかを判定しません: {Roots}", unavailableRoots);
		return missingDbItems.Where(x => !unavailableRoots.Contains(GetRoot(x.FilePath))).ToList();
	}

	/// <summary>
	/// パスのドライブや共有フォルダのルートを取得します。
	/// </summary>
	/// <param name="path">パス。</param>
	/// <returns>ルート。取得できない場合は空文字列。</returns>
	private static string GetRoot(string path) {
		return Path.GetPathRoot(path) ?? string.Empty;
	}

	/// <summary>
	/// 残存した消失 DB レコードを既存 <see cref="FileChangeType.Added"/> とのクロスバッチ <see cref="FileChangeType.Moved"/> または <see cref="FileChangeType.Deleted"/> として確定します。
	/// </summary>
	private static void EvaluateRemainingMissingItems(
		List<MediaItem> missingDbItems,
		List<FileChangeItem> untouchedExistingItems,
		HashSet<FileChangeItem> matchedUntouchedItems,
		List<(FileChangeItem OldItem, FileChangeItem NewItem)> upgradedUntouchedItems,
		List<FileChangeItem> reconciledItems) {
		foreach (var missing in missingDbItems) {
			var matchedUntouchedAdded = missing.MediaType != MediaType.FolderGroup
				? FindBestUntouchedAddedMatch(untouchedExistingItems, matchedUntouchedItems, FileMatchKey.FromMediaItem(missing))
				: null;

			if (matchedUntouchedAdded != null) {
				matchedUntouchedItems.Add(matchedUntouchedAdded);
				upgradedUntouchedItems.Add((matchedUntouchedAdded, new FileChangeItem {
					MediaItemId = missing.MediaItemId,
					ChangeType = FileChangeType.Moved,
					OldPath = missing.FilePath,
					NewPath = matchedUntouchedAdded.NewPath,
					FileSize = matchedUntouchedAdded.FileSize,
					OldHash = missing.PreHash ?? string.Empty,
					NewHash = matchedUntouchedAdded.NewHash,
					IsPending = false
				}));
				continue;
			}

			reconciledItems.Add(new FileChangeItem {
				MediaItemId = missing.MediaItemId,
				ChangeType = FileChangeType.Deleted,
				OldPath = missing.FilePath,
				NewPath = string.Empty,
				FileSize = missing.FileSize,
				ModifiedTime = missing.ModifiedTime,
				IsMatchedWithoutHash = missing.HealthStatus == FileHealthStatus.NotRead,
				OldHash = missing.PreHash ?? string.Empty,
				IsPending = false
			});
		}
	}

	/// <summary>
	/// 候補パスのうち既に DB に登録されているパス集合を取得します。
	/// </summary>
	private static async Task<HashSet<string>> FetchExistingDbPathsAsync(
		MediaDeckDbContext db,
		List<string> paths,
		CancellationToken cancellationToken) {
		var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var chunk in paths.Chunk(500)) {
			var chunkList = chunk.ToList();
			var existing = await db.MediaItems
				.AsNoTracking()
				.Where(m => chunkList.Contains(m.FilePath))
				.Select(m => m.FilePath)
				.ToListAsync(cancellationToken)
				.ConfigureAwait(false);
			foreach (var path in existing) {
				result.Add(FileChangePathUtility.NormalizePath(path));
			}
		}
		return result;
	}

	/// <summary>
	/// 対象拡張子およびグループ化ルート設定の現在値をスナップショットとして取得します。
	/// </summary>
	/// <returns>取得した設定スナップショット</returns>
	private ConfigSnapshot CaptureConfigSnapshot() {
		// ObservableList の列挙は内部ロック（SyncRoot）で変更と排他されるため、UI スレッドで設定が変更されても
		// 列挙中に例外にはならない。以前のように例外を捕捉して再試行する必要はない
		var targetExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var ext in this._config.ScanConfig.TargetExtensions) {
			var mediaType = ext.MediaType.Value;
			var extValue = ext.Extension.Value;
			if (mediaType is not (MediaType.Unknown or MediaType.FolderGroup)
				&& !string.IsNullOrWhiteSpace(extValue)) {
				targetExtensions.Add(extValue);
			}
		}

		var groupingRoots = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
		foreach (var folder in this._config.FolderManagerConfig.Folders) {
			if (folder.IsGroupingRoot && folder.IncludeSubfolders) {
				var norm = FileChangePathUtility.NormalizePath(folder.FolderPath);
				if (!string.IsNullOrEmpty(norm)) {
					groupingRoots.Add(norm);
				}
			}
		}

		return new ConfigSnapshot(targetExtensions, groupingRoots, new FolderScanScope(this._config.FolderManagerConfig.Folders), this._cloudOnlyFiles.ScanMode);
	}

	/// <summary>
	/// 指定されたファイルパスが設定された対象拡張子に一致するかを判定します。
	/// </summary>
	/// <param name="filePath">判定対象のファイルパス</param>
	/// <param name="configSnapshot">設定スナップショット</param>
	/// <returns>対象拡張子に一致する場合は true</returns>
	private static bool IsTargetFile(string filePath, ConfigSnapshot configSnapshot) {
		var extension = Path.GetExtension(filePath);
		if (string.IsNullOrWhiteSpace(extension)) {
			return false;
		}

		return configSnapshot.TargetExtensions.Contains(extension);
	}

	/// <summary>
	/// 指定されたディレクトリがフォルダグループ化のルート監視フォルダであるかを判定します。
	/// </summary>
	/// <param name="dirPath">判定対象のディレクトリパス</param>
	/// <param name="configSnapshot">設定スナップショット</param>
	/// <returns>グループ化ルートである場合は true</returns>
	private static bool IsGroupingRoot(string dirPath, ConfigSnapshot configSnapshot) {
		var normDir = FileChangePathUtility.NormalizePath(dirPath);
		return !string.IsNullOrEmpty(normDir) && configSnapshot.GroupingRoots.Contains(normDir);
	}

	/// <summary>
	/// 指定されたディレクトリがグループ化ルート監視フォルダの直下ディレクトリであるかを判定します。
	/// </summary>
	/// <param name="dirPath">判定対象のディレクトリパス</param>
	/// <param name="configSnapshot">設定スナップショット</param>
	/// <returns>グループ化ルートの直下ディレクトリである場合は true</returns>
	private static bool IsGroupingRootChildDirectory(string dirPath, ConfigSnapshot configSnapshot) {
		var normDir = FileChangePathUtility.NormalizePath(dirPath);
		var parentDir = Path.GetDirectoryName(normDir);
		if (string.IsNullOrEmpty(parentDir)) {
			return false;
		}

		var normParent = FileChangePathUtility.NormalizePath(parentDir);
		return !string.IsNullOrEmpty(normParent) && configSnapshot.GroupingRoots.Contains(normParent);
	}

	/// <summary>
	/// 移動先のファイルと同じとみなせる消失 DB レコードを検索します。複数ある場合はファイル名が同じものを優先します。
	/// </summary>
	private static MediaItem? FindBestMissingMatch(List<MediaItem> candidates, FileMatchKey newFile) {
		return candidates
			.Where(m => m.MediaType != MediaType.FolderGroup && newFile.IsSameFile(FileMatchKey.FromMediaItem(m)))
			.OrderByDescending(m => newFile.HasSameFileName(m.FilePath))
			.FirstOrDefault();
	}

	/// <summary>
	/// 既存の未処理削除アイテムから、移動先のファイルと同じとみなせる移動元候補を検索します。複数ある場合はファイル名が同じものを優先します。
	/// </summary>
	private static FileChangeItem? FindBestUntouchedDeletedMatch(
		List<FileChangeItem> untouchedItems,
		HashSet<FileChangeItem> alreadyMatched,
		FileMatchKey newFile) {
		return untouchedItems
			.Where(x => !alreadyMatched.Contains(x)
				&& x.ChangeType == FileChangeType.Deleted
				&& x.MediaItemId.HasValue
				&& newFile.IsSameFile(new(x.OldPath, x.FileSize, x.OldHash, x.ModifiedTime, x.IsMatchedWithoutHash)))
			.OrderByDescending(x => newFile.HasSameFileName(x.OldPath))
			.FirstOrDefault();
	}

	/// <summary>
	/// 既存の未処理追加アイテムから、消失したファイルと同じとみなせる移動先候補を検索します。複数ある場合はファイル名が同じものを優先します。
	/// </summary>
	private static FileChangeItem? FindBestUntouchedAddedMatch(
		List<FileChangeItem> untouchedItems,
		HashSet<FileChangeItem> alreadyMatched,
		FileMatchKey missingFile) {
		return untouchedItems
			.Where(x => !alreadyMatched.Contains(x)
				&& x.ChangeType == FileChangeType.Added
				&& !x.MediaItemId.HasValue
				&& missingFile.IsSameFile(new(x.NewPath, x.FileSize, x.NewHash, x.ModifiedTime, x.IsMatchedWithoutHash)))
			.OrderByDescending(x => missingFile.HasSameFileName(x.NewPath))
			.FirstOrDefault();
	}

	/// <summary>
	/// 差分計算に使用する検索対象パスおよび維持アイテム情報をまとめたコンテキストです。
	/// </summary>
	/// <param name="CandidateOldPaths">DB検索候補となる旧パス集合</param>
	/// <param name="CandidateNewPaths">ディスク走査候補となる新パス集合</param>
	/// <param name="ExistingByOldPath">既存の移動・リネーム未処理アイテム辞書</param>
	/// <param name="ExistingDeletedIds">既に前バッチで削除扱いとなっているメディアアイテムID集合</param>
	/// <param name="UntouchedMediaItemIds">今回の評価対象外として維持するメディアアイテムID集合</param>
	/// <param name="UntouchedNewPaths">今回の評価対象外として除外する新パス集合</param>
	private sealed record ReconcileSearchContext(
		HashSet<string> CandidateOldPaths,
		HashSet<string> CandidateNewPaths,
		Dictionary<string, FileChangeItem> ExistingByOldPath,
		HashSet<long> ExistingDeletedIds,
		HashSet<long> UntouchedMediaItemIds,
		HashSet<string> UntouchedNewPaths);

	/// <summary>
	/// 1回の差分計算で使用する対象拡張子およびグループ化ルート設定のスナップショットです。
	/// </summary>
	/// <param name="TargetExtensions">監視対象となる拡張子集合</param>
	/// <param name="GroupingRoots">正規化済みのグループ化ルートディレクトリ集合</param>
	/// <param name="ScanScope">登録フォルダーの設定で対象から外したサブフォルダーの判定</param>
	/// <param name="CloudOnlyFileScanMode">クラウドにしかないファイルの扱い</param>
	private sealed record ConfigSnapshot(
		HashSet<string> TargetExtensions,
		HashSet<string> GroupingRoots,
		FolderScanScope ScanScope,
		CloudOnlyFileScanMode CloudOnlyFileScanMode);

	/// <summary>
	/// リネーム履歴の時系列リプレイ中に各 DB レコードの現在パスと上書き消失状態を追跡するクラスです。
	/// </summary>
	private sealed class ReplayTrackState {
		/// <summary>
		/// <see cref="ReplayTrackState"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		/// <param name="originalDbPath">DB 上の元の正規化パス</param>
		/// <param name="currentPath">リプレイ開始時点の現在パス</param>
		/// <param name="isOverwrittenOrDeleted">既に上書き消失または削除済みであるかどうか</param>
		public ReplayTrackState(string originalDbPath, string currentPath, bool isOverwrittenOrDeleted) {
			this.OriginalDbPath = originalDbPath;
			this.CurrentPath = currentPath;
			this.IsOverwrittenOrDeleted = isOverwrittenOrDeleted;
		}

		/// <summary>
		/// DB 上の元の正規化パス
		/// </summary>
		public string OriginalDbPath {
			get;
		}

		/// <summary>
		/// リプレイ途中の現在パス
		/// </summary>
		public string CurrentPath {
			get;
			set;
		}

		/// <summary>
		/// 既に上書き消失または削除済みとして以降のリネーム適用を打ち切ったかどうか
		/// </summary>
		public bool IsOverwrittenOrDeleted {
			get;
			set;
		}
	}

	/// <summary>
	/// 影響範囲の DB レコードに対する分類結果を保持します。
	/// </summary>
	/// <param name="ReconciledItems">確定した変更アイテム一覧</param>
	/// <param name="MissingDbItems">ディスク上で見つからなかった消失 DB レコード一覧</param>
	/// <param name="RetryPaths">I/O ロック等で再試行が必要なパス一覧</param>
	/// <param name="RetryRenames">再試行時に引き継ぐリネーム操作一覧</param>
	/// <param name="EvaluatedDbPaths">既に評価済みの DB 正規化パス集合</param>
	/// <param name="ReanalyzeTargets">再解析が必要なファイルの一覧</param>
	/// <param name="CloudOnlyChanges">中身がクラウドにしかないかどうかが変わったファイルの一覧</param>
	private sealed record DbClassificationResult(
		List<FileChangeItem> ReconciledItems,
		List<MediaItem> MissingDbItems,
		List<string> RetryPaths,
		List<RenameOperation> RetryRenames,
		HashSet<string> EvaluatedDbPaths,
		List<(long MediaItemId, string FilePath)> ReanalyzeTargets,
		List<CloudOnlyChange> CloudOnlyChanges);

	/// <summary>
	/// 未登録ファイルとクロスバッチ移動の評価結果を保持します。
	/// </summary>
	/// <param name="UpgradedUntouchedItems">Moved へ昇格した既存アイテムの置換ペア一覧</param>
	/// <param name="MatchedUntouchedItems">既にペアリング消費された既存未処理アイテム集合</param>
	private sealed record AddedEvaluationResult(
		List<(FileChangeItem OldItem, FileChangeItem NewItem)> UpgradedUntouchedItems,
		HashSet<FileChangeItem> MatchedUntouchedItems);
}