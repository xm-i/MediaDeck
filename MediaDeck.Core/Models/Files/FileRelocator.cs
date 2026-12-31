using System.Buffers;
using System.Diagnostics;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.FileChangeMonitor;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// メディアアイテムの実ファイルの名前変更と、登録済みフォルダの中での移動を行うクラス。
/// 変更検知を待たずにすぐ DB のパスを書き換えるため、評価やタグはそのまま引き継がれます。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class FileRelocator {
	/// <summary>一度の問い合わせで確認するパスの件数。</summary>
	private const int PathQueryChunkSize = 500;

	/// <summary>移動したファイルを DB へ反映する間隔。</summary>
	private static readonly TimeSpan MoveBatchDuration = TimeSpan.FromSeconds(1);

	/// <summary>使用中のファイルの移動を試す回数。</summary>
	private const int MoveAttemptCount = 30;

	private static readonly SearchValues<char> InvalidFileNameChars = SearchValues.Create("<>:\"/\\|?*");

	private static readonly HashSet<string> ReservedFileNames = new(
		["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"],
		StringComparer.OrdinalIgnoreCase);

	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly FileChangeMonitorService _fileChangeMonitorService;
	private readonly FolderManagerConfigModel _folderManagerConfig;
	private readonly IOpenFileReleaseService _openFileReleaseService;
	private readonly AppNotificationDispatcher _notificationDispatcher;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<FileRelocator> _logger;

	/// <summary>
	/// <see cref="FileRelocator"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">変更先のパスの登録を確認する DB コンテキストファクトリー。</param>
	/// <param name="fileChangeMonitorService">変更を DB へ反映するファイル変更監視サービス。</param>
	/// <param name="folderManagerConfig">登録済みフォルダの設定。</param>
	/// <param name="openFileReleaseService">アプリ自身が開いているファイルを閉じるサービス。</param>
	/// <param name="notificationDispatcher">通知ディスパッチャー。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <param name="logger">ロガー。</param>
	public FileRelocator(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		FileChangeMonitorService fileChangeMonitorService,
		FolderManagerConfigModel folderManagerConfig,
		IOpenFileReleaseService openFileReleaseService,
		AppNotificationDispatcher notificationDispatcher,
		IStringProvider stringProvider,
		ILogger<FileRelocator> logger) {
		this._dbFactory = dbFactory;
		this._fileChangeMonitorService = fileChangeMonitorService;
		this._folderManagerConfig = folderManagerConfig;
		this._openFileReleaseService = openFileReleaseService;
		this._notificationDispatcher = notificationDispatcher;
		this._stringProvider = stringProvider;
		this._logger = logger;
	}

	/// <summary>
	/// ファイルを移動する処理を取得または設定します（テストで差し替えるため）。
	/// </summary>
	internal Action<string, string> MoveFile {
		get;
		set;
	} = File.Move;

	/// <summary>
	/// 使用中のファイルの移動を、次に試すまで待つ時間を取得または設定します（テストで差し替えるため）。
	/// </summary>
	internal TimeSpan MoveRetryDelay {
		get;
		set;
	} = TimeSpan.FromMilliseconds(100);

	/// <summary>
	/// 登録済みフォルダのパス一覧を取得します。移動先として選べるのはこの中だけです。
	/// </summary>
	public IReadOnlyList<string> RegisteredFolders {
		get {
			return this._folderManagerConfig.Folders
				.Select(x => x.FolderPath)
				.Where(x => !string.IsNullOrWhiteSpace(x))
				.Distinct(StringComparer.OrdinalIgnoreCase)
				.ToArray();
		}
	}

	/// <summary>
	/// 名前変更・移動ができるメディアアイテムかどうかを判定します。
	/// フォルダグループは配下のアイテムのパスもまとめて変わるため対象外です。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>名前変更・移動ができる場合は <c>true</c>。</returns>
	public static bool CanRelocate(MediaType mediaType) {
		return mediaType != MediaType.FolderGroup;
	}

	/// <summary>
	/// ファイル名として使えるかどうかを判定します。Windows のファイル名の規則で判定します。
	/// </summary>
	/// <param name="fileName">拡張子を含むファイル名。</param>
	/// <returns>判定結果。</returns>
	public static FileNameValidationResult ValidateFileName(string? fileName) {
		if (string.IsNullOrWhiteSpace(fileName)) {
			return FileNameValidationResult.Empty;
		}
		if (fileName.AsSpan().IndexOfAny(InvalidFileNameChars) >= 0 || fileName.Any(char.IsControl)) {
			return FileNameValidationResult.InvalidCharacters;
		}
		if (fileName.EndsWith('.') || fileName.EndsWith(' ')) {
			return FileNameValidationResult.InvalidEnding;
		}
		var dotIndex = fileName.IndexOf('.');
		var baseName = (dotIndex >= 0 ? fileName[..dotIndex] : fileName).TrimEnd();
		if (ReservedFileNames.Contains(baseName)) {
			return FileNameValidationResult.Reserved;
		}
		return FileNameValidationResult.Valid;
	}

	/// <summary>
	/// パスが登録済みフォルダのいずれかと同じか、その中にあるかを判定します。
	/// </summary>
	/// <param name="path">判定するパス。</param>
	/// <param name="registeredFolders">登録済みフォルダのパス一覧。</param>
	/// <returns>登録済みフォルダの中にある場合は <c>true</c>。</returns>
	public static bool IsInsideRegisteredFolders(string path, IEnumerable<string> registeredFolders) {
		return registeredFolders.Any(folder => FileChangePathUtility.IsSelfOrDescendant(path, folder));
	}

	/// <summary>
	/// フォルダの直下に、移動先として選べるフォルダがあるかどうかを判定します。
	/// </summary>
	/// <param name="folderPath">親フォルダのパス。</param>
	/// <returns>子フォルダがある場合は <c>true</c>。</returns>
	public static bool HasChildFolders(string folderPath) {
		if (!Directory.Exists(folderPath)) {
			return false;
		}
		try {
			return Directory.EnumerateDirectories(folderPath, "*", CreateChildFolderEnumerationOptions()).Any();
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return false;
		}
	}

	/// <summary>
	/// フォルダの直下にあるフォルダを、名前順に列挙します。隠しフォルダ・システムフォルダと、開けないフォルダは除きます。
	/// </summary>
	/// <param name="folderPath">親フォルダのパス。</param>
	/// <returns>子フォルダのフルパス一覧。</returns>
	public static IReadOnlyList<string> GetChildFolders(string folderPath) {
		if (!Directory.Exists(folderPath)) {
			return [];
		}
		try {
			return Directory.EnumerateDirectories(folderPath, "*", CreateChildFolderEnumerationOptions())
				.Order(StringComparer.CurrentCultureIgnoreCase)
				.ToArray();
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			return [];
		}
	}

	/// <summary>
	/// 子フォルダの列挙条件を作ります。隠しフォルダ・システムフォルダと、開けないフォルダは除きます。
	/// </summary>
	/// <returns>列挙条件。</returns>
	private static EnumerationOptions CreateChildFolderEnumerationOptions() {
		return new EnumerationOptions {
			IgnoreInaccessible = true,
			RecurseSubdirectories = false,
			AttributesToSkip = FileAttributes.Hidden | FileAttributes.System,
		};
	}

	/// <summary>
	/// 実ファイルの名前を変更し、DB のパスも書き換えます。DB へ反映できなかったときは、ファイル名を元に戻して失敗とします。
	/// </summary>
	/// <param name="item">対象のメディアアイテム。</param>
	/// <param name="newFileName">拡張子を含む新しいファイル名。</param>
	/// <returns>結果。</returns>
	public async Task<FileRenameResult> RenameAsync(IMediaItemModel item, string newFileName) {
		if (!CanRelocate(item.MediaType) || ValidateFileName(newFileName) != FileNameValidationResult.Valid) {
			return FileRenameResult.InvalidName;
		}
		var oldPath = item.FilePath;
		var directory = Path.GetDirectoryName(oldPath);
		if (string.IsNullOrEmpty(directory)) {
			return FileRenameResult.SourceNotFound;
		}
		var newPath = Path.Combine(directory, newFileName);
		if (string.Equals(oldPath, newPath, StringComparison.Ordinal)) {
			return FileRenameResult.Unchanged;
		}
		if (!File.Exists(oldPath)) {
			return FileRenameResult.SourceNotFound;
		}
		// 大文字・小文字だけの変更は同じファイルを指すので、既存ファイルとはみなさない
		var isCaseOnlyChange = string.Equals(oldPath, newPath, StringComparison.OrdinalIgnoreCase);
		if (!isCaseOnlyChange && (File.Exists(newPath) || Directory.Exists(newPath))) {
			return FileRenameResult.AlreadyExists;
		}
		// 登録だけが残っていると DB のパスを書き換えられず、実ファイルと食い違うため、ファイルを動かす前に断る
		var registeredItems = await this.GetRegisteredItemsAsync([newPath]).ConfigureAwait(false);
		if (registeredItems.Any(x => x.MediaItemId != item.Id)) {
			return FileRenameResult.AlreadyRegistered;
		}

		await this._openFileReleaseService.ReleaseAsync([oldPath]).ConfigureAwait(false);
		try {
			await Task.Run(() => this.MoveFileWithRetryAsync(oldPath, newPath)).ConfigureAwait(false);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "ファイル名を変更できませんでした。Path={Path}", oldPath);
			return FileRenameResult.Failed;
		}

		if (await this.ApplyOrRevertAsync([CreateChangeItem(item.Id, oldPath, newPath)]).ConfigureAwait(false)) {
			return FileRenameResult.Success;
		}
		return FileRenameResult.Failed;
	}

	/// <summary>
	/// ファイルを移動します。ほかの処理が使用中の場合は、すぐに終わることが多いため、3 秒ほどのあいだ間隔を空けて試し直します。
	/// アプリの裏の処理では、動画の解析とサムネイルの作成に使う ffprobe と ffmpeg が、短い間だけ動画を開きます。
	/// </summary>
	/// <param name="oldPath">移動元のパス。</param>
	/// <param name="newPath">移動先のパス。</param>
	private async Task MoveFileWithRetryAsync(string oldPath, string newPath) {
		for (var attempt = 1; ; attempt++) {
			try {
				this.MoveFile(oldPath, newPath);
				return;
			} catch (IOException ex) when (attempt < MoveAttemptCount && FileLockUtility.IsSharingViolation(ex)) {
				await Task.Delay(this.MoveRetryDelay).ConfigureAwait(false);
				// 待っている間に開かれることも、閉じたときに開いている途中だったものが、あとから開き終わることもある
				await this._openFileReleaseService.ReleaseAsync([oldPath]).ConfigureAwait(false);
			}
		}
	}

	/// <summary>
	/// 動かしたファイルの新しいパスを DB へ反映します。反映できなかったときは、登録と実ファイルが食い違わないように、ファイルを元の場所へ戻します。
	/// </summary>
	/// <param name="changes">動かしたファイルの変更。</param>
	/// <returns>DB へ反映できた場合は <c>true</c>。</returns>
	private async Task<bool> ApplyOrRevertAsync(IReadOnlyList<FileChangeItem> changes) {
		if (await this._fileChangeMonitorService.ApplyChangesAsync(changes, false, isAtomic: true).ConfigureAwait(false)) {
			return true;
		}
		await Task.Run(() => {
			foreach (var change in changes) {
				try {
					SafeFileUtility.MoveWithRetry(change.NewPath!, change.OldPath!);
				} catch (Exception ex) {
					this._logger.LogError(ex, "DB へ反映できなかったファイルを元の場所へ戻せませんでした。Path={Path} OldPath={OldPath}", change.NewPath, change.OldPath);
				}
			}
		}).ConfigureAwait(false);
		return false;
	}

	/// <summary>
	/// 実ファイルを登録済みフォルダの中の別フォルダへ移動し、DB のパスも書き換えて結果を通知します。
	/// 移動先に同じ名前のファイルやその登録があるもの、すでに移動先にあるものは飛ばします。
	/// DB へ反映できなかったときは、ファイルを元の場所へ戻して失敗とします。
	/// </summary>
	/// <param name="items">対象のメディアアイテム。</param>
	/// <param name="destinationFolder">移動先フォルダのパス。</param>
	/// <returns>結果。</returns>
	public async Task<FileMoveResult> MoveAsync(IEnumerable<IMediaItemModel> items, string destinationFolder) {
		var targets = items
			.Where(x => CanRelocate(x.MediaType) && !string.IsNullOrWhiteSpace(x.FilePath))
			.DistinctBy(x => x.Id)
			.ToArray();
		if (targets.Length == 0) {
			return new(0, 0, 0);
		}
		if (!Directory.Exists(destinationFolder) || !IsInsideRegisteredFolders(destinationFolder, this.RegisteredFolders)) {
			this._logger.LogWarning("登録済みフォルダの外へは移動できません。Destination={Destination}", destinationFolder);
			this.Notify(new(0, 0, targets.Length));
			return new(0, 0, targets.Length);
		}

		var registeredItems = await this.GetRegisteredItemsAsync([.. targets.Select(x => GetDestinationPath(x, destinationFolder))]).ConfigureAwait(false);
		var registeredPaths = registeredItems.Select(x => x.FilePath).ToHashSet(StringComparer.OrdinalIgnoreCase);
		await this._openFileReleaseService.ReleaseAsync(targets.Select(x => x.FilePath)).ConfigureAwait(false);
		var movedCount = 0;
		var skippedCount = 0;
		var failedCount = 0;
		var remaining = new Queue<IMediaItemModel>(targets);
		while (remaining.Count > 0) {
			// 別のドライブへの移動は時間がかかる。途中でアプリが終了しても、移動し終えたファイルの登録が古いパスのまま残らないよう、少しずつ反映する
			var (changes, skipped, failed) = await Task.Run(() => this.MoveFilesAsync(remaining, destinationFolder, registeredPaths)).ConfigureAwait(false);
			skippedCount += skipped;
			failedCount += failed;
			if (changes.Count == 0) {
				continue;
			}
			if (!await this.ApplyOrRevertAsync(changes).ConfigureAwait(false)) {
				// 続けても同じように反映できないおそれが高いため、残りは動かさない
				failedCount += changes.Count + remaining.Count;
				break;
			}
			movedCount += changes.Count;
		}

		var result = new FileMoveResult(movedCount, skippedCount, failedCount);
		this.Notify(result);
		return result;
	}

	/// <summary>
	/// ファイルを順に移動し、DB へ反映する変更を作ります。<see cref="MoveBatchDuration"/> を過ぎたら、残りを <paramref name="remaining"/> に残して戻ります。
	/// </summary>
	/// <param name="remaining">まだ移動していないメディアアイテム。処理したものは取り除かれます。</param>
	/// <param name="destinationFolder">移動先フォルダのパス。</param>
	/// <param name="registeredPaths">移動先のうち、DB に登録されているパス。</param>
	/// <returns>反映する変更、飛ばした件数、失敗した件数。</returns>
	private async Task<(List<FileChangeItem> Changes, int Skipped, int Failed)> MoveFilesAsync(Queue<IMediaItemModel> remaining, string destinationFolder, HashSet<string> registeredPaths) {
		var changes = new List<FileChangeItem>();
		var skipped = 0;
		var failed = 0;
		var stopwatch = Stopwatch.StartNew();
		while (stopwatch.Elapsed < MoveBatchDuration && remaining.TryDequeue(out var item)) {
			var oldPath = item.FilePath;
			var newPath = GetDestinationPath(item, destinationFolder);
			if (string.Equals(Path.GetDirectoryName(oldPath), Path.TrimEndingDirectorySeparator(destinationFolder), StringComparison.OrdinalIgnoreCase)
				|| File.Exists(newPath)
				|| Directory.Exists(newPath)
				|| registeredPaths.Contains(newPath)) {
				skipped++;
				continue;
			}
			try {
				await this.MoveFileWithRetryAsync(oldPath, newPath).ConfigureAwait(false);
				changes.Add(CreateChangeItem(item.Id, oldPath, newPath));
			} catch (Exception ex) {
				// 想定外の例外でも中断せず、移動済みのファイルを DB へ反映できるようにする
				this._logger.LogWarning(ex, "ファイルを移動できませんでした。Path={Path}", oldPath);
				failed++;
			}
		}
		return (changes, skipped, failed);
	}

	/// <summary>
	/// 移動後のファイルのパスを取得します。
	/// </summary>
	/// <param name="item">対象のメディアアイテム。</param>
	/// <param name="destinationFolder">移動先フォルダのパス。</param>
	/// <returns>移動後のパス。</returns>
	private static string GetDestinationPath(IMediaItemModel item, string destinationFolder) {
		return Path.Combine(destinationFolder, Path.GetFileName(item.FilePath));
	}

	/// <summary>
	/// 指定したパスで DB に登録されているアイテムを取得します。
	/// </summary>
	/// <param name="paths">確認するパス。</param>
	/// <returns>登録されているアイテムの ID とパス。</returns>
	private async Task<List<(long MediaItemId, string FilePath)>> GetRegisteredItemsAsync(string[] paths) {
		var registered = new List<(long MediaItemId, string FilePath)>();
		await using var db = await this._dbFactory.CreateDbContextAsync().ConfigureAwait(false);
		foreach (var chunk in paths.Chunk(PathQueryChunkSize)) {
			var found = await db.MediaItems
				.AsNoTracking()
				.Where(x => chunk.Contains(x.FilePath))
				.Select(x => new { x.MediaItemId, x.FilePath })
				.ToListAsync()
				.ConfigureAwait(false);
			registered.AddRange(found.Select(x => (x.MediaItemId, x.FilePath)));
		}
		return registered;
	}

	/// <summary>
	/// DB へ反映するための変更を作ります。別のドライブへの移動は移動、それ以外は名前変更として扱います。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテム ID。</param>
	/// <param name="oldPath">変更前のパス。</param>
	/// <param name="newPath">変更後のパス。</param>
	/// <returns>変更。</returns>
	private static FileChangeItem CreateChangeItem(long mediaItemId, string oldPath, string newPath) {
		var isSameVolume = string.Equals(Path.GetPathRoot(oldPath), Path.GetPathRoot(newPath), StringComparison.OrdinalIgnoreCase);
		return new FileChangeItem {
			MediaItemId = mediaItemId,
			OldPath = oldPath,
			NewPath = newPath,
			ChangeType = isSameVolume ? FileChangeType.Renamed : FileChangeType.Moved,
			CreatedAt = DateTime.Now,
		};
	}

	/// <summary>
	/// 移動結果を通知します。
	/// </summary>
	/// <param name="result">移動結果。</param>
	private void Notify(FileMoveResult result) {
		if (result.MovedCount > 0) {
			this._notificationDispatcher.Notify.OnNext(AppNotification.Success(
				this._stringProvider.GetPluralString("FileRelocator_Moved", result.MovedCount)));
		}
		if (result.SkippedCount > 0) {
			this._notificationDispatcher.Notify.OnNext(AppNotification.Warning(
				this._stringProvider.GetPluralString("FileRelocator_MoveSkipped_Message", result.SkippedCount),
				this._stringProvider.GetString("FileRelocator_MoveSkipped_Title")));
		}
		if (result.FailedCount > 0) {
			this._notificationDispatcher.Notify.OnNext(AppNotification.Error(
				this._stringProvider.GetPluralString("FileRelocator_MoveFailed_Message", result.FailedCount),
				this._stringProvider.GetString("FileRelocator_MoveFailed_Title")));
		}
	}
}