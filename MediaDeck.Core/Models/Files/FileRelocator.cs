using System.Buffers;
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
	private static readonly SearchValues<char> InvalidFileNameChars = SearchValues.Create("<>:\"/\\|?*");

	private static readonly HashSet<string> ReservedFileNames = new(
		["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"],
		StringComparer.OrdinalIgnoreCase);

	private readonly FileChangeMonitorService _fileChangeMonitorService;
	private readonly FolderManagerConfigModel _folderManagerConfig;
	private readonly AppNotificationDispatcher _notificationDispatcher;
	private readonly IStringProvider _stringProvider;
	private readonly ILogger<FileRelocator> _logger;

	/// <summary>
	/// <see cref="FileRelocator"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="fileChangeMonitorService">変更を DB へ反映するファイル変更監視サービス。</param>
	/// <param name="folderManagerConfig">登録済みフォルダの設定。</param>
	/// <param name="notificationDispatcher">通知ディスパッチャー。</param>
	/// <param name="stringProvider">文字列リソース。</param>
	/// <param name="logger">ロガー。</param>
	public FileRelocator(
		FileChangeMonitorService fileChangeMonitorService,
		FolderManagerConfigModel folderManagerConfig,
		AppNotificationDispatcher notificationDispatcher,
		IStringProvider stringProvider,
		ILogger<FileRelocator> logger) {
		this._fileChangeMonitorService = fileChangeMonitorService;
		this._folderManagerConfig = folderManagerConfig;
		this._notificationDispatcher = notificationDispatcher;
		this._stringProvider = stringProvider;
		this._logger = logger;
	}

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
	/// 実ファイルの名前を変更し、DB のパスも書き換えます。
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

		try {
			await Task.Run(() => File.Move(oldPath, newPath)).ConfigureAwait(false);
		} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
			this._logger.LogWarning(ex, "ファイル名を変更できませんでした。Path={Path}", oldPath);
			return FileRenameResult.Failed;
		}

		await this._fileChangeMonitorService.ApplyChangesAsync([CreateChangeItem(item.Id, oldPath, newPath)], false).ConfigureAwait(false);
		return FileRenameResult.Success;
	}

	/// <summary>
	/// 実ファイルを登録済みフォルダの中の別フォルダへ移動し、DB のパスも書き換えて結果を通知します。
	/// 移動先に同じ名前のファイルがあるもの、すでに移動先にあるものは飛ばします。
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

		var (changes, skipped, failed) = await Task.Run(() => this.MoveFiles(targets, destinationFolder)).ConfigureAwait(false);
		if (changes.Count > 0) {
			await this._fileChangeMonitorService.ApplyChangesAsync(changes, false).ConfigureAwait(false);
		}

		var result = new FileMoveResult(changes.Count, skipped, failed);
		this.Notify(result);
		return result;
	}

	/// <summary>
	/// ファイルを順に移動し、DB へ反映する変更を作ります。
	/// </summary>
	/// <param name="targets">対象のメディアアイテム。</param>
	/// <param name="destinationFolder">移動先フォルダのパス。</param>
	/// <returns>反映する変更、飛ばした件数、失敗した件数。</returns>
	private (List<FileChangeItem> Changes, int Skipped, int Failed) MoveFiles(IMediaItemModel[] targets, string destinationFolder) {
		var changes = new List<FileChangeItem>();
		var skipped = 0;
		var failed = 0;
		foreach (var item in targets) {
			var oldPath = item.FilePath;
			var newPath = Path.Combine(destinationFolder, Path.GetFileName(oldPath));
			if (string.Equals(Path.GetDirectoryName(oldPath), Path.TrimEndingDirectorySeparator(destinationFolder), StringComparison.OrdinalIgnoreCase)
				|| File.Exists(newPath)
				|| Directory.Exists(newPath)) {
				skipped++;
				continue;
			}
			try {
				File.Move(oldPath, newPath);
				changes.Add(CreateChangeItem(item.Id, oldPath, newPath));
			} catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) {
				this._logger.LogWarning(ex, "ファイルを移動できませんでした。Path={Path}", oldPath);
				failed++;
			}
		}
		return (changes, skipped, failed);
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