using MediaDeck.Common.Base;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Database.Migrations;
using Microsoft.Extensions.Logging;

namespace MediaDeck.Core.Services.Database;

/// <summary>
/// データベースのバックアップの作成・一覧取得・削除を行うサービス。
/// </summary>
[Inject(InjectServiceLifetime.Singleton)]
public class DatabaseBackupService : ServiceBase {
	private readonly IDbContextFactory<MediaDeckDbContext> _dbFactory;
	private readonly IAppPathProvider _appPathProvider;
	private readonly IRecycleBinService _recycleBinService;
	private readonly ILogger<DatabaseBackupService> _logger;
	private readonly SemaphoreSlim _createLock;

	/// <summary>
	/// <see cref="DatabaseBackupService"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">データベースコンテキストファクトリ。</param>
	/// <param name="appPathProvider">データベースの場所を取得するためのパスプロバイダー。</param>
	/// <param name="recycleBinService">ごみ箱への移動サービス。</param>
	/// <param name="logger">ロガー。</param>
	public DatabaseBackupService(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		IAppPathProvider appPathProvider,
		IRecycleBinService recycleBinService,
		ILogger<DatabaseBackupService> logger) {
		this._dbFactory = dbFactory;
		this._appPathProvider = appPathProvider;
		this._recycleBinService = recycleBinService;
		this._logger = logger;
		this._createLock = new SemaphoreSlim(1, 1).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 今のデータベースのバックアップを作成します。アプリの使用中でも、作成を始めた時点の内容がそろったものになります。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン。</param>
	/// <returns>作成処理を表すタスク。</returns>
	public Task CreateBackupAsync(CancellationToken cancellationToken = default) {
		// SQLite の処理は非同期メソッドでも呼び出し元のスレッドで動くため、画面を止めないよう別のスレッドで行う
		return Task.Run(async () => {
			// メンテナンス画面を開き直して続けて作られても、同じ一時ファイルを取り合わないようにする
			await this._createLock.WaitAsync(cancellationToken).ConfigureAwait(false);
			try {
				await using var db = await this._dbFactory.CreateDbContextAsync(cancellationToken).ConfigureAwait(false);
				// 使用中のデータベースは、起動時に必ず最新のバージョンへ更新されている
				var backupPath = await DatabaseBackupStorage
					.WriteAsync(db, this._appPathProvider.DatabaseFilePath, DatabaseBackupKind.Manual, DatabaseMigrationRegistry.LatestVersion, cancellationToken)
					.ConfigureAwait(false);
				this._logger.LogInformation("データベースのバックアップを作成しました: {BackupPath}", backupPath);
			} finally {
				this._createLock.Release();
			}
		}, cancellationToken);
	}

	/// <summary>
	/// バックアップの一覧を、新しいものから順に取得します。
	/// データベースと同じフォルダにあるファイルのうち、バックアップの名前の形式に合うものだけを対象にします。
	/// </summary>
	/// <returns>バックアップの一覧。</returns>
	public IReadOnlyList<DatabaseBackupFile> GetBackups() {
		var databaseFile = new FileInfo(this._appPathProvider.DatabaseFilePath);
		if (databaseFile.Directory is not { Exists: true } directory) {
			return [];
		}

		return [.. directory.EnumerateFiles($"{databaseFile.Name}{DatabaseBackupStorage.SearchSuffix}")
			.Select(x => DatabaseBackupStorage.TryParse(databaseFile.Name, x))
			.OfType<DatabaseBackupFile>()
			.OrderByDescending(x => x.CreatedAt)
			.ThenByDescending(x => x.FilePath, StringComparer.Ordinal)];
	}

	/// <summary>
	/// バックアップをごみ箱へ移動します。
	/// シェルの警告ダイアログ（ごみ箱へ送れない場所の完全削除の確認）を正しく出すため、UI スレッドで呼び出してください。
	/// </summary>
	/// <param name="backup">対象のバックアップ。</param>
	/// <returns>元の場所から無くなった場合は <c>true</c>。使用中などで残っている場合は <c>false</c>。</returns>
	public bool MoveToRecycleBin(DatabaseBackupFile backup) {
		ArgumentNullException.ThrowIfNull(backup);
		return this._recycleBinService.MoveToRecycleBin([backup.FilePath]).Count > 0;
	}
}