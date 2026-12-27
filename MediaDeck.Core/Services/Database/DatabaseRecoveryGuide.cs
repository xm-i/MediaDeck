using MediaDeck.Common.Base;
using MediaDeck.Composition.Database.Migrations;
using MediaDeck.Composition.Interfaces;
using Microsoft.Data.Sqlite;

namespace MediaDeck.Core.Services.Database;

/// <summary>
/// データベースが壊れて起動できないときに、バックアップの場所と、手で戻す方法を案内するサービス。
/// </summary>
/// <remarks>
/// 復元の操作はメンテナンス画面にあり、起動できないと使えないため、起動の失敗のメッセージで案内します。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
public class DatabaseRecoveryGuide : ServiceBase {
	private readonly IAppPathProvider _appPathProvider;
	private readonly DatabaseBackupService _backupService;
	private readonly DatabaseRestoreService _restoreService;
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="DatabaseRecoveryGuide"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appPathProvider">データベースの場所を取得するためのパスプロバイダー。</param>
	/// <param name="backupService">バックアップの一覧を取得するサービス。</param>
	/// <param name="restoreService">バックアップを復元できるかどうかを調べるサービス。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public DatabaseRecoveryGuide(
		IAppPathProvider appPathProvider,
		DatabaseBackupService backupService,
		DatabaseRestoreService restoreService,
		IStringProvider stringProvider) {
		this._appPathProvider = appPathProvider;
		this._backupService = backupService;
		this._restoreService = restoreService;
		this._stringProvider = stringProvider;
	}

	/// <summary>
	/// 起動の失敗がデータベースの破損によるものであれば、バックアップから戻す方法の案内を作ります。
	/// </summary>
	/// <param name="exception">起動処理で発生した例外。</param>
	/// <returns>案内の文言。データベースの破損による失敗でない場合は <c>null</c>。</returns>
	public async Task<string?> CreateMessageAsync(Exception exception) {
		ArgumentNullException.ThrowIfNull(exception);
		if (!DatabaseCorruption.IsCorrupted(exception)) {
			return null;
		}

		// 案内を表示している間に、利用者がファイルを移せるようにする
		SqliteConnection.ClearAllPools();
		var databaseFilePath = Path.GetFullPath(this._appPathProvider.DatabaseFilePath);
		var directoryPath = Path.GetDirectoryName(databaseFilePath) ?? string.Empty;
		var databaseFileName = Path.GetFileName(databaseFilePath);
		var backup = await this.FindLatestRestorableBackupAsync().ConfigureAwait(false);
		return backup is null
			? this._stringProvider.GetString("App_StartupError_DatabaseCorrupted_NoBackup", directoryPath, databaseFileName)
			: this._stringProvider.GetString("App_StartupError_DatabaseCorrupted", directoryPath, databaseFileName, Path.GetFileName(backup.FilePath));
	}

	/// <summary>
	/// 復元できるバックアップのうち、最も新しいものを探します。
	/// 復元前に残したバックアップなどは壊れていることがあるため、中身を調べて、戻しても使えないものは案内しません。
	/// </summary>
	/// <returns>バックアップ。復元できるものが無い場合は <c>null</c>。</returns>
	private async Task<DatabaseBackupFile?> FindLatestRestorableBackupAsync() {
		foreach (var backup in this._backupService.GetBackups().Where(x => x.DatabaseVersion <= DatabaseMigrationRegistry.LatestVersion)) {
			if (await this._restoreService.CheckAsync(backup).ConfigureAwait(false) == DatabaseBackupCheckResult.Restorable) {
				return backup;
			}
		}
		return null;
	}
}