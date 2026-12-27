using MediaDeck.Composition.Database.Migrations;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.Database;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="DatabaseRestoreService"/> の単体テスト。実際のファイルのデータベースで、予約から次の起動での入れ替えまでを確かめます。
/// </summary>
public sealed class DatabaseRestoreServiceTests : IAsyncLifetime {
	private readonly StubAppPathProvider _pathProvider = new();
	private readonly FileTestDbFactory _dbFactory;
	private readonly DatabaseMigrationService _migrationService;
	private readonly DatabaseBackupService _backupService;
	private readonly DatabaseRestoreService _service;

	/// <summary>
	/// <see cref="DatabaseRestoreServiceTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DatabaseRestoreServiceTests() {
		this._dbFactory = new FileTestDbFactory(this._pathProvider.DatabaseFilePath);
		this._migrationService = new DatabaseMigrationService(this._dbFactory, NullLogger<DatabaseMigrationService>.Instance);
		this._backupService = new DatabaseBackupService(this._dbFactory, this._pathProvider, Mock.Of<IRecycleBinService>(), NullLogger<DatabaseBackupService>.Instance);
		this._service = this.CreateService(this._migrationService);
	}

	/// <summary>
	/// 「backup」という内容のバックアップを作り、そのあとデータベースの内容を「current」に変えておきます。
	/// </summary>
	/// <returns>準備を表すタスク。</returns>
	public async Task InitializeAsync() {
		await this._service.InitializeDatabaseAsync();
		await this.SetContentsAsync("backup");
		await this._backupService.CreateBackupAsync();
		await this.SetContentsAsync("current");
	}

	/// <inheritdoc />
	public Task DisposeAsync() {
		this._service.Dispose();
		this._backupService.Dispose();
		this._migrationService.Dispose();
		this._pathProvider.Cleanup();
		return Task.CompletedTask;
	}

	/// <summary>
	/// 復元を予約していない起動では、データベースにも結果にも影響しないことを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_WithoutReservation_KeepsDatabase() {
		await this._service.InitializeDatabaseAsync();

		(await ReadContentsAsync(this._pathProvider.DatabaseFilePath)).ShouldBe("current");
		this._service.Outcome.ShouldBeNull();
		this._backupService.GetBackups().Count.ShouldBe(1);
	}

	/// <summary>
	/// 予約だけではデータベースを変えず、次の起動で入れ替わること、復元前のデータベースがバックアップとして残ること、
	/// 復元したバックアップも残ること、その次の起動では復元を繰り返さないことを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_RestoresReservedBackupAndKeepsPreviousDatabase() {
		var backup = this._backupService.GetBackups().Single();
		(await this._service.CheckAsync(backup)).ShouldBe(DatabaseBackupCheckResult.Restorable);
		this._service.Reserve(backup);
		(await ReadContentsAsync(this._pathProvider.DatabaseFilePath)).ShouldBe("current");

		await this._service.InitializeDatabaseAsync();

		(await ReadContentsAsync(this._pathProvider.DatabaseFilePath)).ShouldBe("backup");
		this._service.Outcome.ShouldBe(new DatabaseRestoreOutcome(true, backup.CreatedAt));
		var backups = this._backupService.GetBackups();
		backups.Select(x => x.Kind).ShouldBe([DatabaseBackupKind.BeforeRestore, DatabaseBackupKind.Manual], ignoreOrder: true);
		(await ReadContentsAsync(backups.Single(x => x.Kind == DatabaseBackupKind.BeforeRestore).FilePath)).ShouldBe("current");

		await this.SetContentsAsync("edited");
		using var nextLaunch = this.CreateService(this._migrationService);
		await nextLaunch.InitializeDatabaseAsync();
		(await ReadContentsAsync(this._pathProvider.DatabaseFilePath)).ShouldBe("edited");
		nextLaunch.Outcome.ShouldBeNull();
		this.GetWorkFiles().ShouldBeEmpty();
	}

	/// <summary>
	/// 復元したあとに、復元前のデータベースにも戻せることを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_CanGoBackToPreviousDatabase() {
		this._service.Reserve(this._backupService.GetBackups().Single());
		await this._service.InitializeDatabaseAsync();

		var previous = this._backupService.GetBackups().Single(x => x.Kind == DatabaseBackupKind.BeforeRestore);
		(await this._service.CheckAsync(previous)).ShouldBe(DatabaseBackupCheckResult.Restorable);
		this._service.Reserve(previous);
		await this._service.InitializeDatabaseAsync();

		(await ReadContentsAsync(this._pathProvider.DatabaseFilePath)).ShouldBe("current");
	}

	/// <summary>
	/// 前回異常終了して本体に取り込まれていない変更（WAL）が残っていても、復元前のバックアップに含まれ、
	/// 復元したデータベースには混ざらないことを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_KeepsUnmergedChangesInPreviousDatabase() {
		var databaseFilePath = this._pathProvider.DatabaseFilePath;
		// 接続を開いたままファイルを写すと、異常終了した直後と同じ状態（WAL に変更が残った状態）になる
		var crashedDirectory = Path.Combine(this._pathProvider.BaseDirectory, "crashed");
		Directory.CreateDirectory(crashedDirectory);
		await using (var db = this._dbFactory.CreateDbContext()) {
			await db.Database.OpenConnectionAsync();
			(await db.TagCategories.SingleAsync()).TagCategoryName = "unmerged";
			await db.SaveChangesAsync();
			foreach (var suffix in new[] { "", "-wal" }) {
				File.Copy(databaseFilePath + suffix, Path.Combine(crashedDirectory, "pix.db" + suffix));
			}
		}
		foreach (var suffix in new[] { "", "-wal" }) {
			File.Copy(Path.Combine(crashedDirectory, "pix.db" + suffix), databaseFilePath + suffix, overwrite: true);
		}
		new FileInfo($"{databaseFilePath}-wal").Length.ShouldBeGreaterThan(0);

		this._service.Reserve(this._backupService.GetBackups().Single());
		await this._service.InitializeDatabaseAsync();

		(await ReadContentsAsync(databaseFilePath)).ShouldBe("backup");
		var previous = this._backupService.GetBackups().Single(x => x.Kind == DatabaseBackupKind.BeforeRestore);
		(await ReadContentsAsync(previous.FilePath)).ShouldBe("unmerged");
	}

	/// <summary>
	/// 古いバージョンのバックアップを復元すると、今のバージョンへ更新されることを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_UpgradesOldBackup() {
		var backup = this._backupService.GetBackups().Single();
		var oldVersion = DatabaseMigrationRegistry.LatestVersion - 1;
		await ExecuteAsync(backup.FilePath, $"ALTER TABLE MediaItems DROP COLUMN LastViewedTime; DROP TABLE MediaItemViewHistories; UPDATE DbVersions SET Version = {oldVersion};");

		(await this._service.CheckAsync(backup)).ShouldBe(DatabaseBackupCheckResult.Restorable);
		this._service.Reserve(backup);
		await this._service.InitializeDatabaseAsync();

		await using var db = this._dbFactory.CreateDbContext();
		(await db.DbVersions.SingleAsync()).Version.ShouldBe(DatabaseMigrationRegistry.LatestVersion);
		(await ReadContentsAsync(this._pathProvider.DatabaseFilePath)).ShouldBe("backup");
		this._service.Outcome.ShouldNotBeNull().IsSucceeded.ShouldBeTrue();
	}

	/// <summary>
	/// 復元したデータベースを今のバージョンへ更新できなかった場合に、復元前のデータベースに戻して起動することを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_WhenRestoredDatabaseCannotBeUsed_GoesBackToPreviousDatabase() {
		var databaseFilePath = this._pathProvider.DatabaseFilePath;
		var migration = new Mock<IDatabaseMigrationService>();
		migration.Setup(x => x.InitializeAsync(databaseFilePath, It.IsAny<CancellationToken>())).Returns(async () => {
			if (await ReadContentsAsync(databaseFilePath) == "backup") {
				throw new InvalidOperationException("migration failed");
			}
		});
		using var service = this.CreateService(migration.Object);
		service.Reserve(this._backupService.GetBackups().Single());

		await service.InitializeDatabaseAsync();

		(await ReadContentsAsync(databaseFilePath)).ShouldBe("current");
		service.Outcome.ShouldBe(new DatabaseRestoreOutcome(false, null));
		this._backupService.GetBackups().Single().Kind.ShouldBe(DatabaseBackupKind.Manual);
		this.GetWorkFiles().ShouldBeEmpty();
	}

	/// <summary>
	/// 復元と関係のない初期化の失敗は、そのまま呼び出し元へ伝えることを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_WithoutReservation_PropagatesFailure() {
		var migration = new Mock<IDatabaseMigrationService>();
		migration.Setup(x => x.InitializeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("failed"));
		using var service = this.CreateService(migration.Object);

		await Should.ThrowAsync<InvalidOperationException>(() => service.InitializeDatabaseAsync());
	}

	/// <summary>
	/// 今のデータベースが壊れていてバージョンも読み取れない場合に、復元を続けることと、
	/// 壊れたデータベースを取り込まれていない変更（WAL）と一緒に残し、復元できるバックアップとしては扱わないことを検証します。
	/// </summary>
	/// <param name="damage">壊し方。</param>
	[Theory]
	[InlineData(DatabaseDamage.Header)]
	[InlineData(DatabaseDamage.VersionTable)]
	[InlineData(DatabaseDamage.MissingVersionTable)]
	public async Task InitializeDatabaseAsync_WhenCurrentDatabaseIsUnreadable_KeepsItAndRestores(DatabaseDamage damage) {
		var databaseFilePath = this._pathProvider.DatabaseFilePath;
		await DamageAsync(databaseFilePath, damage);
		if (damage == DatabaseDamage.Header) {
			// 内容は読み取れなくても、復旧に使えるかもしれないため、消さずに残す
			File.WriteAllText($"{databaseFilePath}-wal", "unmerged changes");
		}
		var damagedLength = new FileInfo(databaseFilePath).Length;

		this._service.Reserve(this._backupService.GetBackups().Single());
		await this._service.InitializeDatabaseAsync();

		(await ReadContentsAsync(databaseFilePath)).ShouldBe("backup");
		this._service.Outcome.ShouldNotBeNull().IsSucceeded.ShouldBeTrue();
		this._backupService.GetBackups().Single().Kind.ShouldBe(DatabaseBackupKind.Manual);
		var kept = Directory.GetFiles(this._pathProvider.BaseDirectory, "pix.db.corrupted-*");
		new FileInfo(kept.Single(x => !x.EndsWith("-wal", StringComparison.Ordinal))).Length.ShouldBe(damagedLength);
		if (damage == DatabaseDamage.Header) {
			File.ReadAllText(kept.Single(x => x.EndsWith("-wal", StringComparison.Ordinal))).ShouldBe("unmerged changes");
		}
		this.GetWorkFiles().ShouldBeEmpty();
	}

	/// <summary>
	/// 壊れたデータベースの代わりに復元したものも使えなかった場合に、壊れたデータベースを取り込まれていない変更（WAL）と一緒に元に戻し、
	/// 起動の失敗として伝えることを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_WhenBothDatabasesAreUnusable_PutsUnreadableDatabaseBack() {
		var databaseFilePath = this._pathProvider.DatabaseFilePath;
		await DamageAsync(databaseFilePath, DatabaseDamage.Header);
		File.WriteAllText($"{databaseFilePath}-wal", "unmerged changes");
		var damaged = File.ReadAllBytes(databaseFilePath);
		var migration = new Mock<IDatabaseMigrationService>();
		migration.Setup(x => x.InitializeAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ThrowsAsync(new InvalidOperationException("failed"));
		using var service = this.CreateService(migration.Object);
		service.Reserve(this._backupService.GetBackups().Single());

		await Should.ThrowAsync<InvalidOperationException>(() => service.InitializeDatabaseAsync());

		File.ReadAllBytes(databaseFilePath).ShouldBe(damaged);
		File.ReadAllText($"{databaseFilePath}-wal").ShouldBe("unmerged changes");
		Directory.GetFiles(this._pathProvider.BaseDirectory, "pix.db.corrupted-*").ShouldBeEmpty();
		this._backupService.GetBackups().Single().Kind.ShouldBe(DatabaseBackupKind.Manual);
	}

	/// <summary>
	/// 今のデータベースを別のプロセスが使っているときは、壊れているとはみなさず、復元を取り消してそのまま残すことを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_WhenCurrentDatabaseIsInUse_DoesNotReplaceIt() {
		var databaseFilePath = this._pathProvider.DatabaseFilePath;
		this._service.Reserve(this._backupService.GetBackups().Single());

		await using (var db = this._dbFactory.CreateDbContext()) {
			await db.Database.OpenConnectionAsync();
			await using var transaction = await db.Database.BeginTransactionAsync();
			await db.TagCategories.ExecuteUpdateAsync(x => x.SetProperty(c => c.Detail, "editing"));
			using var service = this.CreateService(Mock.Of<IDatabaseMigrationService>());

			await service.InitializeDatabaseAsync();

			service.Outcome.ShouldBe(new DatabaseRestoreOutcome(false, null));
		}

		(await ReadContentsAsync(databaseFilePath)).ShouldBe("current");
		Directory.GetFiles(this._pathProvider.BaseDirectory, "pix.db.corrupted-*").ShouldBeEmpty();
	}

	/// <summary>
	/// 起動の失敗がデータベースの破損によるものであれば、復元できる最も新しいバックアップと、データベースの場所を案内することを検証します。
	/// </summary>
	/// <param name="damage">壊し方。</param>
	[Theory]
	[InlineData(DatabaseDamage.Header)]
	[InlineData(DatabaseDamage.VersionTable)]
	public async Task RecoveryGuide_WhenDatabaseIsDamaged_ShowsLatestRestorableBackup(DatabaseDamage damage) {
		var restorable = this._backupService.GetBackups().Single();
		// 壊れているものと、このアプリでは開けないものは、新しくても案内しない
		var newer = restorable.CreatedAt.AddDays(1);
		var broken = DatabaseBackupStorage.CreateFilePath(this._pathProvider.DatabaseFilePath, DatabaseBackupKind.BeforeRestore, DatabaseMigrationRegistry.LatestVersion, newer);
		File.WriteAllText(broken, "this is not a database file, so SQLite refuses to read it.");
		File.Copy(restorable.FilePath, DatabaseBackupStorage.CreateFilePath(this._pathProvider.DatabaseFilePath, DatabaseBackupKind.Manual, DatabaseMigrationRegistry.LatestVersion + 1, newer));
		await DamageAsync(this._pathProvider.DatabaseFilePath, damage);
		var exception = await Should.ThrowAsync<Exception>(() => this._service.InitializeDatabaseAsync());

		(await this.CreateGuideMessageAsync(exception)).ShouldBe(
			$"App_StartupError_DatabaseCorrupted|{this._pathProvider.BaseDirectory}|pix.db|{Path.GetFileName(restorable.FilePath)}");
	}

	/// <summary>
	/// 復元できるバックアップが無い場合は、無いことを案内することを検証します。
	/// </summary>
	[Fact]
	public async Task RecoveryGuide_WithoutRestorableBackup_TellsNoBackup() {
		TestFiles.Delete(this._backupService.GetBackups().Single().FilePath);
		await DamageAsync(this._pathProvider.DatabaseFilePath, DatabaseDamage.Header);
		var exception = await Should.ThrowAsync<Exception>(() => this._service.InitializeDatabaseAsync());

		(await this.CreateGuideMessageAsync(exception)).ShouldBe(
			$"App_StartupError_DatabaseCorrupted_NoBackup|{this._pathProvider.BaseDirectory}|pix.db");
	}

	/// <summary>
	/// データベースの破損と関係のない失敗では、バックアップから戻す案内を出さないことを検証します。
	/// </summary>
	[Fact]
	public async Task RecoveryGuide_WhenDatabaseIsNotDamaged_ReturnsNull() {
		(await this.CreateGuideMessageAsync(new InvalidOperationException("failed"))).ShouldBeNull();
		// 5 は SQLITE_BUSY（使用中）
		(await this.CreateGuideMessageAsync(new SqliteException("database is locked", 5))).ShouldBeNull();
		(await this.CreateGuideMessageAsync(new DatabaseVersionTooNewException(99, 1))).ShouldBeNull();
	}

	/// <summary>
	/// 予約したあとにバックアップが使えなくなっていた場合に、今のデータベースのまま起動し、次の起動では繰り返さないことを検証します。
	/// </summary>
	/// <param name="contents">バックアップの中身。<c>null</c> の場合はファイルを消す。</param>
	[Theory]
	[InlineData(null)]
	[InlineData("this is not a database file, so SQLite refuses to read it.")]
	public async Task InitializeDatabaseAsync_WhenBackupIsUnusable_KeepsDatabase(string? contents) {
		var backup = this._backupService.GetBackups().Single();
		this._service.Reserve(backup);
		TestFiles.Delete(backup.FilePath);
		if (contents is not null) {
			File.WriteAllText(backup.FilePath, contents);
		}

		await this._service.InitializeDatabaseAsync();

		(await ReadContentsAsync(this._pathProvider.DatabaseFilePath)).ShouldBe("current");
		this._service.Outcome.ShouldBe(new DatabaseRestoreOutcome(false, null));
		this._backupService.GetBackups().ShouldNotContain(x => x.Kind == DatabaseBackupKind.BeforeRestore);
		this.GetWorkFiles().ShouldBeEmpty();
	}

	/// <summary>
	/// 予約のファイルが書き換えられても、同じフォルダのバックアップ以外は読み込まないことを検証します。
	/// </summary>
	/// <param name="request">予約のファイルの内容。</param>
	[Theory]
	[InlineData("")]
	[InlineData("pix.db")]
	[InlineData("../other.db")]
	[InlineData("other/pix.db.bak-v12-20260102-030405")]
	public async Task InitializeDatabaseAsync_WhenReservationIsNotBackup_KeepsDatabase(string request) {
		var otherDirectory = Path.Combine(this._pathProvider.BaseDirectory, "other");
		Directory.CreateDirectory(otherDirectory);
		File.Copy(this._backupService.GetBackups().Single().FilePath, Path.Combine(otherDirectory, "pix.db.bak-v12-20260102-030405"));
		File.WriteAllText($"{this._pathProvider.DatabaseFilePath}.restore-request", request);

		await this._service.InitializeDatabaseAsync();

		(await ReadContentsAsync(this._pathProvider.DatabaseFilePath)).ShouldBe("current");
		this._service.Outcome.ShouldBe(new DatabaseRestoreOutcome(false, null));
	}

	/// <summary>
	/// 今のデータベースを別のプロセスが使っていてバックアップとして残せない場合は、復元しないことを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_WhenCurrentDatabaseCannotBeKept_DoesNotRestore() {
		this._service.Reserve(this._backupService.GetBackups().Single());
		await using (var db = this._dbFactory.CreateDbContext()) {
			await db.Database.OpenConnectionAsync();
			await using var transaction = await db.Database.BeginTransactionAsync();
			await db.TagCategories.CountAsync();
			using var service = this.CreateService(Mock.Of<IDatabaseMigrationService>());
			await service.InitializeDatabaseAsync();
			service.Outcome.ShouldBe(new DatabaseRestoreOutcome(false, null));
		}

		(await ReadContentsAsync(this._pathProvider.DatabaseFilePath)).ShouldBe("current");
		this._backupService.GetBackups().Single().Kind.ShouldBe(DatabaseBackupKind.Manual);
	}

	/// <summary>
	/// 今のデータベースの名前を変えた直後にアプリが終了しても、次の起動で空のデータベースを作らず、入れ替えを済ませることを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_WhenPreviousReplacementWasInterrupted_FinishesIt() {
		var databaseFilePath = this._pathProvider.DatabaseFilePath;
		File.Copy(this._backupService.GetBackups().Single().FilePath, $"{databaseFilePath}.restore.tmp");
		TestFiles.Move(databaseFilePath, DatabaseBackupStorage.CreateFilePath(databaseFilePath, DatabaseBackupKind.BeforeRestore, 12, new DateTime(2026, 1, 2, 3, 4, 5)));

		await this._service.InitializeDatabaseAsync();

		(await ReadContentsAsync(databaseFilePath)).ShouldBe("backup");
		this.GetWorkFiles().ShouldBeEmpty();
	}

	/// <summary>
	/// 予約を消した直後（今のデータベースの名前を変える前）にアプリが終了していた場合に、復元できなかったと分かることと、
	/// 残った一時ファイルを片付けて、あとでデータベースを消してもそのときの内容が戻らないことを検証します。
	/// </summary>
	[Fact]
	public async Task InitializeDatabaseAsync_WhenInterruptedBeforeReplacement_DiscardsTemporaryFile() {
		var databaseFilePath = this._pathProvider.DatabaseFilePath;
		File.Copy(this._backupService.GetBackups().Single().FilePath, $"{databaseFilePath}.restore.tmp");

		await this._service.InitializeDatabaseAsync();

		(await ReadContentsAsync(databaseFilePath)).ShouldBe("current");
		this._service.Outcome.ShouldBe(new DatabaseRestoreOutcome(false, null));
		this.GetWorkFiles().ShouldBeEmpty();
	}

	/// <summary>
	/// 新しいバージョンのアプリで作られたバックアップと、壊れている・無くなっているバックアップを、復元の前に見分けることを検証します。
	/// </summary>
	[Fact]
	public async Task CheckAsync_DetectsUnusableBackups() {
		var backup = this._backupService.GetBackups().Single();

		await ExecuteAsync(backup.FilePath, $"UPDATE DbVersions SET Version = {DatabaseMigrationRegistry.LatestVersion + 1};");
		(await this._service.CheckAsync(backup)).ShouldBe(DatabaseBackupCheckResult.TooNew);

		await ExecuteAsync(backup.FilePath, $"UPDATE DbVersions SET Version = {DatabaseMigrationRegistry.LatestVersion};");
		(await this._service.CheckAsync(backup)).ShouldBe(DatabaseBackupCheckResult.Restorable);
		CorruptTable(backup.FilePath, "TagCategories");
		(await this._service.CheckAsync(backup)).ShouldBe(DatabaseBackupCheckResult.Unreadable);

		File.WriteAllText(backup.FilePath, string.Empty);
		(await this._service.CheckAsync(backup)).ShouldBe(DatabaseBackupCheckResult.Unreadable);

		TestFiles.Delete(backup.FilePath);
		(await this._service.CheckAsync(backup)).ShouldBe(DatabaseBackupCheckResult.Unreadable);
		File.Exists(backup.FilePath).ShouldBeFalse();
	}

	/// <summary>
	/// 復元サービスを作ります。作り直すと、アプリを起動し直したときと同じになります。
	/// </summary>
	/// <param name="migrationService">データベースの初期化を行うサービス。</param>
	/// <returns>復元サービス。</returns>
	private DatabaseRestoreService CreateService(IDatabaseMigrationService migrationService) {
		return new DatabaseRestoreService(this._pathProvider, migrationService, NullLogger<DatabaseRestoreService>.Instance);
	}

	/// <summary>
	/// 起動に失敗したときの案内を作ります。文言は、リソースキーと引数を <c>|</c> でつないだものになります。
	/// </summary>
	/// <param name="exception">起動の失敗の原因。</param>
	/// <returns>案内。破損による失敗でない場合は <c>null</c>。</returns>
	private async Task<string?> CreateGuideMessageAsync(Exception exception) {
		var stringProvider = new Mock<IStringProvider>();
		stringProvider
			.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns((string key, object?[] args) => string.Join('|', args.Prepend(key)));
		using var guide = new DatabaseRecoveryGuide(this._pathProvider, this._backupService, this._service, stringProvider.Object);
		return await guide.CreateMessageAsync(exception);
	}

	/// <summary>
	/// データベースを、起動できないように壊します。
	/// </summary>
	/// <param name="filePath">データベースファイルのパス。</param>
	/// <param name="damage">壊し方。</param>
	/// <returns>処理を表すタスク。</returns>
	private static async Task DamageAsync(string filePath, DatabaseDamage damage) {
		switch (damage) {
			case DatabaseDamage.Header:
				// 実行した SQL が WAL に残っていると、あとで本体の先頭が書き直されるため、先に取り込む
				await ExecuteAsync(filePath, "PRAGMA journal_mode=DELETE;");
				using (var stream = TestFiles.OpenExclusive(filePath)) {
					stream.Write([.. Enumerable.Repeat((byte)0xFF, 100)]);
				}
				break;
			case DatabaseDamage.VersionTable:
				await ExecuteAsync(filePath, "PRAGMA journal_mode=DELETE;");
				CorruptTable(filePath, "DbVersions");
				break;
			default:
				await ExecuteAsync(filePath, "DROP TABLE DbVersions;");
				break;
		}
	}

	/// <summary>
	/// 復元やバックアップの途中でだけ使うファイルのうち、残っているものを取得します。
	/// </summary>
	/// <returns>残っているファイルのパス。</returns>
	private string[] GetWorkFiles() {
		return [.. Directory.GetFiles(this._pathProvider.BaseDirectory).Where(x => x.EndsWith(".tmp", StringComparison.Ordinal) || x.EndsWith(".restore-request", StringComparison.Ordinal))];
	}

	/// <summary>
	/// データベースの内容を、見分けるための文字列にします。
	/// </summary>
	/// <param name="contents">内容を表す文字列。</param>
	/// <returns>書き込みを表すタスク。</returns>
	private async Task SetContentsAsync(string contents) {
		await using var db = this._dbFactory.CreateDbContext();
		await db.TagCategories.ExecuteDeleteAsync();
		db.TagCategories.Add(new TagCategory { TagCategoryName = contents, Detail = string.Empty, Tags = [] });
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// データベースの内容を表す文字列を読み取ります。
	/// </summary>
	/// <param name="filePath">データベースファイルのパス。</param>
	/// <returns>内容を表す文字列。</returns>
	private static async Task<string> ReadContentsAsync(string filePath) {
		await using var db = new FileTestDbFactory(filePath).CreateDbContext();
		return (await db.TagCategories.SingleAsync()).TagCategoryName;
	}

	/// <summary>
	/// データベースファイルに対して SQL を実行します。
	/// </summary>
	/// <param name="filePath">データベースファイルのパス。</param>
	/// <param name="sql">実行する SQL。</param>
	/// <returns>実行を表すタスク。</returns>
	private static async Task ExecuteAsync(string filePath, string sql) {
		await using var db = new FileTestDbFactory(filePath).CreateDbContext();
		await db.Database.ExecuteSqlRawAsync(sql);
	}

	/// <summary>
	/// 指定したテーブルのページを壊します。ファイルの先頭とバージョンの記録はそのままなので、開くだけでは壊れていると分かりません。
	/// </summary>
	/// <param name="filePath">データベースファイルのパス。</param>
	/// <param name="tableName">壊すテーブル。</param>
	private static void CorruptTable(string filePath, string tableName) {
		using var db = new FileTestDbFactory(filePath).CreateDbContext();
		var pageSize = db.Database.SqlQueryRaw<int>("SELECT page_size AS Value FROM pragma_page_size").Single();
		var rootPage = db.Database.SqlQueryRaw<int>("SELECT rootpage AS Value FROM sqlite_master WHERE name = {0}", tableName).Single();
		using var stream = TestFiles.OpenExclusive(filePath);
		stream.Position = (long)(rootPage - 1) * pageSize;
		stream.Write([.. Enumerable.Repeat((byte)0xFF, pageSize)]);
	}

	/// <summary>
	/// テストで使う、データベースの壊し方。
	/// </summary>
	public enum DatabaseDamage {
		/// <summary>
		/// ファイルの先頭を壊す。SQLite はデータベースのファイルとして認識できない。
		/// </summary>
		Header,

		/// <summary>
		/// バージョンの表のページを壊す。開くことはできるが、バージョンを読み取れない。
		/// </summary>
		VersionTable,

		/// <summary>
		/// バージョンの表を消す。
		/// </summary>
		MissingVersionTable,
	}
}