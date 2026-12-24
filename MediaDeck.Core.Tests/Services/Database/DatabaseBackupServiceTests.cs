using MediaDeck.Composition.Database.Migrations;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.Database;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="DatabaseBackupService"/> の単体テスト。
/// </summary>
public sealed class DatabaseBackupServiceTests : IDisposable {
	private readonly StubAppPathProvider _pathProvider = new();
	private readonly Mock<IRecycleBinService> _recycleBin = new();
	private readonly FileTestDbFactory _dbFactory;
	private readonly DatabaseBackupService _service;

	/// <summary>
	/// <see cref="DatabaseBackupServiceTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DatabaseBackupServiceTests() {
		this._dbFactory = new FileTestDbFactory(this._pathProvider.DatabaseFilePath);
		this._service = new DatabaseBackupService(this._dbFactory, this._pathProvider, this._recycleBin.Object, NullLogger<DatabaseBackupService>.Instance);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._service.Dispose();
		this._pathProvider.Cleanup();
	}

	/// <summary>
	/// 使用中のデータベースのバックアップを作り、まだ本体に取り込まれていない変更（WAL）も含まれること、
	/// 手動で作ったものとして一覧に出ること、一時ファイルが残らないことを検証します。
	/// </summary>
	[Fact]
	public async Task CreateBackupAsync_SavesCurrentContents() {
		await using var db = this._dbFactory.CreateDbContext();
		await db.Database.EnsureCreatedAsync();
		DatabaseMaintenance.EnableWriteAheadLog(db);
		db.TagCategories.Add(new TagCategory { TagCategoryName = "saved", Detail = string.Empty, Tags = [] });
		await db.SaveChangesAsync();
		// 前回の途中でアプリが終了して残った、書きかけのファイル
		File.WriteAllText(DatabaseBackupStorage.GetTemporaryFilePath(this._pathProvider.DatabaseFilePath), "partial");

		await this._service.CreateBackupAsync();
		db.TagCategories.RemoveRange(db.TagCategories);
		await db.SaveChangesAsync();

		var backup = this._service.GetBackups().ShouldHaveSingleItem();
		backup.Kind.ShouldBe(DatabaseBackupKind.Manual);
		backup.DatabaseVersion.ShouldBe(DatabaseMigrationRegistry.LatestVersion);
		await using var backupDb = new FileTestDbFactory(backup.FilePath).CreateDbContext();
		(await backupDb.TagCategories.SingleAsync()).TagCategoryName.ShouldBe("saved");
		File.Exists(DatabaseBackupStorage.GetTemporaryFilePath(this._pathProvider.DatabaseFilePath)).ShouldBeFalse();
	}

	/// <summary>
	/// 続けて頼まれても、それぞれ別のバックアップになることを検証します。
	/// </summary>
	[Fact]
	public async Task CreateBackupAsync_WhenCalledConcurrently_CreatesSeparateBackups() {
		await using (var db = this._dbFactory.CreateDbContext()) {
			await db.Database.EnsureCreatedAsync();
		}

		await Task.WhenAll(this._service.CreateBackupAsync(), this._service.CreateBackupAsync());

		this._service.GetBackups().Count.ShouldBe(2);
	}

	/// <summary>
	/// 失敗した場合は例外で伝え、書きかけのファイルを残さないことを検証します。
	/// </summary>
	[Fact]
	public async Task CreateBackupAsync_WhenFailed_LeavesNoFile() {
		File.WriteAllText(this._pathProvider.DatabaseFilePath, "this is not a database file, so SQLite refuses to read it.");

		await Should.ThrowAsync<Microsoft.Data.Sqlite.SqliteException>(() => this._service.CreateBackupAsync());

		Directory.GetFiles(this._pathProvider.BaseDirectory).ShouldBe([this._pathProvider.DatabaseFilePath]);
	}

	/// <summary>
	/// 作られたきっかけごとの名前（同じ秒に作られた連番付きを含む）のバックアップを、新しい順に取得できることを検証します。
	/// </summary>
	[Fact]
	public void GetBackups_ReturnsBackupsNewestFirst() {
		var oldest = this.CreateBackup(9, new DateTime(2026, 1, 2, 3, 4, 5), 10);
		var manual = this.CreateBackup(10, new DateTime(2026, 5, 6, 7, 8, 9), 20, DatabaseBackupKind.Manual);
		var manualSameSecond = this.CreateBackup(10, new DateTime(2026, 5, 6, 7, 8, 9), 30, DatabaseBackupKind.Manual);
		var beforeRestore = this.CreateBackup(11, new DateTime(2026, 6, 7, 8, 9, 10), 40, DatabaseBackupKind.BeforeRestore);

		var backups = this._service.GetBackups();

		oldest.ShouldBe($"{this._pathProvider.DatabaseFilePath}.bak-v9-20260102-030405");
		manualSameSecond.ShouldBe($"{manual}-1");
		backups.ShouldBe([
			new DatabaseBackupFile(beforeRestore, DatabaseBackupKind.BeforeRestore, 11, new DateTime(2026, 6, 7, 8, 9, 10), 40),
			new DatabaseBackupFile(manualSameSecond, DatabaseBackupKind.Manual, 10, new DateTime(2026, 5, 6, 7, 8, 9), 30),
			new DatabaseBackupFile(manual, DatabaseBackupKind.Manual, 10, new DateTime(2026, 5, 6, 7, 8, 9), 20),
			new DatabaseBackupFile(oldest, DatabaseBackupKind.BeforeUpdate, 9, new DateTime(2026, 1, 2, 3, 4, 5), 10),
		]);
	}

	/// <summary>
	/// 使用中のデータベースや、名前の形式が違うファイルは、削除できてしまわないよう一覧に含めないことを検証します。
	/// </summary>
	/// <param name="suffix">データベースのファイル名に続く部分。</param>
	[Theory]
	[InlineData("-wal")]
	[InlineData(".bak")]
	[InlineData(".bak-v")]
	[InlineData(".bak-v5")]
	[InlineData(".bak-v5-20260102")]
	[InlineData(".bak-v5-20261302-030405")]
	[InlineData(".bak-v99999999999-20260102-030405")]
	[InlineData(".bak-v5-20260102-030405-wal")]
	[InlineData(".bak-v5-20260102-030405.txt")]
	[InlineData(".bak-v5-20260102-030405-other")]
	[InlineData(".backup.tmp")]
	[InlineData(".restore.tmp")]
	[InlineData(".restore-request")]
	public void GetBackups_IgnoresOtherFiles(string suffix) {
		File.WriteAllText(this._pathProvider.DatabaseFilePath + suffix, "other");

		this._service.GetBackups().ShouldBeEmpty();
	}

	/// <summary>
	/// データベースのフォルダが無い場合は、例外にせず空の一覧を返すことを検証します。
	/// </summary>
	[Fact]
	public void GetBackups_WhenDirectoryDoesNotExist_ReturnsEmpty() {
		this._pathProvider.Cleanup();

		this._service.GetBackups().ShouldBeEmpty();
	}

	/// <summary>
	/// 指定したバックアップだけをごみ箱へ移動し、移動できたかどうかを返すことを検証します。
	/// </summary>
	/// <param name="moved">ごみ箱へ移動できたかどうか。</param>
	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void MoveToRecycleBin_MovesOnlySpecifiedBackup(bool moved) {
		var path = this.CreateBackup(9, new DateTime(2026, 1, 2, 3, 4, 5), 10);
		this.CreateBackup(10, new DateTime(2026, 5, 6, 7, 8, 9), 20);
		this._recycleBin.Setup(x => x.MoveToRecycleBin(new[] { path })).Returns(moved ? [path] : []);
		var backup = this._service.GetBackups().Single(x => x.FilePath == path);

		this._service.MoveToRecycleBin(backup).ShouldBe(moved);

		this._recycleBin.Verify(x => x.MoveToRecycleBin(new[] { path }), Times.Once);
		this._recycleBin.VerifyNoOtherCalls();
	}

	/// <summary>
	/// アプリと同じ名前の付け方で、バックアップファイルを作ります。
	/// </summary>
	/// <param name="version">データベースのバージョン。</param>
	/// <param name="createdAt">作成日時。</param>
	/// <param name="size">ファイルサイズ。</param>
	/// <param name="kind">作られたきっかけ。</param>
	/// <returns>作成したファイルのパス。</returns>
	private string CreateBackup(int version, DateTime createdAt, int size, DatabaseBackupKind kind = DatabaseBackupKind.BeforeUpdate) {
		var path = DatabaseBackupStorage.CreateFilePath(this._pathProvider.DatabaseFilePath, kind, version, createdAt);
		File.WriteAllBytes(path, new byte[size]);
		return path;
	}
}