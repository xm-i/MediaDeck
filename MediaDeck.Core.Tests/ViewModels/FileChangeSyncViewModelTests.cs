using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.FileChangeMonitor;
using MediaDeck.ViewModels;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="FileChangeSyncViewModel"/> の単体テスト。
/// 絞り込みの表示と、一括操作の対象が一致することを検証する。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class FileChangeSyncViewModelTests : IDisposable {
	private static readonly TimeSpan ApplyTimeout = TestTimeouts.Wait;

	private readonly Mock<IDatabaseWriteCoordinator> _coordinator = new();
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly FileRegistrar _fileRegistrar;
	private readonly FileChangeMonitorService _service;

	/// <summary>
	/// 監視フォルダのない状態の監視サービスを用意します。
	/// </summary>
	public FileChangeSyncViewModelTests() {
		var config = TestConfigModelFactory.Create();
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		this._fileRegistrar = new FileRegistrar(config, NullLogger<FileRegistrar>.Instance, mediaItemTypeService.Object);
		this._service = new FileChangeMonitorService(
			this._dbFactory,
			new FileChangeTracker(this._dbFactory, NullLogger<FileChangeTracker>.Instance, config),
			NullLogger<FileChangeMonitorService>.Instance,
			new AppNotificationDispatcher(),
			this._fileRegistrar,
			this._coordinator.Object,
			new StubStringProvider(),
			Mock.Of<IFilePathService>(),
			TestTagUsageCountUpdater.Create());
	}

	/// <inheritdoc />
	public void Dispose() {
		this._service.Dispose();
		this._fileRegistrar.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 種類で絞り込むと一覧と件数がその種類だけになり、すべてに戻すと全件に戻ることを検証します。
	/// </summary>
	[Theory]
	[InlineData(FileChangeFilter.Moved, FileChangeType.Moved)]
	[InlineData(FileChangeFilter.Deleted, FileChangeType.Deleted)]
	[InlineData(FileChangeFilter.Renamed, FileChangeType.Renamed)]
	[InlineData(FileChangeFilter.Added, FileChangeType.Added)]
	public void FilterType_NarrowsItemsAndCount(FileChangeFilter filter, FileChangeType expected) {
		using var context = new ManualSynchronizationContext();
		this.AddOneOfEachType();
		using var sut = new FileChangeSyncViewModel(this._service);
		sut.FilteredCount.Value.ShouldBe(4);

		sut.FilterType.Value = filter;
		context.RunAll();

		sut.FileChangeItems.Value.Select(x => x.ChangeType).ShouldBe([expected]);
		sut.FilteredCount.Value.ShouldBe(1);

		sut.FilterType.Value = FileChangeFilter.All;
		context.RunAll();

		sut.FileChangeItems.Value.Length.ShouldBe(4);
		sut.FilteredCount.Value.ShouldBe(4);
	}

	/// <summary>
	/// 絞り込み中に見つかった変更は、種類が合うものだけが一覧と件数に加わることを検証します。
	/// </summary>
	[Fact]
	public void NewChanges_RespectCurrentFilter() {
		using var context = new ManualSynchronizationContext();
		using var sut = new FileChangeSyncViewModel(this._service);
		sut.FilterType.Value = FileChangeFilter.Deleted;

		this.AddOneOfEachType();
		context.RunAll();

		sut.FileChangeItems.Value.Select(x => x.ChangeType).ShouldBe([FileChangeType.Deleted]);
		sut.FilteredCount.Value.ShouldBe(1);
	}

	/// <summary>
	/// 絞り込み中の「すべて無視」が、表示していない変更まで消さないことを検証します。
	/// </summary>
	[Fact]
	public void DiscardAll_RemovesOnlyFilteredItems() {
		using var context = new ManualSynchronizationContext();
		this.AddOneOfEachType();
		using var sut = new FileChangeSyncViewModel(this._service);
		sut.FilterType.Value = FileChangeFilter.Deleted;

		sut.DiscardAllCommand.Execute(Unit.Default);
		context.RunAll();

		sut.FilteredCount.Value.ShouldBe(0);
		this._service.Tracker.UnprocessedChanges.Select(x => x.ChangeType)
			.ShouldBe([FileChangeType.Moved, FileChangeType.Renamed, FileChangeType.Added], ignoreOrder: true);
	}

	/// <summary>
	/// 1 件だけ無視したときに、その変更だけが消えることを検証します。
	/// </summary>
	[Fact]
	public void DiscardSingle_RemovesOnlyThatItem() {
		using var context = new ManualSynchronizationContext();
		this.AddOneOfEachType();
		using var sut = new FileChangeSyncViewModel(this._service);
		var target = sut.FileChangeItems.Value.Single(x => x.ChangeType == FileChangeType.Renamed);

		sut.DiscardSingleCommand.Execute(target);
		context.RunAll();

		sut.FilteredCount.Value.ShouldBe(3);
		this._service.Tracker.UnprocessedChanges.ShouldNotContain(target);
	}

	/// <summary>
	/// 反映中に「すべて反映」をもう一度押しても、反映中に見つかった変更までは反映しないことを検証します。
	/// </summary>
	[Fact]
	public void ApplyAll_PressedWhileApplying_DoesNotApplyChangesFoundMeanwhile() {
		using var context = new ManualSynchronizationContext();
		var gate = this.BlockDatabaseWrites();
		using var sut = new FileChangeSyncViewModel(this._service);
		var first = this.AddDeleted(1);
		sut.ApplyAllCommand.Execute(Unit.Default);
		var foundMeanwhile = this.AddDeleted(2);

		sut.ApplyAllCommand.Execute(Unit.Default);
		gate.SetResult();
		PumpUntil(context, () => !this.IsUnprocessed(first));

		// あとから実行される反映がないことは待って確かめるしかないため、少しの間だけ様子を見る
		SpinWait.SpinUntil(() => {
			context.RunAll();
			return !this.IsUnprocessed(foundMeanwhile);
		}, TimeSpan.FromMilliseconds(200)).ShouldBeFalse();
	}

	/// <summary>
	/// 反映が終わったあとは、もう一度「すべて反映」を押して残りの変更を反映できることを検証します。
	/// </summary>
	[Fact]
	public void ApplyAll_PressedAfterApplying_AppliesRemainingChanges() {
		using var context = new ManualSynchronizationContext();
		using var sut = new FileChangeSyncViewModel(this._service);
		var first = this.AddDeleted(1);
		sut.ApplyAllCommand.Execute(Unit.Default);
		PumpUntil(context, () => !this.IsUnprocessed(first));
		var second = this.AddDeleted(2);

		// 一覧から消えてから次を受け付けるまでにわずかな間があるため、受け付けられるまで押す
		PumpUntil(context, () => {
			sut.ApplyAllCommand.Execute(Unit.Default);
			return !this.IsUnprocessed(second);
		});
	}

	/// <summary>
	/// 1 件の反映が終わらないうちに別の変更の反映を押しても、どちらも反映することを検証します。
	/// </summary>
	[Fact]
	public void ApplySingle_PressedWhileApplying_AppliesEveryPressedItem() {
		using var context = new ManualSynchronizationContext();
		var gate = this.BlockDatabaseWrites();
		using var sut = new FileChangeSyncViewModel(this._service);
		var first = this.AddDeleted(1);
		var second = this.AddDeleted(2);
		var notPressed = this.AddDeleted(3);

		sut.ApplySingleCommand.Execute(first);
		sut.ApplySingleCommand.Execute(second);
		gate.SetResult();

		PumpUntil(context, () => !this.IsUnprocessed(first) && !this.IsUnprocessed(second));
		this.IsUnprocessed(notPressed).ShouldBeTrue();
	}

	/// <summary>
	/// 画面を閉じたあとに変更が見つかっても、破棄済みの画面の状態が更新されないことを検証します。
	/// </summary>
	[Fact]
	public void AfterDispose_DoesNotFollowNewChanges() {
		using var context = new ManualSynchronizationContext();
		var sut = new FileChangeSyncViewModel(this._service);
		sut.Dispose();

		this.AddOneOfEachType();
		context.RunAll();

		sut.FileChangeItems.Value.ShouldBeEmpty();
	}

	/// <summary>
	/// 戻り値を完了させるまで、データベースへの書き込みが終わらないようにします。
	/// </summary>
	private TaskCompletionSource BlockDatabaseWrites() {
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		this._coordinator
			.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns(gate.Task);
		return gate;
	}

	/// <summary>
	/// 同期コンテキストにたまった処理を実行しながら、条件が満たされるまで待ちます。
	/// </summary>
	/// <param name="context">テストの同期コンテキスト。</param>
	/// <param name="condition">待つ条件。</param>
	private static void PumpUntil(ManualSynchronizationContext context, Func<bool> condition) {
		SpinWait.SpinUntil(() => {
			context.RunAll();
			return condition();
		}, ApplyTimeout).ShouldBeTrue();
	}

	private bool IsUnprocessed(FileChangeItem item) {
		return this._service.Tracker.UnprocessedChanges.Contains(item);
	}

	private FileChangeItem AddDeleted(long id) {
		var item = new FileChangeItem { MediaItemId = id, ChangeType = FileChangeType.Deleted, OldPath = $"/a/{id}.jpg" };
		this._service.Tracker.UnprocessedChanges.Add(item);
		return item;
	}

	private void AddOneOfEachType() {
		this._service.Tracker.UnprocessedChanges.Add(new FileChangeItem { MediaItemId = 1, ChangeType = FileChangeType.Moved, OldPath = "/a/1.jpg", NewPath = "/b/1.jpg" });
		this._service.Tracker.UnprocessedChanges.Add(new FileChangeItem { MediaItemId = 2, ChangeType = FileChangeType.Deleted, OldPath = "/a/2.jpg" });
		this._service.Tracker.UnprocessedChanges.Add(new FileChangeItem { MediaItemId = 3, ChangeType = FileChangeType.Renamed, OldPath = "/a/3.jpg", NewPath = "/a/3b.jpg" });
		this._service.Tracker.UnprocessedChanges.Add(new FileChangeItem { ChangeType = FileChangeType.Added, NewPath = "/a/4.jpg" });
	}
}