using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;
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
	private readonly IMediaItemOperator[] _fileOperators;
	/// <summary>
	/// 登録待ちのファイルと、そのファイルを残件数に数えているフォルダー。
	/// 入れ子の登録フォルダーでは同じファイルを親と子の両方が数えるが、登録キューでは 1 件にまとめられるため、
	/// 1 回の登録完了で両方の残件数を減らせるようにフォルダーを複数保持する。<see cref="_fileToFolderLock"/> で保護する。
	/// </summary>
	private readonly Dictionary<string, HashSet<FolderModel>> _fileToFolderMap = new(StringComparer.OrdinalIgnoreCase);
	private readonly Lock _fileToFolderLock = new();
	private readonly ILogger<FileRegistrar> _logger;
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly IFileReadProblemReporter? _problemReporter;
	private readonly BackgroundWorker<string> _worker;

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
	public FileRegistrar(ConfigModel config, ILogger<FileRegistrar> logger, IMediaItemTypeService mediaItemTypeService, BackgroundWorkPriorityGate? priorityGate = null, IFileReadProblemReporter? problemReporter = null) {
		this.Config = config;
		this._logger = logger;
		this._mediaItemTypeService = mediaItemTypeService;
		this._problemReporter = problemReporter;
		this._fileOperators = mediaItemTypeService.CreateMediaItemOperators();
		this._worker = new BackgroundWorker<string>(
			"FileRegistration",
			logger,
			this.RegisterFileAsync,
			new BackgroundWorkerOptions<string> {
				// フォルダーグループを配下ファイルの後に登録するため、投入順を保つ並行数 1 が前提
				MaxConcurrency = BackgroundLaneSettings.RegistrationConcurrency,
				Priority = BackgroundLaneSettings.RegistrationPriority,
				PriorityGate = priorityGate,
				// Windows のパスは大文字小文字を区別しないため、同一パスの多重登録を防ぐ
				DeduplicatePendingItems = true,
				ItemComparer = StringComparer.OrdinalIgnoreCase,
				OnItemFinished = this.OnRegistrationFinished,
			}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// ファイルパスを登録キューに追加します。
	/// </summary>
	/// <param name="filePath">追加するファイルパス</param>
	/// <param name="priority">登録の優先度</param>
	public void Enqueue(string filePath, BackgroundItemPriority priority = BackgroundItemPriority.Normal) {
		this._worker.Enqueue(filePath, priority);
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
		this._worker.EnqueueRange(filePaths, priority);
	}

	/// <summary>
	/// 指定されたフォルダーを非同期で走査し、検出されたメディアファイルを登録キューに追加します。
	/// </summary>
	/// <param name="folder">スキャン対象のフォルダーモデル</param>
	public async Task ScanFolderAsync(FolderModel folder) {
		folder.IsScanning.Value = true;
		folder.RemainingCount.Value = 0;
		folder.TotalCount.Value = 0;
		var enqueued = false;

		try {
			var files = await Task.Run(() => {
				var fileEnumOptions = new EnumerationOptions {
					IgnoreInaccessible = true,
					RecurseSubdirectories = true,
				};
				var targets = Directory
					.EnumerateFiles(folder.FolderPath, "*", fileEnumOptions)
					.Where(x => this._mediaItemTypeService.IsTargetPath(x))
					.ToList();

				if (folder.IsGroupingRoot) {
					var dirEnumOptions = new EnumerationOptions {
						IgnoreInaccessible = true,
						RecurseSubdirectories = false,
					};
					targets.AddRange(Directory.EnumerateDirectories(folder.FolderPath, "*", dirEnumOptions));
				}

				return targets
					.Distinct(StringComparer.OrdinalIgnoreCase)
					.ToList();
			}).ConfigureAwait(false);

			folder.RemainingCount.Value = files.Count;
			folder.TotalCount.Value = files.Count;

			if (files.Count == 0) {
				folder.IsScanning.Value = false;
				enqueued = true;
				return;
			}

			lock (this._fileToFolderLock) {
				foreach (var file in files) {
					if (!this._fileToFolderMap.TryGetValue(file, out var folders)) {
						folders = [];
						this._fileToFolderMap[file] = folders;
					}
					folders.Add(folder);
				}
			}

			// 一括スキャンは件数が多いため、ファイル変更の反映など後から来た登録を先に処理できるよう低い優先度で投入する
			this.EnqueueRange(files, BackgroundLaneSettings.ScanRegistrationItemPriority);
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
	/// 1 件のファイルをメディアアイテムとして登録します。
	/// 登録に失敗した場合はログに出力し、画面にも通知します。
	/// </summary>
	/// <param name="filePath">登録するファイルパス</param>
	/// <param name="ct">キャンセルトークン</param>
	private async Task RegisterFileAsync(string filePath, CancellationToken ct) {
		ct.ThrowIfCancellationRequested();
		var mediaItemFactory = this._mediaItemTypeService.GetMediaItemFactory(filePath);
		if (mediaItemFactory.MediaType == MediaType.Unknown) {
			return;
		}

		var fileOperator = this._fileOperators.First(x => x.TargetMediaType == mediaItemFactory.MediaType);
		MediaItem? mf;
		try {
			// 応答しない外部プロセス（ffprobe など）で登録レーンが止まらないよう、停止要求を各オペレーターへ伝える
			mf = await fileOperator.RegisterMediaItemAsync(filePath, ct).ConfigureAwait(false);
		} catch (OperationCanceledException) when (ct.IsCancellationRequested) {
			throw;
		} catch (FileNotFoundException ex) {
			// 登録待ちの間に消えたファイルは、ファイル変更の監視で別途扱われるため通知しない
			this._logger.LogWarning(ex, "File not found while registering: {FilePath}", filePath);
			return;
		} catch (Exception ex) {
			// ログを見ないと失敗に気付けないため、画面にも通知する
			this._logger.LogError(ex, "Failed to register file: {FilePath}", filePath);
			this._problemReporter?.ReportRegistrationFailed(filePath);
			return;
		}
		if (mf is { } mf2) {
			FileNotifications.FileRegistered.OnNext(mf2);
		}
	}

	/// <summary>
	/// 登録処理（成功・失敗・キャンセルを問わず）が終わったファイルについて、フォルダー単位の残件数を更新します。
	/// </summary>
	/// <param name="filePath">処理が終わったファイルパス</param>
	private void OnRegistrationFinished(string filePath) {
		HashSet<FolderModel>? folders;
		lock (this._fileToFolderLock) {
			if (!this._fileToFolderMap.Remove(filePath, out folders)) {
				return;
			}
		}
		foreach (var folder in folders) {
			folder.RemainingCount.Value--;
			if (folder.RemainingCount.Value <= 0) {
				folder.IsScanning.Value = false;
			}
		}
	}
}