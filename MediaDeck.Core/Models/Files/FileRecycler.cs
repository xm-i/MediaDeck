using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.FileChangeMonitor;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Models.Files;

/// <summary>
/// メディアアイテムの実ファイルをごみ箱へ移動し、あわせてデータベースからも削除するクラス。
/// 自分で消したファイルが、変更同期（ファイルの削除検知）の通知に出ないようにします。
/// </summary>
/// <param name="filesManager">データベースからの削除に使うファイルマネージャー。</param>
/// <param name="recycleBinService">ごみ箱への移動サービス。</param>
/// <param name="fileChangeTracker">ファイル変更の追跡。削除したアイテムを未処理の変更から外すために使う。</param>
/// <param name="notificationDispatcher">通知ディスパッチャー。</param>
/// <param name="stringProvider">文字列リソース。</param>
/// <param name="logger">ロガー。</param>
[Inject(InjectServiceLifetime.Transient)]
public class FileRecycler(
	FilesManager filesManager,
	IRecycleBinService recycleBinService,
	FileChangeTracker fileChangeTracker,
	AppNotificationDispatcher notificationDispatcher,
	IStringProvider stringProvider,
	ILogger<FileRecycler> logger) {
	private readonly FilesManager _filesManager = filesManager;
	private readonly IRecycleBinService _recycleBinService = recycleBinService;
	private readonly FileChangeTracker _fileChangeTracker = fileChangeTracker;
	private readonly AppNotificationDispatcher _notificationDispatcher = notificationDispatcher;
	private readonly IStringProvider _stringProvider = stringProvider;
	private readonly ILogger<FileRecycler> _logger = logger;

	/// <summary>
	/// ごみ箱へ移動できるメディアアイテムかどうかを判定します。
	/// フォルダグループはフォルダごと消えてしまうため対象外です。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <returns>ごみ箱へ移動できる場合は <c>true</c>。</returns>
	public static bool CanMoveToRecycleBin(MediaType mediaType) {
		return mediaType != MediaType.FolderGroup;
	}

	/// <summary>
	/// 指定したメディアアイテムの実ファイルをごみ箱へ移動し、移動できたものをデータベースから削除して結果を通知します。
	/// すでにファイルが無いアイテムは、データベースからだけ削除します。移動できなかったファイルはデータベースに残します。
	/// </summary>
	/// <param name="fileModels">対象のメディアアイテム。</param>
	/// <returns>データベースから削除した件数。</returns>
	public async Task<int> MoveToRecycleBinAsync(IEnumerable<IMediaItemModel> fileModels) {
		var targets = fileModels
			.Where(x => CanMoveToRecycleBin(x.MediaType) && !string.IsNullOrWhiteSpace(x.FilePath))
			.DistinctBy(x => x.Id)
			.ToArray();
		if (targets.Length == 0) {
			return 0;
		}

		var existingPaths = targets
			.Select(x => x.FilePath)
			.Where(File.Exists)
			.Distinct(StringComparer.OrdinalIgnoreCase)
			.ToArray();
		// シェルの警告ダイアログ（ごみ箱へ送れない場所の完全削除の確認）を正しく出すため、呼び出し元（UI スレッド）で実行する
		var recycledPaths = new HashSet<string>(this._recycleBinService.MoveToRecycleBin(existingPaths), StringComparer.OrdinalIgnoreCase);
		var failedCount = existingPaths.Length - recycledPaths.Count;

		// ごみ箱へ移動できたものと、もともとファイルが無かったものだけを DB から外す
		var removeIds = targets
			.Where(x => recycledPaths.Contains(x.FilePath) || !File.Exists(x.FilePath))
			.Select(x => x.Id)
			.ToArray();
		var removedCount = await this._filesManager.RemoveFromDatabaseAsync(removeIds);
		// ごみ箱への移動で起きる削除検知を、利用者が処理すべき変更として出さないようにする
		this._fileChangeTracker.NotifyChangesApplied([], new Dictionary<long, string>(), removeIds);

		this.Notify(removedCount, failedCount);
		return removedCount;
	}

	/// <summary>
	/// ごみ箱への移動結果を通知します。
	/// </summary>
	/// <param name="removedCount">移動してデータベースから削除した件数。</param>
	/// <param name="failedCount">移動できなかった件数。</param>
	private void Notify(int removedCount, int failedCount) {
		if (removedCount > 0) {
			this._notificationDispatcher.Notify.OnNext(AppNotification.Success(
				this._stringProvider.GetPluralString("FileRecycler_MovedToRecycleBin", removedCount)));
		}
		if (failedCount > 0) {
			this._logger.LogWarning("ごみ箱へ移動できなかったファイルがあります。Count={Count}", failedCount);
			this._notificationDispatcher.Notify.OnNext(AppNotification.Error(
				this._stringProvider.GetPluralString("FileRecycler_MoveFailed_Message", failedCount),
				this._stringProvider.GetString("FileRecycler_MoveFailed_Title")));
		}
	}
}