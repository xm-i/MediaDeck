using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.FolderManager;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services;
using MediaDeck.Core.Services.BackgroundWorkers;

using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// メディアファイルの登録キューおよびフォルダー走査を管理するサービスです。
/// </summary>
/// <remarks>
/// 登録処理は <see cref="BackgroundWorker{TItem}"/>（同時実行数 1）で、優先度順・同じ優先度の中では投入順に実行します。
/// フォルダーグループは配下ファイルの登録後に処理する必要があるため、同じ優先度で投入順（ファイル → ディレクトリ）を保つことが前提です。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
public class FileRegistrar : ServiceBase {
	private static readonly TimeSpan[] DefaultSharingViolationRetryDelays = [
		TimeSpan.FromMilliseconds(500),
		TimeSpan.FromMilliseconds(1000),
		TimeSpan.FromMilliseconds(2000),
	];

	private readonly IMediaItemOperator[] _fileOperators;
	/// <summary>
	/// 登録待ちのファイルと、そのファイルを残件数に数えているフォルダー。
	/// 入れ子の登録フォルダーでは同じファイルを親と子の両方が数えるが、登録キューでは 1 件にまとめられるため、
	/// 1 回の登録完了で両方の残件数を減らせるようにフォルダーを複数保持する。<see cref="_fileToFolderLock"/> で保護する。
	/// 残件数が合わなくならないよう、キーは登録キューの重複の判定（<see cref="RegistrationRequestComparer"/>）と同じ規則で比べる。
	/// </summary>
	private readonly Dictionary<string, HashSet<FolderModel>> _fileToFolderMap = new(SqliteNoCaseComparer.Instance);
	private readonly Lock _fileToFolderLock = new();
	private readonly Dictionary<RegistrationRequest, List<TaskCompletionSource<MediaItem?>>> _pendingWaiters = new(RegistrationRequestComparer.Instance);
	private readonly Lock _waiterLock = new();
	/// <summary>最後に待機タスクへ結果を返した要求（<see cref="_waiterLock"/> で保護します）。</summary>
	private RegistrationRequest? _settledRequest;
	private readonly ILogger<FileRegistrar> _logger;
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly IFileReadProblemReporter? _problemReporter;
	private readonly IDbContextFactory<MediaDeckDbContext>? _dbFactory;
	private readonly TimeSpan[] _sharingViolationRetryDelays;
	private readonly CloudOnlyFilePolicy _cloudOnlyFiles;
	private readonly BackgroundWorker<RegistrationRequest> _worker;

	/// <summary>
	/// ファイル登録ワーカー
	/// </summary>
	public IBackgroundWorker Worker {
		get {
			return this._worker;
		}
	}

	/// <summary>
	/// 設定モデル
	/// </summary>
	public ConfigModel Config {
		get;
	}

	/// <summary>
	/// FileRegistrarクラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="config">設定モデル</param>
	/// <param name="logger">ロガー</param>
	/// <param name="mediaItemTypeService">メディアアイテム種別サービス</param>
	/// <param name="priorityGate">優先度制御の関所（省略時は優先度制御なし）</param>
	/// <param name="problemReporter">登録に失敗したファイルを利用者へ知らせるサービス（省略時は通知しない）</param>
	/// <param name="dbFactory">登録済みのパスを調べる DB コンテキストのファクトリ（省略時はスキャンで登録済みのパスを除かない）</param>
	/// <param name="cloudOnlyFiles">クラウドにしかないファイルの扱いを決めるクラス（省略時は設定から作る）</param>
	public FileRegistrar(ConfigModel config, ILogger<FileRegistrar> logger, IMediaItemTypeService mediaItemTypeService, BackgroundWorkPriorityGate? priorityGate = null, IFileReadProblemReporter? problemReporter = null, IDbContextFactory<MediaDeckDbContext>? dbFactory = null, CloudOnlyFilePolicy? cloudOnlyFiles = null)
		: this(config, logger, mediaItemTypeService, priorityGate, problemReporter, DefaultSharingViolationRetryDelays, dbFactory, cloudOnlyFiles) {
	}

	/// <summary>
	/// 共有違反時のリトライ待機時間を指定して FileRegistrar クラスの新しいインスタンスを初期化します（テスト用）。
	/// </summary>
	/// <param name="config">設定モデル</param>
	/// <param name="logger">ロガー</param>
	/// <param name="mediaItemTypeService">メディアアイテム種別サービス</param>
	/// <param name="priorityGate">優先度制御の関所</param>
	/// <param name="problemReporter">登録に失敗したファイルを利用者へ知らせるサービス</param>
	/// <param name="sharingViolationRetryDelays">共有違反時のリトライ待機時間配列</param>
	/// <param name="dbFactory">登録済みのパスを調べる DB コンテキストのファクトリ</param>
	/// <param name="cloudOnlyFiles">クラウドにしかないファイルの扱いを決めるクラス</param>
	internal FileRegistrar(ConfigModel config, ILogger<FileRegistrar> logger, IMediaItemTypeService mediaItemTypeService, BackgroundWorkPriorityGate? priorityGate, IFileReadProblemReporter? problemReporter, TimeSpan[] sharingViolationRetryDelays, IDbContextFactory<MediaDeckDbContext>? dbFactory = null, CloudOnlyFilePolicy? cloudOnlyFiles = null) {
		this.Config = config;
		this._logger = logger;
		this._mediaItemTypeService = mediaItemTypeService;
		this._problemReporter = problemReporter;
		this._sharingViolationRetryDelays = sharingViolationRetryDelays;
		this._dbFactory = dbFactory;
		this._cloudOnlyFiles = cloudOnlyFiles ?? new CloudOnlyFilePolicy(config);
		this._fileOperators = mediaItemTypeService.CreateMediaItemOperators();
		this._worker = new BackgroundWorker<RegistrationRequest>(
			"FileRegistration",
			logger,
			this.ProcessRequestAsync,
			new BackgroundWorkerOptions<RegistrationRequest> {
				// フォルダーグループを配下ファイルの後に登録するため、投入順を保つ並行数 1 が前提
				MaxConcurrency = BackgroundLaneSettings.RegistrationConcurrency,
				Priority = BackgroundLaneSettings.RegistrationPriority,
				PriorityGate = priorityGate,
				// 同一パスの多重登録を防ぐ
				DeduplicatePendingItems = true,
				ItemComparer = RegistrationRequestComparer.Instance,
				OnItemFinished = this.OnRegistrationFinished,
			}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ファイルパスを登録キューに追加します。
	/// </summary>
	/// <param name="filePath">追加するファイルパス</param>
	/// <param name="priority">登録の優先度</param>
	public void Enqueue(string filePath, BackgroundItemPriority priority = BackgroundItemPriority.Normal) {
		this._worker.Enqueue(new RegistrationRequest(filePath, null), priority);
	}

	/// <summary>
	/// 複数のファイルパスを、順序を保ったまま一括で登録キューに追加します。
	/// </summary>
	/// <remarks>
	/// 同じ優先度の中では投入順に登録します。フォルダーグループは配下のファイルより後に渡してください。
	/// </remarks>
	/// <param name="filePaths">追加するファイルパス一覧</param>
	/// <param name="priority">登録の優先度</param>
	public void EnqueueRange(IEnumerable<string> filePaths, BackgroundItemPriority priority = BackgroundItemPriority.Normal) {
		this._worker.EnqueueRange(filePaths.Select(p => new RegistrationRequest(p, null)), priority);
	}

	/// <summary>
	/// 指定された既存メディアアイテムの再解析を登録キューに追加します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムID</param>
	/// <param name="filePath">ファイルパス</param>
	/// <param name="priority">登録の優先度</param>
	public void EnqueueReanalyze(long mediaItemId, string filePath, BackgroundItemPriority priority = BackgroundItemPriority.Normal) {
		this._worker.Enqueue(new RegistrationRequest(filePath, mediaItemId), priority);
	}

	/// <summary>
	/// 複数の既存メディアアイテムの再解析を一括で登録キューに追加します。
	/// </summary>
	/// <param name="items">メディアアイテムIDとファイルパスの組一覧</param>
	/// <param name="priority">登録の優先度</param>
	public void EnqueueReanalyzeRange(IEnumerable<(long Id, string FilePath)> items, BackgroundItemPriority priority = BackgroundItemPriority.Normal) {
		this._worker.EnqueueRange(items.Select(x => new RegistrationRequest(x.FilePath, x.Id)), priority);
	}

	/// <summary>
	/// 指定された既存メディアアイテムの再解析をキューに追加し、完了まで待機します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムID</param>
	/// <param name="filePath">ファイルパス</param>
	/// <param name="mediaType">登録されているメディア種別</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>更新されたメディアアイテム。対象が存在しない場合は <c>null</c></returns>
	public async Task<MediaItem?> ReanalyzeAndWaitAsync(long mediaItemId, string filePath, MediaType mediaType, CancellationToken ct = default) {
		ct.ThrowIfCancellationRequested();
		var request = new RegistrationRequest(filePath, mediaItemId, mediaType);
		var tcs = new TaskCompletionSource<MediaItem?>(TaskCreationOptions.RunContinuationsAsynchronously);

		lock (this._waiterLock) {
			ObjectDisposedException.ThrowIf(this.DisposeState != DisposeState.NotDisposed, this);
			if (!this._pendingWaiters.TryGetValue(request, out var list)) {
				list = [];
				this._pendingWaiters[request] = list;
			}
			list.Add(tcs);
		}

		this._worker.Enqueue(request, BackgroundItemPriority.Interactive);

		using var ctr = ct.Register(() => {
			lock (this._waiterLock) {
				if (this._pendingWaiters.TryGetValue(request, out var list)) {
					list.Remove(tcs);
					if (list.Count == 0) {
						this._pendingWaiters.Remove(request);
					}
				}
			}
			tcs.TrySetCanceled(ct);
		});

		return await tcs.Task.ConfigureAwait(false);
	}

	/// <summary>
	/// 指定されたフォルダーを非同期で走査し、検出されたメディアファイルを登録キューに追加します。
	/// 前に「未読み込み」で登録したファイルも、ダウンロードせずに読めるようになったか、ダウンロードしてよい設定であれば、読み込むために追加します。
	/// </summary>
	/// <param name="folder">スキャン対象のフォルダーモデル</param>
	public async Task ScanFolderAsync(FolderModel folder) {
		folder.IsScanning.Value = true;
		folder.RemainingCount.Value = 0;
		folder.TotalCount.Value = 0;
		var enqueued = false;

		try {
			var files = await Task.Run(() => {
				var rule = new FolderScanRule(folder);
				var targets = rule
					.EnumerateFiles()
					.Where(x => this._mediaItemTypeService.IsTargetPath(x))
					.ToList();

				if (folder.IsGroupingRoot) {
					targets.AddRange(rule.EnumerateSubfolders());
				}

				// 大文字と小文字を区別する設定のフォルダーには、違いがそれだけのファイルが並ぶことがある。DB の一意制約で同じとみなされるものだけをまとめる
				return targets
					.Distinct(SqliteNoCaseComparer.Instance)
					.ToList();
			}).ConfigureAwait(false);

			var unregistered = await this.ExcludeRegisteredPathsAsync(files, folder.FolderPath).ConfigureAwait(false);
			var excludedCount = 0;
			if (this._cloudOnlyFiles.ScanMode == CloudOnlyFileScanMode.Exclude) {
				excludedCount = await Task.Run(() => unregistered.RemoveAll(this._cloudOnlyFiles.IsCloudOnly)).ConfigureAwait(false);
			}
			var rereadTargets = await this.FindRereadTargetsAsync(files, folder.FolderPath).ConfigureAwait(false);
			lock (this._fileToFolderLock) {
				folder.TotalCount.Value = files.Count - excludedCount;
				folder.RemainingCount.Value = unregistered.Count;
				// 前のスキャンの登録が残っているうちに始めた場合、列挙している間に前の分が終わって表示が消えていることがある
				folder.IsScanning.Value = unregistered.Count > 0;
				foreach (var file in unregistered) {
					if (!this._fileToFolderMap.TryGetValue(file, out var folders)) {
						folders = [];
						this._fileToFolderMap[file] = folders;
					}
					folders.Add(folder);
				}
			}

			// 一括スキャンは件数が多いため、ファイル変更の反映など後から来た登録を先に処理できるよう低い優先度で投入する
			// 新しいフォルダーグループのサムネイルに使えるよう、未読み込みのファイルを先に読む
			this.EnqueueReanalyzeRange(rereadTargets.Files, BackgroundLaneSettings.ScanRegistrationItemPriority);
			this.EnqueueRange(unregistered, BackgroundLaneSettings.ScanRegistrationItemPriority);
			this.EnqueueReanalyzeRange(rereadTargets.FolderGroups, BackgroundLaneSettings.ScanRegistrationItemPriority);
			enqueued = true;
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to scan folder: {FolderPath}", folder.FolderPath);
			throw;
		} finally {
			if (!enqueued) {
				folder.IsScanning.Value = false;
			}
		}
	}

	/// <summary>
	/// 登録済みのパスを除きます。
	/// 1 件ずつデータベースで確かめるより速く、また大文字と小文字だけが違うパス（アプリの終了中に名前の大文字と小文字を変えた場合など）で、同じファイルを二重に登録しないようにします。
	/// 大文字と小文字だけが違うファイルが両方ある場合（Windows の設定で区別するようにしたフォルダー）は、別のファイルとして残します。
	/// </summary>
	/// <param name="paths">対象のパス。</param>
	/// <param name="folderPath">スキャンするフォルダーのパス。</param>
	/// <returns>まだ登録されていないパス。</returns>
	private async Task<List<string>> ExcludeRegisteredPathsAsync(List<string> paths, string folderPath) {
		if (this._dbFactory is null || paths.Count == 0) {
			return paths;
		}
		await using var db = await this._dbFactory.CreateDbContextAsync().ConfigureAwait(false);
		var registered = await db.MediaItems
			.Where(x => x.FilePath.StartsWith(folderPath))
			.Select(x => x.FilePath)
			.ToListAsync()
			.ConfigureAwait(false);
		var registeredSet = registered.ToHashSet(SqliteNoCaseComparer.Instance);
		var existingSet = paths.ToHashSet(SqliteNoCaseComparer.Instance);
		// 登録済みの名前のファイルが見つからないときだけ、名前の大文字と小文字が変わった同じファイルとみなす
		var renamedSet = registered.Where(x => !existingSet.Contains(x)).ToHashSet(StringComparer.OrdinalIgnoreCase);
		return paths.Where(x => !registeredSet.Contains(x) && !renamedSet.Contains(x)).ToList();
	}

	/// <summary>
	/// 登録済みのもののうち、読み直すものを探します。
	/// 「未読み込み」のファイルのうち今なら読んでよいものと、中のファイルが未読み込みだったためにサムネイルを作れなかったフォルダーグループが対象です。
	/// </summary>
	/// <param name="paths">スキャンで見つかったパス。</param>
	/// <param name="folderPath">スキャンするフォルダーのパス。</param>
	/// <returns>読み直すファイルとフォルダーグループ。</returns>
	private async Task<RereadTargets> FindRereadTargetsAsync(List<string> paths, string folderPath) {
		if (this._dbFactory is null || paths.Count == 0) {
			return new([], []);
		}
		await using var db = await this._dbFactory.CreateDbContextAsync().ConfigureAwait(false);
		var unreadFiles = await db.MediaItems
			.Where(x => x.HealthStatus == FileHealthStatus.NotRead && x.FilePath.StartsWith(folderPath))
			.Select(x => new { x.MediaItemId, x.FilePath })
			.ToListAsync()
			.ConfigureAwait(false);
		var folderGroups = await db.MediaItems
			.Where(x => x.MediaType == MediaType.FolderGroup && x.ThumbnailFileName == null && x.FilePath.StartsWith(folderPath))
			.Select(x => new { x.MediaItemId, x.FilePath })
			.ToListAsync()
			.ConfigureAwait(false);
		if (unreadFiles.Count == 0 && folderGroups.Count == 0) {
			return new([], []);
		}

		var existingSet = paths.ToHashSet(SqliteNoCaseComparer.Instance);
		var files = await Task.Run(() => unreadFiles
			.Where(x => existingSet.Contains(x.FilePath) && this._cloudOnlyFiles.CanReadInBackground(x.FilePath))
			.Select(x => (x.MediaItemId, x.FilePath))
			.ToList()).ConfigureAwait(false);
		if (folderGroups.Count == 0) {
			return new(files, []);
		}

		// サムネイルの元になるファイルがあるか、これから読むファイルがあるフォルダーグループだけを対象にする
		var directories = await db.MediaItems
			.Where(x => x.MediaType != MediaType.FolderGroup && x.ThumbnailFileName != null && x.FilePath.StartsWith(folderPath))
			.Select(x => x.DirectoryPath)
			.Distinct()
			.ToListAsync()
			.ConfigureAwait(false);
		var readableFolders = new HashSet<string>(SqliteNoCaseComparer.Instance);
		foreach (var directory in directories.Concat(files.Select(x => Path.GetDirectoryName(x.FilePath)))) {
			for (var current = directory; !string.IsNullOrEmpty(current) && readableFolders.Add(current); current = Path.GetDirectoryName(current)) {
			}
		}
		return new(
			files,
			folderGroups
				.Where(x => existingSet.Contains(x.FilePath) && readableFolders.Contains(x.FilePath))
				.Select(x => (x.MediaItemId, x.FilePath))
				.ToList());
	}

	/// <summary>
	/// キューから取り出した 1 件のリクエスト（新規登録または再解析）を処理します。
	/// </summary>
	/// <param name="request">処理リクエスト</param>
	/// <param name="ct">キャンセルトークン</param>
	private async Task ProcessRequestAsync(RegistrationRequest request, CancellationToken ct) {
		try {
			await this.ProcessRequestCoreAsync(request, ct).ConfigureAwait(false);
		} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
			this.CancelWaiters(request, ct);
			throw;
		} catch (Exception ex) {
			this.FailWaiters(request, ex);
			throw;
		}
	}

	/// <summary>
	/// 登録または再解析を行い、待機タスクへ結果を返します。
	/// </summary>
	/// <param name="request">処理する要求。</param>
	/// <param name="ct">キャンセルトークン。</param>
	private async Task ProcessRequestCoreAsync(RegistrationRequest request, CancellationToken ct) {
		ct.ThrowIfCancellationRequested();
		// 種別が分かっている登録済みのアイテムは、パスから判定し直さない。無くなったフォルダーは、パスだけではフォルダーグループだと分からない
		var mediaType = request.MediaType ?? this._mediaItemTypeService.GetMediaItemFactory(request.FilePath).MediaType;
		if (mediaType == MediaType.Unknown) {
			this.CompleteWaiters(request, null);
			return;
		}

		var fileOperator = this._fileOperators.First(x => x.TargetMediaType == mediaType);
		if (request.ReanalyzeMediaItemId is { } mediaItemId) {
			var updated = await this.ReanalyzeItemCoreAsync(fileOperator, mediaItemId, request.FilePath, ct).ConfigureAwait(false);
			if (updated != null) {
				FileNotifications.FileReanalyzed.OnNext(updated);
			}
			this.CompleteWaiters(request, updated);
			if (updated != null) {
				FileNotifications.FilesChanged.OnNext(Unit.Default);
			}
			return;
		}

		await this.RegisterNewFileCoreAsync(fileOperator, request.FilePath, ct).ConfigureAwait(false);
		this.CompleteWaiters(request, null);
	}

	/// <summary>
	/// 新規ファイルをメディアアイテムとして登録します。共有違反時は短時間リトライし、
	/// それでも読み込めない場合はエラー状態として DB にフォールバック登録します。
	/// クラウドにしかないファイルは、ダウンロードしてよい設定でダウンロードできた場合を除き、中身を読まずに「未読み込み」として登録します。
	/// </summary>
	/// <param name="fileOperator">対象メディア種別のオペレーター</param>
	/// <param name="filePath">登録するファイルパス</param>
	/// <param name="ct">キャンセルトークン</param>
	private async Task RegisterNewFileCoreAsync(IMediaItemOperator fileOperator, string filePath, CancellationToken ct) {
		if (this._cloudOnlyFiles.IsCloudOnly(filePath)
			&& (!this._cloudOnlyFiles.CanDownloadInBackground || await this.TryDownloadAsync(filePath, ct).ConfigureAwait(false) is not null)) {
			await this.RegisterUnreadFileAsync(fileOperator, filePath, ct).ConfigureAwait(false);
			return;
		}

		Exception? lastError = null;
		for (var attempt = 0; attempt <= this._sharingViolationRetryDelays.Length; attempt++) {
			ct.ThrowIfCancellationRequested();
			try {
				// 応答しない外部プロセス（ffprobe など）で登録レーンが止まらないよう、停止要求を各オペレーターへ伝える
				var mf = await fileOperator.RegisterMediaItemAsync(filePath, ct).ConfigureAwait(false);
				if (mf is { } mf2) {
					FileNotifications.FileRegistered.OnNext(mf2);
				}
				return;
			} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
				throw;
			} catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) {
				// 登録待ちの間に消えたファイルは、ファイル変更の監視で別途扱われるため通知・エラー登録しない
				this._logger.LogWarning(ex, "File not found while registering: {FilePath}", filePath);
				return;
			} catch (Exception ex) {
				lastError = ex;
				var isSharingViolation = FileLockUtility.IsSharingViolation(ex) || FileLockUtility.IsLockedForWrite(filePath);
				if (isSharingViolation && attempt < this._sharingViolationRetryDelays.Length) {
					var delay = this._sharingViolationRetryDelays[attempt];
					this._logger.LogDebug(ex, "Sharing violation while registering {FilePath}; retrying in {DelayMs}ms (attempt {Attempt})", filePath, delay.TotalMilliseconds, attempt + 1);
					await Task.Delay(delay, ct).ConfigureAwait(false);
					continue;
				}
				break;
			}
		}

		if (lastError == null) {
			return;
		}

		this._logger.LogError(lastError, "Failed to register file. Falling back to error registration: {FilePath}", filePath);
		try {
			var fallbackItem = await fileOperator.RegisterFallbackErrorItemAsync(filePath, lastError, ct).ConfigureAwait(false);
			if (fallbackItem != null) {
				FileNotifications.FileRegistered.OnNext(fallbackItem);
				this._problemReporter?.ReportUnreadable(filePath);
			}
		} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
			throw;
		} catch (Exception fallbackEx) {
			this._logger.LogError(fallbackEx, "Failed to register fallback error item for file: {FilePath}", filePath);
			this._problemReporter?.ReportRegistrationFailed(filePath);
		}
	}

	/// <summary>
	/// クラウドにしかないファイルを、中身を読まずに「未読み込み」として登録します。
	/// </summary>
	/// <param name="fileOperator">対象メディア種別のオペレーター</param>
	/// <param name="filePath">登録するファイルパス</param>
	/// <param name="ct">キャンセルトークン</param>
	private async Task RegisterUnreadFileAsync(IMediaItemOperator fileOperator, string filePath, CancellationToken ct) {
		try {
			if (await fileOperator.RegisterUnreadItemAsync(filePath, ct).ConfigureAwait(false) is { } item) {
				FileNotifications.FileRegistered.OnNext(item);
			}
		} catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested) {
			this._logger.LogError(ex, "Failed to register cloud-only file: {FilePath}", filePath);
			this._problemReporter?.ReportRegistrationFailed(filePath);
		}
	}

	/// <summary>
	/// クラウドにしかないファイルをダウンロードします。
	/// </summary>
	/// <param name="filePath">ファイルのパス</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>ダウンロードできなかった場合（OneDrive が止まっている、ネットワークにつながっていないなど）は、その例外。できた場合は <c>null</c></returns>
	private async Task<Exception?> TryDownloadAsync(string filePath, CancellationToken ct) {
		try {
			await this._cloudOnlyFiles.DownloadIfCloudOnlyAsync(filePath, ct).ConfigureAwait(false);
			return null;
		} catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException) {
			// 消えたファイルは、続きの処理がそれぞれの決まりで扱う
			return null;
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "Failed to download cloud-only file: {FilePath}", filePath);
			return ex;
		}
	}

	/// <summary>
	/// 既存メディアアイテムを再解析します。共有違反時は短時間リトライし、上限超過時はエラー状態として記録します。
	/// クラウドにしかないファイルは、先にダウンロードします。ダウンロードできない場合は、読み込みエラーにはしません。
	/// </summary>
	/// <param name="fileOperator">対象メディア種別のオペレーター</param>
	/// <param name="mediaItemId">メディアアイテムID</param>
	/// <param name="filePath">ファイルパス</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>更新されたメディアアイテム</returns>
	private async Task<MediaItem?> ReanalyzeItemCoreAsync(IMediaItemOperator fileOperator, long mediaItemId, string filePath, CancellationToken ct) {
		if (await this.TryDownloadAsync(filePath, ct).ConfigureAwait(false) is { } downloadError) {
			return await fileOperator.MarkDownloadFailedAsync(mediaItemId, downloadError, ct).ConfigureAwait(false);
		}

		Exception? lastSharingError = null;
		for (var attempt = 0; attempt <= this._sharingViolationRetryDelays.Length; attempt++) {
			ct.ThrowIfCancellationRequested();
			try {
				return await fileOperator.ReanalyzeMediaItemAsync(mediaItemId, ct).ConfigureAwait(false);
			} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
				throw;
			} catch (Exception ex) when (FileLockUtility.IsSharingViolation(ex)) {
				lastSharingError = ex;
				if (attempt < this._sharingViolationRetryDelays.Length) {
					var delay = this._sharingViolationRetryDelays[attempt];
					this._logger.LogDebug(ex, "Sharing violation while reanalyzing {FilePath}; retrying in {DelayMs}ms (attempt {Attempt})", filePath, delay.TotalMilliseconds, attempt + 1);
					await Task.Delay(delay, ct).ConfigureAwait(false);
					continue;
				}
				break;
			}
		}

		if (lastSharingError != null) {
			this._logger.LogWarning(lastSharingError, "Sharing violation persisted while reanalyzing {FilePath}; marking as ReadError", filePath);
			return await fileOperator.MarkReadErrorAsync(mediaItemId, filePath, lastSharingError, ct).ConfigureAwait(false);
		}

		return null;
	}

	/// <summary>
	/// 待機中のタスクに結果を通知します。
	/// </summary>
	private void CompleteWaiters(RegistrationRequest request, MediaItem? result) {
		var waiters = this.TakeWaiters(request);
		if (waiters == null) {
			return;
		}
		foreach (var tcs in waiters) {
			tcs.TrySetResult(result);
		}
	}

	/// <summary>
	/// 待機中のタスクにキャンセルを通知します。
	/// </summary>
	private void CancelWaiters(RegistrationRequest request, CancellationToken ct) {
		var waiters = this.TakeWaiters(request);
		if (waiters == null) {
			return;
		}
		foreach (var tcs in waiters) {
			tcs.TrySetCanceled(ct);
		}
	}

	/// <summary>
	/// 待機中のタスクに例外を通知します。
	/// </summary>
	private void FailWaiters(RegistrationRequest request, Exception ex) {
		var waiters = this.TakeWaiters(request);
		if (waiters == null) {
			return;
		}
		foreach (var tcs in waiters) {
			tcs.TrySetException(ex);
		}
	}

	/// <summary>
	/// 要求の待機タスクへ、結果を返し終えているかどうかを取得します。
	/// </summary>
	/// <param name="request">確かめる要求。</param>
	/// <returns>返し終えている場合は <c>true</c>。</returns>
	private bool IsSettled(RegistrationRequest request) {
		lock (this._waiterLock) {
			// パスが同じ別の要求と区別するため、参照で比べる
			return ReferenceEquals(this._settledRequest, request);
		}
	}

	/// <summary>
	/// 指定リクエストの待機リストを取り出します。
	/// </summary>
	private List<TaskCompletionSource<MediaItem?>>? TakeWaiters(RegistrationRequest request) {
		lock (this._waiterLock) {
			this._settledRequest = request;
			if (this._pendingWaiters.Remove(request, out var list)) {
				return list;
			}
			return null;
		}
	}

	/// <summary>
	/// 登録処理（成功・失敗・キャンセルを問わず）が終わったファイルについて、フォルダー単位の残件数を更新します。
	/// </summary>
	/// <param name="request">処理が終わったリクエスト</param>
	private void OnRegistrationFinished(RegistrationRequest request) {
		// キャンセル等で未完了のまま終了した待機タスクがあれば取り残さない
		// 結果を返し終えた要求では何もしない。返したあとに同じ対象の再解析が頼まれていると、その待機タスクを取り消してしまう
		if (!this.IsSettled(request)) {
			this.CancelWaiters(request, CancellationToken.None);
		}

		if (request.ReanalyzeMediaItemId.HasValue) {
			return;
		}

		lock (this._fileToFolderLock) {
			if (!this._fileToFolderMap.Remove(request.FilePath, out var folders)) {
				return;
			}
			foreach (var folder in folders) {
				folder.RemainingCount.Value--;
				if (folder.RemainingCount.Value <= 0) {
					folder.IsScanning.Value = false;
				}
			}
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			List<TaskCompletionSource<MediaItem?>> remaining = [];
			lock (this._waiterLock) {
				foreach (var list in this._pendingWaiters.Values) {
					remaining.AddRange(list);
				}
				this._pendingWaiters.Clear();
			}
			foreach (var tcs in remaining) {
				tcs.TrySetCanceled();
			}
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// スキャンで読み直す、登録済みのものの一覧です。
	/// </summary>
	/// <param name="Files">未読み込みのファイルの ID とパス</param>
	/// <param name="FolderGroups">サムネイルのないフォルダーグループの ID とパス</param>
	private sealed record RereadTargets(List<(long Id, string FilePath)> Files, List<(long Id, string FilePath)> FolderGroups);

	/// <summary>
	/// 登録または再解析リクエストを表します。
	/// </summary>
	/// <param name="FilePath">対象ファイルパス</param>
	/// <param name="ReanalyzeMediaItemId">再解析対象のメディアアイテム ID（新規登録時は null）</param>
	/// <param name="MediaType">登録されているメディア種別（パスから判定する場合は null）</param>
	private sealed record RegistrationRequest(string FilePath, long? ReanalyzeMediaItemId, MediaType? MediaType = null);

	/// <summary>
	/// <see cref="RegistrationRequest"/> の重複判定用比較器です。
	/// パスは DB の一意制約と同じ規則で比べ、制約で別のものとして扱われるファイルを 1 件にまとめないようにします。
	/// </summary>
	private sealed class RegistrationRequestComparer : IEqualityComparer<RegistrationRequest> {
		public static readonly RegistrationRequestComparer Instance = new();

		public bool Equals(RegistrationRequest? x, RegistrationRequest? y) {
			if (ReferenceEquals(x, y)) {
				return true;
			}
			if (x is null || y is null) {
				return false;
			}
			return x.ReanalyzeMediaItemId == y.ReanalyzeMediaItemId
				&& SqliteNoCaseComparer.Instance.Equals(x.FilePath, y.FilePath);
		}

		public int GetHashCode(RegistrationRequest obj) {
			return HashCode.Combine(
				SqliteNoCaseComparer.Instance.GetHashCode(obj.FilePath),
				obj.ReanalyzeMediaItemId);
		}
	}
}