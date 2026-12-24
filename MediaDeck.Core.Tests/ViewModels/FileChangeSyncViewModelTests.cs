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
public sealed class FileChangeSyncViewModelTests : IDisposable {
	private readonly ManualSynchronizationContext _context = new();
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
			Mock.Of<IDatabaseWriteCoordinator>(),
			new StubStringProvider(),
			Mock.Of<IFilePathService>(),
			TestTagUsageCountUpdater.Create());
	}

	/// <inheritdoc />
	public void Dispose() {
		this._service.Dispose();
		this._fileRegistrar.Dispose();
		this._dbFactory.Dispose();
		this._context.Dispose();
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
		this.AddOneOfEachType();
		using var sut = new FileChangeSyncViewModel(this._service);
		sut.FilteredCount.Value.ShouldBe(4);

		sut.FilterType.Value = filter;
		this._context.RunAll();

		sut.FileChangeItems.Value.Select(x => x.ChangeType).ShouldBe([expected]);
		sut.FilteredCount.Value.ShouldBe(1);

		sut.FilterType.Value = FileChangeFilter.All;
		this._context.RunAll();

		sut.FileChangeItems.Value.Length.ShouldBe(4);
		sut.FilteredCount.Value.ShouldBe(4);
	}

	/// <summary>
	/// 絞り込み中に見つかった変更は、種類が合うものだけが一覧と件数に加わることを検証します。
	/// </summary>
	[Fact]
	public void NewChanges_RespectCurrentFilter() {
		using var sut = new FileChangeSyncViewModel(this._service);
		sut.FilterType.Value = FileChangeFilter.Deleted;

		this.AddOneOfEachType();
		this._context.RunAll();

		sut.FileChangeItems.Value.Select(x => x.ChangeType).ShouldBe([FileChangeType.Deleted]);
		sut.FilteredCount.Value.ShouldBe(1);
	}

	/// <summary>
	/// 絞り込み中の「すべて無視」が、表示していない変更まで消さないことを検証します。
	/// </summary>
	[Fact]
	public void DiscardAll_RemovesOnlyFilteredItems() {
		this.AddOneOfEachType();
		using var sut = new FileChangeSyncViewModel(this._service);
		sut.FilterType.Value = FileChangeFilter.Deleted;

		sut.DiscardAllCommand.Execute(Unit.Default);
		this._context.RunAll();

		sut.FilteredCount.Value.ShouldBe(0);
		this._service.Tracker.UnprocessedChanges.Select(x => x.ChangeType)
			.ShouldBe([FileChangeType.Moved, FileChangeType.Renamed, FileChangeType.Added], ignoreOrder: true);
	}

	/// <summary>
	/// 1 件だけ無視したときに、その変更だけが消えることを検証します。
	/// </summary>
	[Fact]
	public void DiscardSingle_RemovesOnlyThatItem() {
		this.AddOneOfEachType();
		using var sut = new FileChangeSyncViewModel(this._service);
		var target = sut.FileChangeItems.Value.Single(x => x.ChangeType == FileChangeType.Renamed);

		sut.DiscardSingleCommand.Execute(target);
		this._context.RunAll();

		sut.FilteredCount.Value.ShouldBe(3);
		this._service.Tracker.UnprocessedChanges.ShouldNotContain(target);
	}

	/// <summary>
	/// 画面を閉じたあとに変更が見つかっても、破棄済みの画面の状態が更新されないことを検証します。
	/// </summary>
	[Fact]
	public void AfterDispose_DoesNotFollowNewChanges() {
		var sut = new FileChangeSyncViewModel(this._service);
		sut.Dispose();

		this.AddOneOfEachType();
		this._context.RunAll();

		sut.FileChangeItems.Value.ShouldBeEmpty();
	}

	private void AddOneOfEachType() {
		this._service.Tracker.UnprocessedChanges.Add(new FileChangeItem { MediaItemId = 1, ChangeType = FileChangeType.Moved, OldPath = "/a/1.jpg", NewPath = "/b/1.jpg" });
		this._service.Tracker.UnprocessedChanges.Add(new FileChangeItem { MediaItemId = 2, ChangeType = FileChangeType.Deleted, OldPath = "/a/2.jpg" });
		this._service.Tracker.UnprocessedChanges.Add(new FileChangeItem { MediaItemId = 3, ChangeType = FileChangeType.Renamed, OldPath = "/a/3.jpg", NewPath = "/a/3b.jpg" });
		this._service.Tracker.UnprocessedChanges.Add(new FileChangeItem { ChangeType = FileChangeType.Added, NewPath = "/a/4.jpg" });
	}
}