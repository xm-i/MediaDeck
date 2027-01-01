using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.ThumbnailFolder;
using MediaDeck.ViewModels.Tools;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tools;

/// <summary>
/// <see cref="UnusedThumbnailMaintenanceViewModel"/> の単体テスト。
/// </summary>
public sealed class UnusedThumbnailMaintenanceViewModelTests : IDisposable {
	private readonly string _root = Directory.CreateTempSubdirectory("UnusedThumbnailMaintenanceViewModelTests_").FullName;
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly PathConfigModel _pathConfig = new();
	private readonly StubAppPathProvider _pathProvider = new();
	private readonly Mock<IAppNotificationService> _notification = new();
	private readonly GatedDbFactory _gatedDbFactory;
	private readonly UnusedThumbnailService _service;
	private readonly UnusedThumbnailMaintenanceViewModel _viewModel;

	/// <summary>
	/// <see cref="UnusedThumbnailMaintenanceViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public UnusedThumbnailMaintenanceViewModelTests() {
		this._pathConfig.ThumbnailFolderPath.Value = this._root;
		this._gatedDbFactory = new GatedDbFactory(this._dbFactory);
		this._service = new UnusedThumbnailService(this._gatedDbFactory, this._pathConfig, this._pathProvider, NullLogger<UnusedThumbnailService>.Instance, DateTime.UtcNow.AddHours(1));
		this._viewModel = new UnusedThumbnailMaintenanceViewModel(
			this._service,
			this._pathConfig,
			this._notification.Object,
			new StubStringProvider(),
			NullLogger<UnusedThumbnailMaintenanceViewModel>.Instance);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._viewModel.Dispose();
		this._service.Dispose();
		this._dbFactory.Dispose();
		TestFiles.DeleteDirectory(this._root);
		this._pathProvider.Cleanup();
	}

	/// <summary>
	/// 見つかったときだけ削除でき、削除すると結果を伝えて、もう一度調べるまで削除できないことを検証します。
	/// </summary>
	[Fact]
	public async Task FindAndDelete_ReportsResults() {
		await this._viewModel.FindAsync();
		this._viewModel.SummaryText.Value.ShouldBe("Maintenance_UnusedThumbnailNone");
		this._viewModel.CanDelete.Value.ShouldBeFalse();

		var file = this.AddUnusedThumbnail();
		await this._viewModel.FindAsync();
		this._viewModel.SummaryText.Value.ShouldBe("Maintenance_UnusedThumbnailSummary");
		this._viewModel.CanDelete.Value.ShouldBeTrue();
		this._viewModel.IsBusy.Value.ShouldBeFalse();

		await this._viewModel.DeleteAsync();
		File.Exists(file).ShouldBeFalse();
		this._viewModel.SuccessMessage.Value.ShouldBe("Maintenance_UnusedThumbnailDeleted");
		this._viewModel.ErrorMessage.Value.ShouldBeEmpty();
		this._viewModel.SummaryText.Value.ShouldBeEmpty();
		this._viewModel.CanDelete.Value.ShouldBeFalse();
		this._viewModel.IsBusy.Value.ShouldBeFalse();
		this._notification.Verify(x => x.Notify(It.IsAny<AppNotification>()), Times.Never);
	}

	/// <summary>
	/// 調べられなかったときと削除できなかったときに、エラーを伝えて操作できる状態に戻ることを検証します。
	/// </summary>
	[Fact]
	public async Task FindAndDelete_WhenDatabaseIsUnreadable_ReportsErrors() {
		var file = this.AddUnusedThumbnail();
		await this._viewModel.FindAsync();
		this._dbFactory.Dispose();

		await this._viewModel.DeleteAsync();
		this._viewModel.ErrorMessage.Value.ShouldBe("Maintenance_UnusedThumbnailDeleteError");
		this._viewModel.IsBusy.Value.ShouldBeFalse();
		File.Exists(file).ShouldBeTrue();

		await this._viewModel.FindAsync();
		this._viewModel.ErrorMessage.Value.ShouldBe("Maintenance_UnusedThumbnailFindError");
		this._viewModel.CanDelete.Value.ShouldBeFalse();
		this._viewModel.IsBusy.Value.ShouldBeFalse();
	}

	/// <summary>
	/// 削除中に画面が閉じられた場合、削除を続けて、成功と失敗のどちらも通知で伝えることを検証します。
	/// </summary>
	/// <param name="isFailed">削除に失敗する場合は <c>true</c></param>
	/// <param name="expectedMessage">通知するメッセージ</param>
	/// <param name="expectedSeverity">通知の重要度</param>
	[Theory]
	[InlineData(false, "Maintenance_UnusedThumbnailDeleted", NotificationSeverity.Success)]
	[InlineData(true, "Maintenance_UnusedThumbnailDeleteError", NotificationSeverity.Error)]
	public async Task DeleteAsync_WhenDisposedWhileDeleting_NotifiesResult(bool isFailed, string expectedMessage, NotificationSeverity expectedSeverity) {
		var file = this.AddUnusedThumbnail();
		await this._viewModel.FindAsync();
		var gate = this._gatedDbFactory.Close();

		var deleting = this._viewModel.DeleteAsync();
		this._viewModel.Dispose();
		if (isFailed) {
			gate.SetException(new InvalidOperationException("read failed"));
		} else {
			gate.SetResult();
		}
		await deleting;

		File.Exists(file).ShouldBe(isFailed);
		this._notification.Verify(x => x.Notify(It.Is<AppNotification>(n => n.Message == expectedMessage && n.Severity == expectedSeverity)), Times.Once);
	}

	/// <summary>
	/// 調べている途中に画面が閉じられた場合、例外にせず、通知もせずに終えることを検証します。
	/// </summary>
	/// <param name="isCanceled">閉じたときに、調べる処理もキャンセルされる場合は <c>true</c></param>
	[Theory]
	[InlineData(false)]
	[InlineData(true)]
	public async Task FindAsync_WhenDisposedWhileFinding_StopsSilently(bool isCanceled) {
		var gate = this._gatedDbFactory.Close();
		using var cts = new CancellationTokenSource();

		var finding = this._viewModel.FindAsync(cts.Token);
		this._viewModel.Dispose();
		if (isCanceled) {
			await cts.CancelAsync();
		}
		gate.SetResult();
		await finding;

		this._notification.Verify(x => x.Notify(It.IsAny<AppNotification>()), Times.Never);
	}

	/// <summary>
	/// 「調べる」を押すと調べ、その間はもう一度押せないことを検証します。
	/// </summary>
	[Fact]
	public async Task FindCommand_FindsAndIsDisabledWhileBusy() {
		this.AddUnusedThumbnail();
		var gate = this._gatedDbFactory.Close();

		// コマンドの購読は別のスレッドで動くことがあるため、始まるのと終わるのを待ってから確かめる
		var started = this._viewModel.IsBusy.FirstAsync(x => x);
		this._viewModel.FindCommand.Execute(Unit.Default);
		await started.WaitAsync(TestTimeouts.Wait);
		this._viewModel.FindCommand.CanExecute().ShouldBeFalse();
		var finished = this._viewModel.IsBusy.FirstAsync(x => !x);
		gate.SetResult();
		await finished.WaitAsync(TestTimeouts.Wait);

		this._viewModel.CanDelete.Value.ShouldBeTrue();
		this._viewModel.FindCommand.CanExecute().ShouldBeTrue();
	}

	/// <summary>
	/// 前の保存先のサムネイルを使っているときだけ、確認の内容に警告を加えることを検証します。
	/// </summary>
	[Fact]
	public void DeleteConfirmationText_WarnsOnlyWhenUsingPreviousFolder() {
		this._viewModel.DeleteConfirmationText.ShouldBe("Maintenance_DeleteUnusedThumbnailsDialog_Content");

		this._pathConfig.KeepsPreviousThumbnails.Value = true;

		this._viewModel.DeleteConfirmationText.ShouldEndWith("Maintenance_DeleteUnusedThumbnailsDialog_PreviousFolderWarning");
	}

	/// <summary>
	/// どの登録からも使われていないサムネイルのファイルを作ります。
	/// </summary>
	/// <returns>作ったファイルのパス。</returns>
	private string AddUnusedThumbnail() {
		var directory = Directory.CreateDirectory(Path.Combine(this._root, "300", "ab"));
		var path = Path.Combine(directory.FullName, "00000000000000000000000000002b.jpg");
		File.WriteAllBytes(path, [1, 2, 3]);
		return path;
	}

	/// <summary>
	/// 途中の状態を確かめられるよう、接続を返すのを待たせられるデータベースファクトリ。
	/// </summary>
	/// <param name="inner">実際に接続を作るファクトリ</param>
	private sealed class GatedDbFactory(IDbContextFactory<MediaDeckDbContext> inner) : IDbContextFactory<MediaDeckDbContext> {
		private Task _opened = Task.CompletedTask;

		/// <summary>
		/// 戻り値が完了するまで、接続を返すのを待たせます。
		/// </summary>
		/// <returns>完了させると接続を返し、失敗させるとその例外を送出するソース</returns>
		public TaskCompletionSource Close() {
			var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
			this._opened = gate.Task;
			return gate;
		}

		/// <inheritdoc />
		public MediaDeckDbContext CreateDbContext() {
			return inner.CreateDbContext();
		}

		/// <inheritdoc />
		public async Task<MediaDeckDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) {
			await this._opened;
			return await inner.CreateDbContextAsync(cancellationToken);
		}
	}
}