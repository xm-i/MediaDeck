using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.FileChangeMonitor;
using MediaDeck.Core.Stores.Config;

namespace MediaDeck.Core.Models.FolderManager;

/// <summary>
/// 登録フォルダーの追加・削除・スキャンを管理するモデル。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class FolderManagerModel : ModelBase {
	private readonly FileRegistrar _fileRegistrar;
	private readonly FolderManagerConfigModel _folderManagerConfig;
	private readonly IConfigStore _configStore;
	private readonly AppNotificationDispatcher _notificationDispatcher;
	private readonly IStringProvider _stringProvider;
	private readonly FileChangeTracker? _fileChangeTracker;

	/// <summary>
	/// <see cref="FolderManagerModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="fileRegistrar">ファイル登録処理</param>
	/// <param name="folderManagerConfig">フォルダー管理の設定</param>
	/// <param name="configStore">設定ストア</param>
	/// <param name="notificationDispatcher">通知ディスパッチャー</param>
	/// <param name="stringProvider">文字列リソース</param>
	/// <param name="fileChangeTracker">未処理の変更の管理（省略時は、対象のサブフォルダーを変えても未処理の変更を調べ直さない）</param>
	public FolderManagerModel(
		FileRegistrar fileRegistrar,
		FolderManagerConfigModel folderManagerConfig,
		IConfigStore configStore,
		AppNotificationDispatcher notificationDispatcher,
		IStringProvider stringProvider,
		FileChangeTracker? fileChangeTracker = null) {
		this._fileRegistrar = fileRegistrar;
		this._folderManagerConfig = folderManagerConfig;
		this.Folders = this._folderManagerConfig.Folders;
		this._configStore = configStore;
		this._notificationDispatcher = notificationDispatcher;
		this._stringProvider = stringProvider;
		this._fileChangeTracker = fileChangeTracker;
	}

	/// <summary>
	/// 登録フォルダーの一覧
	/// </summary>
	public ObservableList<FolderModel> Folders {
		get;
	} = [];

	/// <summary>
	/// フォルダーの起動時自動スキャン設定を変更して保存します。
	/// </summary>
	/// <param name="folder">対象のフォルダー</param>
	/// <param name="value">有効にする場合は <c>true</c></param>
	public void SetScanOnStartup(FolderModel folder, bool value) {
		if (folder.ScanOnStartup == value) {
			return;
		}
		folder.ScanOnStartup = value;
		this._configStore.Save();
	}

	/// <summary>
	/// サブフォルダーの中もスキャンするかどうかを変更して保存します。
	/// </summary>
	/// <param name="folder">対象のフォルダー</param>
	/// <param name="value">サブフォルダーの中もスキャンする場合は <c>true</c></param>
	public void SetIncludeSubfolders(FolderModel folder, bool value) {
		if (folder.IncludeSubfolders == value) {
			return;
		}
		folder.IncludeSubfolders = value;
		this.OnScanScopeChanged(folder);
	}

	/// <summary>
	/// スキャンから除外するフォルダーを追加して保存します。追加できないものがあっても、残りは追加します。
	/// </summary>
	/// <param name="folder">対象のフォルダー</param>
	/// <param name="excludedPaths">除外するフォルダーのパス</param>
	/// <returns>追加した結果</returns>
	public AddExcludedFoldersResult AddExcludedFolders(FolderModel folder, IEnumerable<string> excludedPaths) {
		var root = NormalizePath(folder.FolderPath);
		var addedCount = 0;
		var notSubfolders = new List<string>();
		foreach (var path in excludedPaths.Select(NormalizePath)) {
			if (!FileChangePathUtility.IsSubPathOf(path, root)) {
				notSubfolders.Add(path);
				continue;
			}
			if (folder.ExcludedFolders.Any(x => FileChangePathUtility.IsSelfOrDescendant(path, x))) {
				continue;
			}
			folder.ExcludedFolders.Add(path);
			addedCount++;
		}
		if (addedCount > 0) {
			this.OnScanScopeChanged(folder);
		}
		return new AddExcludedFoldersResult(addedCount, notSubfolders);
	}

	/// <summary>
	/// スキャンから除外するフォルダーの指定を取り消して保存します。
	/// </summary>
	/// <param name="folder">対象のフォルダー</param>
	/// <param name="excludedPath">除外をやめるフォルダーのパス</param>
	public void RemoveExcludedFolder(FolderModel folder, string excludedPath) {
		if (folder.ExcludedFolders.Remove(excludedPath)) {
			this.OnScanScopeChanged(folder);
		}
	}

	/// <summary>
	/// 対象のサブフォルダーが変わったあとに、設定を保存し、対象から外れた追加が未処理の変更に残らないように調べ直します。
	/// </summary>
	/// <param name="folder">設定を変えたフォルダー</param>
	private void OnScanScopeChanged(FolderModel folder) {
		this._configStore.Save();
		this._fileChangeTracker?.ReevaluatePendingChanges(folder.FolderPath);
	}

	/// <summary>
	/// 起動時自動スキャンが有効な登録フォルダーをスキャンします。
	/// 対象となるフォルダーが存在しない場合は何もせず <c>false</c> を返します。
	/// </summary>
	/// <returns>スキャンを実施した場合は <c>true</c></returns>
	public async Task<bool> ScanStartupFoldersAsync() {
		var targets = this.Folders.Where(x => x.ScanOnStartup).ToArray();
		if (targets.Length == 0) {
			return false;
		}
		await this.ScanFoldersAsync(targets);
		return true;
	}

	/// <summary>
	/// フォルダーを追加します。同じフォルダーが登録済みの場合は追加せず、警告を通知します。
	/// </summary>
	/// <remarks>
	/// 入れ子のフォルダーは、親と子で「サブフォルダーをグループ化」の設定を変える使い方があるため許可する。
	/// </remarks>
	/// <param name="folderPath">追加するフォルダーのパス</param>
	/// <returns>追加した場合は true</returns>
	public bool AddFolder(string folderPath) {
		var normalized = NormalizePath(folderPath);
		if (this._folderManagerConfig.Folders.Any(x => string.Equals(NormalizePath(x.FolderPath), normalized, StringComparison.OrdinalIgnoreCase))) {
			this._notificationDispatcher.Notify.OnNext(AppNotification.Warning(
				this._stringProvider.GetString("FolderManager_AlreadyAdded_Message", folderPath),
				this._stringProvider.GetString("FolderManager_AlreadyAdded_Title")));
			return false;
		}

		this._folderManagerConfig.Folders.Add(new FolderModel() { FolderPath = folderPath });
		this._configStore.Save();
		return true;
	}

	/// <summary>
	/// フォルダーを登録から外します。
	/// </summary>
	/// <param name="folder">対象のフォルダー</param>
	public void RemoveFolder(FolderModel folder) {
		this._folderManagerConfig.Folders.Remove(folder);
		this._configStore.Save();
	}

	/// <summary>
	/// すべての登録フォルダーをスキャンします。
	/// 一部のフォルダーが失敗しても（ドライブ未接続など）残りのフォルダーは続けてスキャンし、失敗したフォルダーをまとめて通知します。
	/// </summary>
	/// <returns>タスク</returns>
	public async Task Scan() {
		await this.ScanFoldersAsync(this.Folders.ToArray());
	}

	/// <summary>
	/// 指定されたフォルダー群を順番にスキャンし、設定を保存したうえで失敗したフォルダーがあれば通知します。
	/// </summary>
	/// <param name="folders">スキャン対象のフォルダー一覧</param>
	/// <returns>タスク</returns>
	private async Task ScanFoldersAsync(IReadOnlyList<FolderModel> folders) {
		var failedFolders = new List<string>();
		foreach (var folder in folders) {
			if (!await this.TryScanFolderAsync(folder)) {
				failedFolders.Add(folder.FolderPath);
			}
		}
		this._configStore.Save();
		this.NotifyScanFailed(failedFolders);
	}

	/// <summary>
	/// 指定したフォルダーをスキャンします。失敗した場合は通知します。
	/// </summary>
	/// <param name="folder">対象のフォルダー</param>
	/// <returns>タスク</returns>
	public async Task ScanFolder(FolderModel folder) {
		var succeeded = await this.TryScanFolderAsync(folder);
		this._configStore.Save();
		if (!succeeded) {
			this.NotifyScanFailed([folder.FolderPath]);
		}
	}

	/// <summary>
	/// フォルダーをスキャンし、例外を失敗として返します（例外の内容は <see cref="FileRegistrar"/> がログに記録する）。
	/// </summary>
	/// <param name="folder">対象のフォルダー</param>
	/// <returns>成功した場合は true</returns>
	private async Task<bool> TryScanFolderAsync(FolderModel folder) {
		try {
			await this._fileRegistrar.ScanFolderAsync(folder);
			return true;
		} catch (Exception) {
			return false;
		}
	}

	/// <summary>
	/// スキャンに失敗したフォルダーを通知します。失敗がなければ何もしません。
	/// </summary>
	/// <param name="failedFolders">失敗したフォルダーのパス</param>
	private void NotifyScanFailed(List<string> failedFolders) {
		if (failedFolders.Count == 0) {
			return;
		}
		this._notificationDispatcher.Notify.OnNext(AppNotification.Error(
			this._stringProvider.GetString("FolderManager_ScanFailed_Message", string.Join(Environment.NewLine, failedFolders)),
			this._stringProvider.GetString("FolderManager_ScanFailed_Title")));
	}

	/// <summary>
	/// 比較用にパスを正規化します（絶対パス化と末尾の区切り文字の除去）。
	/// </summary>
	/// <param name="path">パス</param>
	/// <returns>正規化したパス。正規化できない場合は元のパス</returns>
	private static string NormalizePath(string path) {
		try {
			return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
		} catch (Exception) {
			return path;
		}
	}
}