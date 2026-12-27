using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Tools;
using MediaDeck.Core.Services.FileStatusUpdater;
using MediaDeck.Core.Services.MediaItemMetadataUpdater;
using MediaDeck.Core.Services.ThumbnailRegeneration;
using MediaDeck.ViewModels.Panes.StatusPanes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="BackgroundTasksViewModel"/> のステータスバー表示に関する単体テストです。
/// </summary>
public sealed class BackgroundTasksViewModelTests : IDisposable {
	private readonly CompositeDisposable _disposables = [];
	private readonly ReactiveProperty<long> _preHashCompleted;
	private readonly ReactiveProperty<long> _preHashTarget;
	private readonly ReactiveProperty<long> _fullHashCompleted;
	private readonly ReactiveProperty<long> _fullHashTarget;
	private readonly BackgroundTasksViewModel _sut;

	/// <summary>
	/// ハッシュ更新の件数を操作できるテスト対象を作ります。
	/// </summary>
	public BackgroundTasksViewModelTests() {
		this._preHashCompleted = new ReactiveProperty<long>().AddTo(this._disposables);
		this._preHashTarget = new ReactiveProperty<long>().AddTo(this._disposables);
		this._fullHashCompleted = new ReactiveProperty<long>().AddTo(this._disposables);
		this._fullHashTarget = new ReactiveProperty<long>().AddTo(this._disposables);

		var hashService = new Mock<IFileHashUpdaterService>();
		hashService.Setup(x => x.PreHashWorker).Returns(CreateWorker(this._preHashCompleted, this._preHashTarget));
		hashService.Setup(x => x.FullHashWorker).Returns(CreateWorker(this._fullHashCompleted, this._fullHashTarget));
		var dbFactory = Mock.Of<IDbContextFactory<MediaDeckDbContext>>();
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		var writeCoordinator = Mock.Of<IDatabaseWriteCoordinator>();
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => key);
		stringProvider
			.Setup(x => x.GetString("Common_TextAndMoreCountFormat", It.IsAny<object?[]>()))
			.Returns((string _, object?[] args) => $"{args[0]} +{args[1]}");

		var thumbnailRegenerationService = new Mock<IThumbnailRegenerationService>();
		thumbnailRegenerationService.Setup(x => x.Worker).Returns(CreateWorker(
			new ReactiveProperty<long>().AddTo(this._disposables),
			new ReactiveProperty<long>().AddTo(this._disposables)));

		thumbnailRegenerationService.Setup(x => x.CurrentBatch).Returns(new ReactiveProperty<ThumbnailRegenerationBatch?>().AddTo(this._disposables));

		var model = new BackgroundTasksModel(
			new FileStatusUpdaterService(dbFactory, hashService.Object, mediaItemTypeService.Object, writeCoordinator).AddTo(this._disposables),
			hashService.Object,
			new MediaItemMetadataUpdaterService(dbFactory, mediaItemTypeService.Object, writeCoordinator).AddTo(this._disposables),
			new FileRegistrar(TestConfigModelFactory.Create(), Mock.Of<ILogger<FileRegistrar>>(), mediaItemTypeService.Object).AddTo(this._disposables),
			thumbnailRegenerationService.Object,
			stringProvider.Object).AddTo(this._disposables);
		this._sut = new BackgroundTasksViewModel(model, stringProvider.Object);
	}

	/// <summary>
	/// リソースを解放します。
	/// </summary>
	public void Dispose() {
		this._sut.Dispose();
		this._disposables.Dispose();
	}

	/// <summary>
	/// 実行中のタスク名と全体の進捗率が表示され、すべて終わると待機中に戻ることを確認します。
	/// </summary>
	[Fact]
	public async Task Summary_ReflectsRunningTasks() {
		this._sut.SummaryText.Value.ShouldBe("BackgroundTask_StatusIdle");
		this._sut.SummaryPercentText.Value.ShouldBeEmpty();

		this._preHashTarget.Value = 100;
		this._preHashCompleted.Value = 50;
		await this.WaitForSummaryAsync("BackgroundTask_UpdateFileHash", $"{0.5:P0}");

		// 2 つ目が始まると残りの件数が付き、進捗率は合計（80 / 400）になる
		this._fullHashTarget.Value = 300;
		this._fullHashCompleted.Value = 30;
		await this.WaitForSummaryAsync("BackgroundTask_UpdateFileHash +1", $"{0.2:P0}");

		this._preHashCompleted.Value = 100;
		await this.WaitForSummaryAsync("BackgroundTask_UpdateFullHash", $"{0.1:P0}");

		this._fullHashCompleted.Value = 300;
		await this.WaitForSummaryAsync("BackgroundTask_StatusIdle", string.Empty);
	}

	/// <summary>
	/// 件数は間引いて反映されるため、期待する表示になるまで待ってから検証します。
	/// </summary>
	/// <param name="text">期待する概要テキスト</param>
	/// <param name="percentText">期待する進捗率</param>
	private async Task WaitForSummaryAsync(string text, string percentText) {
		var deadline = DateTime.UtcNow + TestTimeouts.Wait;
		while ((this._sut.SummaryText.Value != text || this._sut.SummaryPercentText.Value != percentText) && DateTime.UtcNow < deadline) {
			await Task.Delay(20);
		}
		this._sut.SummaryText.Value.ShouldBe(text);
		this._sut.SummaryPercentText.Value.ShouldBe(percentText);
	}

	/// <summary>
	/// 指定した件数を返すワーカーのモックを作ります。
	/// </summary>
	/// <param name="completed">完了件数</param>
	/// <param name="target">対象件数</param>
	/// <returns>ワーカー</returns>
	private static IBackgroundWorker CreateWorker(ReactiveProperty<long> completed, ReactiveProperty<long> target) {
		var worker = new Mock<IBackgroundWorker>();
		worker.Setup(x => x.CompletedCount).Returns(completed);
		worker.Setup(x => x.TargetCount).Returns(target);
		return worker.Object;
	}
}