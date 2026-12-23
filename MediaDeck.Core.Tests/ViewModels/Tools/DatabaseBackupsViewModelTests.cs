using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Services.Database;
using MediaDeck.ViewModels.Tools;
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
	private readonly DatabaseBackupService _service;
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
		this._service = new DatabaseBackupService(this._pathProvider, this._recycleBin.Object);
		this._viewModel = new DatabaseBackupsViewModel(this._service, new StubStringProvider(), NullLogger<DatabaseBackupsViewModel>.Instance);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._viewModel.Dispose();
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
		using var service = new DatabaseBackupService(pathProvider.Object, this._recycleBin.Object);
		var viewModel = new DatabaseBackupsViewModel(service, new StubStringProvider(), NullLogger<DatabaseBackupsViewModel>.Instance);

		var loading = viewModel.LoadAsync();
		started.Wait(TimeSpan.FromSeconds(5)).ShouldBeTrue();
		viewModel.Dispose();
		resume.Set();

		await loading.WaitAsync(TimeSpan.FromSeconds(5));
	}

	/// <summary>
	/// マイグレーションと同じ名前の付け方で、バックアップファイルを作ります。
	/// </summary>
	/// <param name="version">データベースのバージョン。</param>
	/// <param name="createdAt">作成日時。</param>
	private void CreateBackup(int version, DateTime createdAt) {
		File.WriteAllText(DatabaseMigrationService.CreateBackupFilePath(this._pathProvider.DatabaseFilePath, version, createdAt), "backup");
	}
}