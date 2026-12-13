using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using MediaDeck.Composition.Tables;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.Database;

/// <summary>
/// データベースの初期化およびバージョン管理されたマイグレーションを実行するサービスです。
/// </summary>
[Inject(InjectServiceLifetime.Singleton, typeof(IDatabaseMigrationService))]
public class DatabaseMigrationService : ServiceBase, IDatabaseMigrationService {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly ILogger<DatabaseMigrationService> _logger;
	private readonly IDatabaseMigration[] _migrations;
	private readonly int _latestVersion;

	/// <summary>
	/// <see cref="DatabaseMigrationService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリ。</param>
	/// <param name="logger">ロガー。</param>
	public DatabaseMigrationService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		ILogger<DatabaseMigrationService> logger)
		: this(dbFactory, logger, DatabaseMigrationRegistry.Migrations, DatabaseMigrationRegistry.LatestVersion) {
	}

	/// <summary>
	/// テスト用にマイグレーション定義と最新バージョンを指定して <see cref="DatabaseMigrationService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリ。</param>
	/// <param name="logger">ロガー。</param>
	/// <param name="migrations">適用可能なマイグレーションステップ一覧。</param>
	/// <param name="latestVersion">対象となる最新データベースバージョン。</param>
	internal DatabaseMigrationService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		ILogger<DatabaseMigrationService> logger,
		IReadOnlyList<IDatabaseMigration> migrations,
		int latestVersion) {
		ArgumentNullException.ThrowIfNull(dbFactory);
		ArgumentNullException.ThrowIfNull(logger);
		ArgumentNullException.ThrowIfNull(migrations);
		if (latestVersion < DatabaseMigrationRegistry.InitialVersion) {
			throw new ArgumentOutOfRangeException(
				nameof(latestVersion),
				latestVersion,
				$"Latest version must be at least {DatabaseMigrationRegistry.InitialVersion}.");
		}

		var seenVersions = new HashSet<int>();
		var validated = new List<IDatabaseMigration>(migrations.Count);
		foreach (var migration in migrations) {
			if (migration == null) {
				throw new ArgumentException("Migration entry must not be null.", nameof(migrations));
			}
			if (migration.TargetVersion <= DatabaseMigrationRegistry.InitialVersion || migration.TargetVersion > latestVersion) {
				throw new ArgumentException(
					$"Migration target version {migration.TargetVersion} must be between {DatabaseMigrationRegistry.InitialVersion + 1} and {latestVersion}.",
					nameof(migrations));
			}
			if (!seenVersions.Add(migration.TargetVersion)) {
				throw new ArgumentException(
					$"Duplicate migration target version: {migration.TargetVersion}.",
					nameof(migrations));
			}
			validated.Add(migration);
		}

		if (latestVersion > DatabaseMigrationRegistry.InitialVersion && !seenVersions.Contains(latestVersion)) {
			throw new ArgumentException(
				$"No migration step found for latest version {latestVersion}.",
				nameof(migrations));
		}

		this._dbFactory = dbFactory;
		this._logger = logger;
		this._migrations = [.. validated.OrderBy(static m => m.TargetVersion)];
		this._latestVersion = latestVersion;
	}

	/// <inheritdoc />
	public async Task InitializeAsync(string databaseFilePath, CancellationToken cancellationToken = default) {
		ArgumentException.ThrowIfNullOrWhiteSpace(databaseFilePath);

		if (!File.Exists(databaseFilePath)) {
			var directoryPath = Path.GetDirectoryName(databaseFilePath);
			if (!string.IsNullOrEmpty(directoryPath)) {
				Directory.CreateDirectory(directoryPath);
			}
			// 事前に0バイトファイルを作らないと EnsureCreatedAsync で失敗する環境があるため作成する
			using var _ = File.Create(databaseFilePath);
		}

		await this.MigrateCoreAsync(databaseFilePath, cancellationToken).ConfigureAwait(false);

		// 書き込み中の読み取りがブロックされないよう WAL にする（DB ファイルに保存されるため以降の接続にも適用される）
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
		var journalMode = DatabaseMaintenance.EnableWriteAheadLog(db);
		if (!string.Equals(journalMode, "wal", StringComparison.OrdinalIgnoreCase)) {
			// ネットワークドライブなど WAL を使えない場所では従来のジャーナルのまま動作する
			this._logger.LogWarning("データベースのジャーナルモードを WAL にできませんでした (JournalMode={JournalMode})。", journalMode);
		}
	}

	/// <inheritdoc />
	public Task MigrateAsync(CancellationToken cancellationToken = default) {
		return this.MigrateCoreAsync(null, cancellationToken);
	}

	/// <summary>
	/// 未適用のマイグレーションを実行します。
	/// <paramref name="backupSourceFilePath"/> が指定されている場合は、マイグレーション適用前にその DB のバックアップを作成します。
	/// </summary>
	/// <param name="backupSourceFilePath">バックアップ対象の DB ファイルパス。<c>null</c> の場合はバックアップしません。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <exception cref="DatabaseVersionTooNewException">DB のバージョンがこのアプリの対応バージョンより新しい場合。</exception>
	private async Task MigrateCoreAsync(string? backupSourceFilePath, CancellationToken cancellationToken) {
		await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);

		var created = await db.Database.EnsureCreatedAsync(cancellationToken).ConfigureAwait(false);
		if (created) {
			await this.EnsureInitialDbVersionRecordAsync(db, cancellationToken).ConfigureAwait(false);
			this._logger.LogInformation("新規データベースを作成しました (Version={Version})。", this._latestVersion);
			return;
		}

		var dbVersion = await db.DbVersions
			.FirstOrDefaultAsync(x => x.Id == DatabaseMigrationRegistry.DbVersionRecordId, cancellationToken)
			.ConfigureAwait(false);
		var currentVersion = dbVersion?.Version ?? DatabaseMigrationRegistry.InitialVersion;

		if (currentVersion > this._latestVersion) {
			// 新しいアプリで更新された DB を古いアプリのまま使い続けると、未知のスキーマに対する書き込みでデータを壊す恐れがあるため処理を止める
			this._logger.LogError(
				"データベースのバージョン ({CurrentVersion}) がこのアプリケーションの対応バージョン ({LatestVersion}) より新しいため、データ保護のため処理を中止します。",
				currentVersion,
				this._latestVersion);
			throw new DatabaseVersionTooNewException(currentVersion, this._latestVersion);
		}

		if (currentVersion == this._latestVersion) {
			if (dbVersion == null) {
				await this.EnsureInitialDbVersionRecordAsync(db, cancellationToken).ConfigureAwait(false);
			}
			return;
		}

		var pendingMigrations = this._migrations
			.Where(m => m.TargetVersion > currentVersion && m.TargetVersion <= this._latestVersion)
			.ToArray();

		if (pendingMigrations.Length > 0 && backupSourceFilePath != null) {
			await this.BackupDatabaseAsync(db, backupSourceFilePath, currentVersion, cancellationToken).ConfigureAwait(false);
		}

		foreach (var migration in pendingMigrations) {
			this._logger.LogInformation(
				"データベースマイグレーションを実行します (TargetVersion={TargetVersion}): {Description}",
				migration.TargetVersion,
				migration.Description);

			await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
			try {
				await migration.ApplyAsync(db, cancellationToken).ConfigureAwait(false);

				if (dbVersion == null) {
					dbVersion = new DbVersion {
						Id = DatabaseMigrationRegistry.DbVersionRecordId,
						Version = migration.TargetVersion
					};
					db.DbVersions.Add(dbVersion);
				} else {
					dbVersion.Version = migration.TargetVersion;
				}

				await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
				await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
			} catch {
				await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
				db.ChangeTracker.Clear();
				throw;
			}
		}

		this._logger.LogInformation(
			"データベースマイグレーションが完了しました ({FromVersion} -> {ToVersion})。",
			currentVersion,
			this._latestVersion);
	}

	/// <summary>
	/// マイグレーション適用前の DB を同じフォルダにバックアップします。
	/// 接続中でも整合性のとれたコピーを得るため、ファイルコピーではなく SQLite の <c>VACUUM INTO</c> を使用します。
	/// バックアップに失敗した場合は、復旧手段のないままスキーマを書き換えないよう例外をそのまま送出します。
	/// </summary>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="databaseFilePath">バックアップ対象の DB ファイルパス。</param>
	/// <param name="currentVersion">マイグレーション前の DB バージョン。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	private async Task BackupDatabaseAsync(MediaDeckDbContext db, string databaseFilePath, int currentVersion, CancellationToken cancellationToken) {
		var backupPath = CreateBackupFilePath(databaseFilePath, currentVersion, DateTime.Now);
		this._logger.LogInformation(
			"マイグレーション前にデータベースをバックアップします (Version={Version}): {BackupPath}",
			currentVersion,
			backupPath);
		await db.Database.ExecuteSqlRawAsync("VACUUM INTO {0}", [backupPath], cancellationToken).ConfigureAwait(false);
	}

	/// <summary>
	/// マイグレーション前バックアップのファイルパスを生成します。既存ファイルと重複する場合は連番を付与します。
	/// </summary>
	/// <param name="databaseFilePath">バックアップ対象の DB ファイルパス。</param>
	/// <param name="currentVersion">マイグレーション前の DB バージョン。</param>
	/// <param name="timestamp">ファイル名に含める日時。</param>
	/// <returns>まだ存在しないバックアップファイルのフルパス。</returns>
	internal static string CreateBackupFilePath(string databaseFilePath, int currentVersion, DateTime timestamp) {
		var basePath = $"{Path.GetFullPath(databaseFilePath)}.bak-v{currentVersion}-{timestamp:yyyyMMdd-HHmmss}";
		var candidate = basePath;
		for (var i = 1; File.Exists(candidate); i++) {
			candidate = $"{basePath}-{i}";
		}
		return candidate;
	}

	/// <summary>
	/// 新規作成またはバージョンレコード未登録の最新 DB に対して初期バージョンレコードを登録します。
	/// </summary>
	/// <param name="db">データベースコンテキスト。</param>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	private async Task EnsureInitialDbVersionRecordAsync(MediaDeckDbContext db, CancellationToken cancellationToken) {
		await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
		try {
			var existing = await db.DbVersions
				.FirstOrDefaultAsync(x => x.Id == DatabaseMigrationRegistry.DbVersionRecordId, cancellationToken)
				.ConfigureAwait(false);
			if (existing == null) {
				db.DbVersions.Add(new DbVersion {
					Id = DatabaseMigrationRegistry.DbVersionRecordId,
					Version = this._latestVersion
				});
				await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
			}
			await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
		} catch {
			await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
			db.ChangeTracker.Clear();
			throw;
		}
	}
}