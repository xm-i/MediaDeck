using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database.Migrations;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;
using SQLitePCL;

namespace MediaDeck.Core.Services.Database;

/// <summary>
/// データベースをバックアップから復元するサービス。
/// </summary>
/// <remarks>
/// 使用中のデータベースは入れ替えられないため、復元するバックアップを予約してアプリを再起動し、
/// 次の起動でデータベースを開く前に入れ替えます。復元前のデータベースは、必ずバックアップとして残します。
/// </remarks>
[Inject(InjectServiceLifetime.Singleton)]
public class DatabaseRestoreService : ServiceBase {
	/// <summary>
	/// データベースが使用中の場合に空くのを待つ秒数。起動時に行うため、既定の 30 秒より短くする。
	/// </summary>
	private const int BusyTimeoutSeconds = 3;

	private readonly IAppPathProvider _appPathProvider;
	private readonly IDatabaseMigrationService _migrationService;
	private readonly ILogger<DatabaseRestoreService> _logger;

	/// <summary>
	/// <see cref="DatabaseRestoreService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="appPathProvider">データベースの場所を取得するためのパスプロバイダー。</param>
	/// <param name="migrationService">データベースの初期化とマイグレーションを行うサービス。</param>
	/// <param name="logger">ロガー。</param>
	public DatabaseRestoreService(IAppPathProvider appPathProvider, IDatabaseMigrationService migrationService, ILogger<DatabaseRestoreService> logger) {
		this._appPathProvider = appPathProvider;
		this._migrationService = migrationService;
		this._logger = logger;
	}

	/// <summary>
	/// 今回の起動で行った復元の結果を取得します。復元が予約されていなかった場合は <c>null</c>。
	/// </summary>
	public DatabaseRestoreOutcome? Outcome {
		get;
		private set;
	}

	/// <summary>
	/// 復元するバックアップのファイル名を書いておくファイルのパス。
	/// </summary>
	private string RequestFilePath {
		get {
			return $"{this._appPathProvider.DatabaseFilePath}.restore-request";
		}
	}

	/// <summary>
	/// 入れ替える前に、バックアップをコピーしておく一時ファイルのパス。
	/// </summary>
	private string TemporaryFilePath {
		get {
			return $"{this._appPathProvider.DatabaseFilePath}.restore.tmp";
		}
	}

	/// <summary>
	/// バックアップを復元できるかどうかを、中身を読んで調べます。
	/// </summary>
	/// <param name="backup">対象のバックアップ。</param>
	/// <returns>調べた結果。</returns>
	public Task<DatabaseBackupCheckResult> CheckAsync(DatabaseBackupFile backup) {
		ArgumentNullException.ThrowIfNull(backup);
		return Task.Run(() => {
			try {
				using var connection = OpenFile(backup.FilePath, SqliteOpenMode.ReadOnly);
				if (ReadVersion(connection) > DatabaseMigrationRegistry.LatestVersion) {
					return DatabaseBackupCheckResult.TooNew;
				}
				var integrity = ExecuteScalar(connection, "PRAGMA quick_check(1);") as string;
				if (integrity == "ok") {
					return DatabaseBackupCheckResult.Restorable;
				}
				this._logger.LogWarning("バックアップが壊れているため復元できません ({Integrity}): {FilePath}", integrity, backup.FilePath);
			} catch (Exception ex) {
				// 壊れ方によって例外の種類が違うが、どれも復元できないことに変わりはない
				this._logger.LogWarning(ex, "バックアップを読み込めないため復元できません: {FilePath}", backup.FilePath);
			}
			return DatabaseBackupCheckResult.Unreadable;
		});
	}

	/// <summary>
	/// 次の起動で復元するバックアップを予約します。呼び出したあとは、アプリを再起動してください。
	/// </summary>
	/// <param name="backup">復元するバックアップ。</param>
	public void Reserve(DatabaseBackupFile backup) {
		ArgumentNullException.ThrowIfNull(backup);
		SafeFileUtility.WriteAllTextAtomic(this.RequestFilePath, Path.GetFileName(backup.FilePath));
		this._logger.LogInformation("次の起動でデータベースを復元します: {FilePath}", backup.FilePath);
	}

	/// <summary>
	/// 復元が予約されていれば行ったうえで、データベースを使える状態にします。起動時に、データベースを開く前に呼び出してください。
	/// 復元したデータベースを使える状態にできなかった場合は、復元前のデータベースに戻します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>初期化処理を表すタスク。</returns>
	public async Task InitializeDatabaseAsync(CancellationToken cancellationToken = default) {
		var databaseFilePath = this._appPathProvider.DatabaseFilePath;
		// 前回の途中でアプリが終了していると残っている
		DatabaseBackupStorage.TryDelete(DatabaseBackupStorage.GetTemporaryFilePath(databaseFilePath));
		this.FinishInterruptedReplacement();
		this.DiscardInterruptedReservation();

		var replacement = File.Exists(this.RequestFilePath) ? this.ReplaceWithReservedBackup() : null;
		try {
			await this._migrationService.InitializeAsync(databaseFilePath, cancellationToken).ConfigureAwait(false);
		} catch (Exception ex) when (replacement?.Previous is not null && ex is not OperationCanceledException) {
			this._logger.LogError(ex, "復元したデータベースを使える状態にできなかったため、復元前のデータベースに戻します。");
			this.Undo(replacement.Previous);
			this.Outcome = new DatabaseRestoreOutcome(false, null);
			await this._migrationService.InitializeAsync(databaseFilePath, cancellationToken).ConfigureAwait(false);
			return;
		}
		if (replacement is not null) {
			this.Outcome = new DatabaseRestoreOutcome(true, replacement.Backup.CreatedAt);
		}
	}

	/// <summary>
	/// 前回の入れ替えが、今のデータベースの名前を変えた直後に途切れていた場合に、残りを済ませます。
	/// そのまま起動すると、データベースが無いものとして空のデータベースが作られてしまうためです。
	/// </summary>
	private void FinishInterruptedReplacement() {
		// 予約はコピーが終わってから消すため、予約が無ければ一時ファイルは最後まで書けている
		if (!File.Exists(this._appPathProvider.DatabaseFilePath) && !File.Exists(this.RequestFilePath) && File.Exists(this.TemporaryFilePath)) {
			this._logger.LogWarning("前回の復元が途中で終わっていたため、続きを行います。");
			this.PlaceTemporaryFile();
		}
	}

	/// <summary>
	/// 前回の入れ替えが、予約を消してから今のデータベースの名前を変えるまでの間に途切れていた場合に、残った一時ファイルを片付けます。
	/// 残しておくと、あとで利用者がデータベースを消したときに、このときのバックアップの内容が戻ってしまうためです。
	/// </summary>
	private void DiscardInterruptedReservation() {
		if (File.Exists(this._appPathProvider.DatabaseFilePath) && !File.Exists(this.RequestFilePath) && File.Exists(this.TemporaryFilePath)) {
			this._logger.LogWarning("前回の復元が、データベースを入れ替える前に途切れていたため、取り消します。");
			DatabaseBackupStorage.TryDelete(this.TemporaryFilePath);
			this.Outcome = new DatabaseRestoreOutcome(false, null);
		}
	}

	/// <summary>
	/// 今のデータベースをバックアップとして残し、予約されたバックアップのコピーに入れ替えます。
	/// 失敗した場合は今のデータベースを変えず、同じ失敗を起動のたびに繰り返さないよう予約を取り消します。
	/// </summary>
	/// <returns>入れ替えの内容。入れ替えられなかった場合は <c>null</c>。</returns>
	private Replacement? ReplaceWithReservedBackup() {
		var databaseFilePath = this._appPathProvider.DatabaseFilePath;
		KeptDatabase? previous = null;
		try {
			var backup = this.ReadReservedBackup();
			// 時間のかかるコピーを先に済ませ、入れ替えは名前の変更だけで終わるようにする
			File.Copy(backup.FilePath, this.TemporaryFilePath, overwrite: true);
			using (var connection = OpenFile(this.TemporaryFilePath, SqliteOpenMode.ReadOnly)) {
				var version = ReadVersion(connection);
				if (version > DatabaseMigrationRegistry.LatestVersion) {
					throw new DatabaseVersionTooNewException(version, DatabaseMigrationRegistry.LatestVersion);
				}
			}

			// 入れ替えたあとに予約が残ると、次の起動でもう一度復元してしまう。消せない場合は入れ替えない
			File.Delete(this.RequestFilePath);
			previous = this.KeepCurrentDatabase();
			try {
				this.PlaceTemporaryFile();
			} catch {
				if (previous is not null) {
					this.PutBack(previous);
				}
				throw;
			}
			this._logger.LogInformation("データベースを復元しました: {FilePath}（復元前のデータベース: {PreviousFilePath}）", backup.FilePath, previous?.FilePath);
			return new Replacement(backup, previous);
		} catch (Exception ex) when (previous is null || File.Exists(databaseFilePath)) {
			// 名前を変えたデータベースを元に戻せなかった場合は、空のデータベースで起動しないよう、起動の失敗として扱う（次の起動で続きを行う）
			this._logger.LogError(ex, "データベースを復元できませんでした。復元前のデータベースのまま起動します。");
			DatabaseBackupStorage.TryDelete(this.RequestFilePath);
			DatabaseBackupStorage.TryDelete(this.TemporaryFilePath);
			this.Outcome = new DatabaseRestoreOutcome(false, null);
			return null;
		}
	}

	/// <summary>
	/// 一時ファイルにコピーしておいたバックアップを、データベースの場所に置きます。
	/// </summary>
	private void PlaceTemporaryFile() {
		this.DeleteWriteAheadLog();
		SafeFileUtility.MoveWithRetry(this.TemporaryFilePath, this._appPathProvider.DatabaseFilePath);
	}

	/// <summary>
	/// 別のデータベースの変更（WAL）が残っていると、入れ替えたデータベースに混ざって壊れるため削除します。
	/// </summary>
	private void DeleteWriteAheadLog() {
		File.Delete(GetWriteAheadLogPath(this._appPathProvider.DatabaseFilePath));
		File.Delete($"{this._appPathProvider.DatabaseFilePath}-shm");
	}

	/// <summary>
	/// 予約されたバックアップを取得します。
	/// </summary>
	/// <returns>予約されたバックアップ。</returns>
	/// <exception cref="InvalidDataException">予約の内容が、データベースと同じフォルダのバックアップを指していない場合。</exception>
	private DatabaseBackupFile ReadReservedBackup() {
		var databaseFile = new FileInfo(this._appPathProvider.DatabaseFilePath);
		// 予約のファイルが書き換えられていても、同じフォルダのバックアップ以外は読み込まないよう、ファイル名だけを使う
		var fileName = Path.GetFileName(File.ReadAllText(this.RequestFilePath).Trim());
		var file = new FileInfo(Path.Combine(databaseFile.DirectoryName ?? string.Empty, fileName));
		return (file.Exists ? DatabaseBackupStorage.TryParse(databaseFile.Name, file) : null)
			?? throw new InvalidDataException($"The reserved backup was not found: {fileName}");
	}

	/// <summary>
	/// 今のデータベースの名前を変えて、復元前のバックアップとして残します。
	/// 中身を読み直さずに済むため、一部が壊れたデータベースでもそのまま残せます。
	/// 壊れていてバージョンも読み取れない場合は、復元できるバックアップには含めず、別の名前で残します。
	/// </summary>
	/// <returns>残したデータベース。データベースが無い場合は <c>null</c>。</returns>
	/// <exception cref="IOException">別のプロセスが使っているなどで、1 つのファイルにまとめられない場合。</exception>
	private KeptDatabase? KeepCurrentDatabase() {
		var databaseFilePath = this._appPathProvider.DatabaseFilePath;
		if (!File.Exists(databaseFilePath)) {
			return null;
		}

		int version;
		try {
			using var connection = OpenFile(databaseFilePath, SqliteOpenMode.ReadWrite);
			// 閉じるときに WAL を取り込んで消す動作を止める。壊れていて読み取れなかった場合に、手を加えずに残すため
			_ = raw.sqlite3_db_config(connection.Handle, raw.SQLITE_DBCONFIG_NO_CKPT_ON_CLOSE, 1, out _);
			version = ReadVersion(connection);
			// 前回異常終了していると、直近の変更が別ファイル（WAL）に残っている。本体に取り込んでから名前を変える
			var journalMode = ExecuteScalar(connection, "PRAGMA journal_mode=DELETE;") as string;
			if (!string.Equals(journalMode, "delete", StringComparison.OrdinalIgnoreCase)) {
				throw new IOException($"The current database could not be merged into a single file (journal mode: {journalMode}).");
			}
		} catch (Exception ex) when (DatabaseCorruption.IsVersionUnreadable(ex)) {
			this._logger.LogWarning(ex, "今のデータベースは壊れていて読み取れないため、別の名前で残して復元を続けます。");
			return this.KeepUnreadableDatabase();
		}
		var keptFilePath = DatabaseBackupStorage.CreateFilePath(databaseFilePath, DatabaseBackupKind.BeforeRestore, version, DateTime.Now);
		SafeFileUtility.MoveWithRetry(databaseFilePath, keptFilePath);
		return new KeptDatabase(keptFilePath, null);
	}

	/// <summary>
	/// 壊れていて読み取れないデータベースを、本体に取り込めない変更（WAL）と一緒に、別の名前で残します。
	/// </summary>
	/// <returns>残したデータベース。</returns>
	private KeptDatabase KeepUnreadableDatabase() {
		var databaseFilePath = this._appPathProvider.DatabaseFilePath;
		var keptFilePath = DatabaseBackupStorage.CreateCorruptedFilePath(databaseFilePath, DateTime.Now);
		var writeAheadLogPath = GetWriteAheadLogPath(databaseFilePath);
		string? keptWriteAheadLogPath = null;
		if (File.Exists(writeAheadLogPath)) {
			// 移動だと、途中で終了したときに本体と離れてしまう。元のファイルは、入れ替えるときに消す
			keptWriteAheadLogPath = GetWriteAheadLogPath(keptFilePath);
			File.Copy(writeAheadLogPath, keptWriteAheadLogPath);
		}
		try {
			SafeFileUtility.MoveWithRetry(databaseFilePath, keptFilePath);
		} catch {
			if (keptWriteAheadLogPath is not null) {
				DatabaseBackupStorage.TryDelete(keptWriteAheadLogPath);
			}
			throw;
		}
		return new KeptDatabase(keptFilePath, keptWriteAheadLogPath);
	}

	/// <summary>
	/// 復元したデータベースを捨て、復元前のデータベースに戻します。
	/// </summary>
	/// <param name="previous">残しておいた復元前のデータベース。</param>
	private void Undo(KeptDatabase previous) {
		SqliteConnection.ClearAllPools();
		this.DeleteWriteAheadLog();
		this.PutBack(previous);
	}

	/// <summary>
	/// 残しておいたデータベースを、元の場所に戻します。
	/// </summary>
	/// <param name="kept">残しておいたデータベース。</param>
	private void PutBack(KeptDatabase kept) {
		var databaseFilePath = this._appPathProvider.DatabaseFilePath;
		// WAL を先に置くと、その直後に終了したときに、復元したデータベースに別のデータベースの変更が混ざる
		SafeFileUtility.MoveWithRetry(kept.FilePath, databaseFilePath, overwrite: true);
		if (kept.WriteAheadLogPath is not null) {
			SafeFileUtility.MoveWithRetry(kept.WriteAheadLogPath, GetWriteAheadLogPath(databaseFilePath), overwrite: true);
		}
	}

	/// <summary>
	/// データベースの、本体に取り込まれていない変更を持つファイル（WAL）のパスを取得します。
	/// </summary>
	/// <param name="databaseFilePath">データベースのパス。</param>
	/// <returns>WAL のパス。</returns>
	private static string GetWriteAheadLogPath(string databaseFilePath) {
		return $"{databaseFilePath}-wal";
	}

	/// <summary>
	/// データベースのファイルを直接開きます。閉じたらすぐに名前を変えられるよう、接続は使い回しません。
	/// </summary>
	/// <param name="filePath">開くファイルのパス。</param>
	/// <param name="mode">開き方。</param>
	/// <returns>開いた接続。</returns>
	private static SqliteConnection OpenFile(string filePath, SqliteOpenMode mode) {
		var connection = new SqliteConnection(new SqliteConnectionStringBuilder {
			DataSource = filePath,
			Mode = mode,
			Pooling = false,
			DefaultTimeout = BusyTimeoutSeconds
		}.ConnectionString);
		try {
			connection.Open();
			return connection;
		} catch {
			connection.Dispose();
			throw;
		}
	}

	/// <summary>
	/// データベースに記録されているバージョンを読み取ります。
	/// </summary>
	/// <param name="connection">データベースへの接続。</param>
	/// <returns>バージョン。記録が無い場合は最初のバージョン。</returns>
	private static int ReadVersion(SqliteConnection connection) {
		var version = ExecuteScalar(connection, $"SELECT Version FROM DbVersions WHERE Id = {DatabaseMigrationRegistry.DbVersionRecordId};");
		return version is null ? DatabaseMigrationRegistry.InitialVersion : Convert.ToInt32(version, CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// SQL を実行し、最初の行の最初の列を返します。
	/// </summary>
	/// <param name="connection">データベースへの接続。</param>
	/// <param name="sql">実行する SQL。</param>
	/// <returns>結果の値。</returns>
	private static object? ExecuteScalar(SqliteConnection connection, string sql) {
		using var command = connection.CreateCommand();
		command.CommandText = sql;
		return command.ExecuteScalar();
	}

	/// <summary>
	/// 入れ替えの内容。
	/// </summary>
	/// <param name="Backup">復元したバックアップ。</param>
	/// <param name="Previous">残した復元前のデータベース。データベースが無かった場合は <c>null</c>。</param>
	private sealed record Replacement(DatabaseBackupFile Backup, KeptDatabase? Previous);

	/// <summary>
	/// 名前を変えて残したデータベース。
	/// </summary>
	/// <param name="FilePath">残したデータベースのフルパス。</param>
	/// <param name="WriteAheadLogPath">一緒に残した WAL のフルパス。本体に取り込んだ場合や、無かった場合は <c>null</c>。</param>
	private sealed record KeptDatabase(string FilePath, string? WriteAheadLogPath);
}