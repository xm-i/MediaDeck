using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Services.Database;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Database;

/// <summary>
/// <see cref="DatabaseBackupService"/> の単体テスト。
/// </summary>
public sealed class DatabaseBackupServiceTests : IDisposable {
	private readonly StubAppPathProvider _pathProvider = new();
	private readonly Mock<IRecycleBinService> _recycleBin = new();
	private readonly DatabaseBackupService _service;

	/// <summary>
	/// <see cref="DatabaseBackupServiceTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DatabaseBackupServiceTests() {
		File.WriteAllText(this._pathProvider.DatabaseFilePath, "database");
		this._service = new DatabaseBackupService(this._pathProvider, this._recycleBin.Object);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._service.Dispose();
		this._pathProvider.Cleanup();
	}

	/// <summary>
	/// マイグレーションが付ける名前（同じ秒に作られた連番付きを含む）のバックアップを、新しい順に、バージョン・日時・サイズ付きで取得できることを検証します。
	/// </summary>
	[Fact]
	public void GetBackups_ReturnsMigrationBackupsNewestFirst() {
		var older = this.CreateBackup(9, new DateTime(2026, 1, 2, 3, 4, 5), 10);
		var newer = this.CreateBackup(10, new DateTime(2026, 5, 6, 7, 8, 9), 20);
		var newerSameSecond = this.CreateBackup(10, new DateTime(2026, 5, 6, 7, 8, 9), 30);

		var backups = this._service.GetBackups();

		newerSameSecond.ShouldBe($"{newer}-1");
		backups.ShouldBe([
			new DatabaseBackupFile(newerSameSecond, 10, new DateTime(2026, 5, 6, 7, 8, 9), 30),
			new DatabaseBackupFile(newer, 10, new DateTime(2026, 5, 6, 7, 8, 9), 20),
			new DatabaseBackupFile(older, 9, new DateTime(2026, 1, 2, 3, 4, 5), 10),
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
	/// マイグレーションと同じ名前の付け方で、バックアップファイルを作ります。
	/// </summary>
	/// <param name="version">データベースのバージョン。</param>
	/// <param name="createdAt">作成日時。</param>
	/// <param name="size">ファイルサイズ。</param>
	/// <returns>作成したファイルのパス。</returns>
	private string CreateBackup(int version, DateTime createdAt, int size) {
		var path = DatabaseMigrationService.CreateBackupFilePath(this._pathProvider.DatabaseFilePath, version, createdAt);
		File.WriteAllBytes(path, new byte[size]);
		return path;
	}
}