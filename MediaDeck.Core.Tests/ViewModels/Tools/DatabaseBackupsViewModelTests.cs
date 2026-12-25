using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Services.Database;
using MediaDeck.ViewModels.Tools;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tools;

/// <summary>
/// <see cref="DatabaseBackupsViewModel"/> の単体テスト。
/// </summary>
public sealed class DatabaseBackupsViewModelTests : IDisposable {
	private static readonly DateTime Older = new(2026, 1, 2, 3, 4, 5);
	private static readonly DateTime Newer = new(2026, 5, 6, 7, 8, 9);
	private readonly StubAppPathProvider _pathProvider = new();
	private readonly Mock<IRecycleBinService> _recycleBin = new();
	private readonly Mock<IAppNotificationService> _notification = new();
	private readonly DatabaseBackupService _service;
	private readonly DatabaseRestoreService _restoreService;
	private readonly DatabaseBackupsViewModel _viewModel;

	/// <summary>
	/// <see cref="DatabaseBackupsViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public DatabaseBackupsViewModelTests() {
		this._recycleBin.Setup(x => x.MoveToRecycleBin(It.IsAny<IReadOnlyList<string>>())).Returns<IReadOnlyList<string>>(paths => {
			foreach (var path in paths) {
				File.Delete(path);
			}
			return paths;
		});
		this._service = this.CreateService(this._pathProvider);
		this._restoreService = new DatabaseRestoreService(this._pathProvider, Mock.Of<IDatabaseMigrationService>(), NullLogger<DatabaseRestoreService>.Instance);
		this._viewModel = this.CreateViewModel(this._service);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._viewModel.Dispose();
		this._restoreService.Dispose();
		this._service.Dispose();
		this._pathProvider.Cleanup();
	}

	/// <summary>
	/// バックアップがある場合、新しい順の行と件数を表示し、「バックアップはありません」を出さないことを検証します。
	/// </summary>
	[Fact]
	public async Task LoadAsync_ShowsBackups() {
		this.CreateBackup(9, Older);
		this.CreateBackup(10, Newer);

		await this._viewModel.LoadAsync();

		this._viewModel.Items.Value.Select(x => x.Backup.DatabaseVersion).ShouldBe([10, 9]);
		this._viewModel.IsEmpty.Value.ShouldBeFalse();
		this._viewModel.SummaryText.Value.ShouldNotBeEmpty();
		this._viewModel.ErrorMessage.Value.ShouldBeEmpty();
		this._viewModel.IsLoading.Value.ShouldBeFalse();
	}

	/// <summary>
	/// バックアップが無い場合、読み込みが終わってから「バックアップはありません」を出すことを検証します。
	/// </summary>
	[Fact]
	public async Task LoadAsync_WhenNoBackups_ShowsEmpty() {
		this._viewModel.IsEmpty.Value.ShouldBeFalse();

		await this._viewModel.LoadAsync();

		this._viewModel.IsEmpty.Value.ShouldBeTrue();
		this._viewModel.Items.Value.ShouldBeEmpty();
		this._viewModel.SummaryText.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 選んだバックアップだけが削除され、一覧に反映されることを検証します。
	/// </summary>
	[Fact]
	public async Task DeleteAsync_RemovesOnlySelectedBackup() {
		this.CreateBackup(9, Older);
		this.CreateBackup(10, Newer);
		await this._viewModel.LoadAsync();

		await this._viewModel.DeleteAsync(this._viewModel.Items.Value.Single(x => x.Backup.DatabaseVersion == 9));

		this._viewModel.Items.Value.Select(x => x.Backup.DatabaseVersion).ShouldBe([10]);
		this._viewModel.ErrorMessage.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 使用中などで削除できなかった場合、行を残してエラーを表示し、読み込み直すとエラーが消えることを検証します。
	/// </summary>
	[Fact]
	public async Task DeleteAsync_WhenFileRemains_ShowsError() {
		this.CreateBackup(9, Older);
		this._recycleBin.Setup(x => x.MoveToRecycleBin(It.IsAny<IReadOnlyList<string>>())).Returns([]);
		await this._viewModel.LoadAsync();

		await this._viewModel.DeleteAsync(this._viewModel.Items.Value.Single());

		this._viewModel.Items.Value.Count.ShouldBe(1);
		this._viewModel.ErrorMessage.Value.ShouldBe("Maintenance_BackupDeleteError");

		await this._viewModel.LoadAsync();
		this._viewModel.ErrorMessage.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 読み込み中にウィンドウが閉じられて破棄されても、例外にならないことを検証します。
	/// </summary>
	[Fact]
	public async Task LoadAsync_WhenDisposedWhileLoading_DoesNotThrow() {
		var pathProvider = new Mock<IAppPathProvider>();
		using var started = new ManualResetEventSlim();
		using var resume = new ManualResetEventSlim();
		pathProvider.SetupGet(x => x.DatabaseFilePath).Returns(() => {
			started.Set();
			resume.Wait(TimeSpan.FromSeconds(5));
			return this._pathProvider.DatabaseFilePath;
		});
		using var service = this.CreateService(pathProvider.Object);
		var viewModel = this.CreateViewModel(service);

		var loading = viewModel.LoadAsync();
		started.Wait(TimeSpan.FromSeconds(5)).ShouldBeTrue();
		viewModel.Dispose();
		resume.Set();

		await loading.WaitAsync(TimeSpan.FromSeconds(5));
	}

	/// <summary>
	/// 「今すぐバックアップ」で作成すると、一覧に加わって成功を伝え、読み込み直すとその表示が消えることを検証します。
	/// </summary>
	[Fact]
	public async Task CreateAsync_AddsBackupAndShowsSuccess() {
		await this.CreateDatabaseAsync();

		await this._viewModel.CreateAsync();

		this._viewModel.Items.Value.Single().Backup.Kind.ShouldBe(DatabaseBackupKind.Manual);
		this._viewModel.SuccessMessage.Value.ShouldBe("Maintenance_BackupCreated");
		this._viewModel.ErrorMessage.Value.ShouldBeEmpty();
		this._viewModel.IsBusy.Value.ShouldBeFalse();
		this._viewModel.CreateCommand.CanExecute().ShouldBeTrue();

		await this._viewModel.LoadAsync();
		this._viewModel.SuccessMessage.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 作成できなかった場合、エラーを表示して、もう一度操作できる状態に戻ることを検証します。
	/// </summary>
	[Fact]
	public async Task CreateAsync_WhenFailed_ShowsError() {
		File.WriteAllText(this._pathProvider.DatabaseFilePath, "this is not a database file, so SQLite refuses to read it.");

		await this._viewModel.CreateAsync();

		this._viewModel.Items.Value.ShouldBeEmpty();
		this._viewModel.ErrorMessage.Value.ShouldBe("Maintenance_BackupCreateError");
		this._viewModel.SuccessMessage.Value.ShouldBeEmpty();
		this._viewModel.IsBusy.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 作成中は操作を受け付けず、その間に画面が閉じられた場合は、例外にせず結果を通知で伝えることを検証します。
	/// </summary>
	[Fact]
	public async Task CreateAsync_WhenDisposedWhileCreating_NotifiesResult() {
		await this.CreateDatabaseAsync();
		// 使用中のデータベースは WAL モードで、ロックしても読み取り（バックアップ）は止まらない。データベースを開くところで待たせる
		var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var resume = new TaskCompletionSource<MediaDeckDbContext>(TaskCreationOptions.RunContinuationsAsynchronously);
		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		dbFactory.Setup(x => x.CreateDbContextAsync(It.IsAny<CancellationToken>())).Returns(() => {
			started.SetResult();
			return resume.Task;
		});
		using var service = this.CreateService(this._pathProvider, dbFactory.Object);
		var viewModel = this.CreateViewModel(service);

		var creating = viewModel.CreateAsync();
		await started.Task.WaitAsync(TimeSpan.FromSeconds(10));
		viewModel.IsBusy.Value.ShouldBeTrue();
		viewModel.CreateCommand.CanExecute().ShouldBeFalse();
		viewModel.Dispose();
		resume.SetResult(new FileTestDbFactory(this._pathProvider.DatabaseFilePath).CreateDbContext());
		await creating.WaitAsync(TimeSpan.FromSeconds(10));

		service.GetBackups().Count.ShouldBe(1);
		this._notification.Verify(x => x.Notify(It.Is<AppNotification>(n => n.Message == "Maintenance_BackupCreated")), Times.Once);
	}

	/// <summary>
	/// 復元できるバックアップを選ぶと、次の起動での復元が予約されることを検証します。
	/// </summary>
	[Fact]
	public async Task ReserveRestoreAsync_ReservesRestore() {
		await this.CreateDatabaseAsync();
		await this._viewModel.CreateAsync();

		(await this._viewModel.ReserveRestoreAsync(this._viewModel.Items.Value.Single())).ShouldBeTrue();

		File.Exists(this.RequestFilePath).ShouldBeTrue();
		this._viewModel.ErrorMessage.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 壊れたバックアップを選んだ場合、再起動せずにエラーを表示し、復元を予約しないことを検証します。
	/// </summary>
	[Fact]
	public async Task ReserveRestoreAsync_WhenBackupIsUnreadable_ShowsError() {
		this.CreateBackup(10, Newer);
		await this._viewModel.LoadAsync();

		(await this._viewModel.ReserveRestoreAsync(this._viewModel.Items.Value.Single())).ShouldBeFalse();

		File.Exists(this.RequestFilePath).ShouldBeFalse();
		this._viewModel.ErrorMessage.Value.ShouldBe("Maintenance_RestoreUnreadableError");
		this._viewModel.IsBusy.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 確認中に画面が閉じられた場合は、再起動も復元の予約もしないことを検証します。
	/// </summary>
	[Fact]
	public async Task ReserveRestoreAsync_WhenDisposedWhileChecking_DoesNotReserve() {
		await this.CreateDatabaseAsync();
		await this._viewModel.CreateAsync();
		var item = this._viewModel.Items.Value.Single();

		Task<bool> reserving;
		using (LockBackup(item.Backup.FilePath)) {
			reserving = this._viewModel.ReserveRestoreAsync(item);
			this._viewModel.Dispose();
		}

		(await reserving.WaitAsync(TimeSpan.FromSeconds(10))).ShouldBeFalse();
		File.Exists(this.RequestFilePath).ShouldBeFalse();
	}

	/// <summary>
	/// バックアップのファイルを、戻り値を破棄するまで他の接続から読めないようにします。読む側は、空くか待ち時間の上限になるまで待ちます。
	/// </summary>
	/// <remarks>
	/// WAL モードのファイルでは、ロックしても他の接続から読めます。使用中のデータベースは WAL モードのため、この方法では待たせられません。
	/// </remarks>
	/// <param name="filePath">バックアップファイルのパス。</param>
	/// <returns>破棄すると読めるようになるオブジェクト。</returns>
	private static SqliteConnection LockBackup(string filePath) {
		var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = filePath, Pooling = false }.ConnectionString);
		connection.Open();
		using var command = connection.CreateCommand();
		command.CommandText = "PRAGMA journal_mode;";
		command.ExecuteScalar().ShouldBe("delete");
		command.CommandText = "BEGIN EXCLUSIVE;";
		command.ExecuteNonQuery();
		return connection;
	}

	/// <summary>
	/// 復元の予約を書いておくファイルのパス。
	/// </summary>
	private string RequestFilePath {
		get {
			return $"{this._pathProvider.DatabaseFilePath}.restore-request";
		}
	}

	/// <summary>
	/// バックアップのサービスを作ります。
	/// </summary>
	/// <param name="pathProvider">データベースの場所。</param>
	/// <param name="dbFactory">データベースのファクトリ。省略すると、テスト用のデータベースをそのまま開くもの。</param>
	/// <returns>バックアップのサービス。</returns>
	private DatabaseBackupService CreateService(IAppPathProvider pathProvider, IDbContextFactory<MediaDeckDbContext>? dbFactory = null) {
		return new DatabaseBackupService(
			dbFactory ?? new FileTestDbFactory(this._pathProvider.DatabaseFilePath),
			pathProvider,
			this._recycleBin.Object,
			NullLogger<DatabaseBackupService>.Instance);
	}

	/// <summary>
	/// 対象の ViewModel を作ります。
	/// </summary>
	/// <param name="service">バックアップのサービス。</param>
	/// <returns>対象の ViewModel。</returns>
	private DatabaseBackupsViewModel CreateViewModel(DatabaseBackupService service) {
		return new DatabaseBackupsViewModel(service, this._restoreService, this._notification.Object, new StubStringProvider(), NullLogger<DatabaseBackupsViewModel>.Instance);
	}

	/// <summary>
	/// 中身のあるデータベースを作ります。
	/// </summary>
	/// <returns>作成を表すタスク。</returns>
	private async Task CreateDatabaseAsync() {
		await using var db = new FileTestDbFactory(this._pathProvider.DatabaseFilePath).CreateDbContext();
		await db.Database.EnsureCreatedAsync();
	}

	/// <summary>
	/// データベースの更新前と同じ名前の付け方で、中身がデータベースではないバックアップファイルを作ります。
	/// </summary>
	/// <param name="version">データベースのバージョン。</param>
	/// <param name="createdAt">作成日時。</param>
	private void CreateBackup(int version, DateTime createdAt) {
		File.WriteAllText(DatabaseBackupStorage.CreateFilePath(this._pathProvider.DatabaseFilePath, DatabaseBackupKind.BeforeUpdate, version, createdAt), "backup");
	}
}