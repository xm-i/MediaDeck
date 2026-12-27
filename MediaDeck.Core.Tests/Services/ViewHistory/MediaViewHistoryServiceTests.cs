using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.ViewHistory;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.Core.Tests.WebViewer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.ViewHistory;

/// <summary>
/// <see cref="MediaViewHistoryService"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class MediaViewHistoryServiceTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly DatabaseWriteCoordinator _coordinator = new();
	private readonly UiConfigModel _uiConfig = new();
	private readonly ManualTimeProvider _timeProvider = new();
	private readonly MediaViewHistoryService _sut;

	/// <summary>
	/// テスト対象を初期化します。
	/// </summary>
	public MediaViewHistoryServiceTests() {
		this._sut = this.CreateService(this._coordinator);
	}

	/// <summary>
	/// 今のローカル時刻
	/// </summary>
	private DateTime Now {
		get {
			return this._timeProvider.GetLocalNow().DateTime;
		}
	}

	/// <summary>
	/// テスト用リソースを解放します。
	/// </summary>
	public void Dispose() {
		this._sut.Dispose();
		this._coordinator.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 開くたびに履歴が増え、最終閲覧日時は最後に開いた日時になって、表示中のモデルにもすぐ反映されることを検証します。
	/// </summary>
	[Fact]
	public async Task Record_AddsHistoryAndUpdatesLastViewedTime() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		var file = new TestFileModel { Id = 1 };
		var first = this.Now;

		this._sut.Record(file, MediaViewSource.DetailViewer);
		file.LastViewedTime.ShouldBe(first);
		this._timeProvider.Now += TimeSpan.FromHours(1);
		var second = this.Now;
		this._sut.Record(1, MediaViewSource.WebViewer);
		await this._sut.FlushAsync();

		(await this.LoadHistoriesAsync()).ShouldBe([(1, first, MediaViewSource.DetailViewer), (1, second, MediaViewSource.WebViewer)]);
		(await this.LoadLastViewedTimesAsync()).ShouldBe([second, null]);
	}

	/// <summary>
	/// 保存が終わってから通知するため、通知を受けた時点で閲覧履歴を読み取れることを検証します。
	/// </summary>
	[Fact]
	public async Task Record_NotifiesAfterSaved() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var savedCounts = new System.Collections.Concurrent.ConcurrentQueue<int>();
		using var subscription = FileNotifications.ViewHistoryRecorded.Subscribe(_ => {
			using var db = this._dbFactory.CreateDbContext();
			savedCounts.Enqueue(db.MediaItemViewHistories.Count());
		});

		this._sut.Record(1, MediaViewSource.DetailViewer);
		await this._sut.FlushAsync();

		// ほかのテストの通知も届くため、件数ではなく保存後の通知があったことを確かめる
		savedCounts.ShouldContain(1);
	}

	/// <summary>
	/// 登録を削除されたファイルの履歴は作らないことを検証します。
	/// </summary>
	[Fact]
	public async Task Record_UnregisteredItem_DoesNothing() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));

		this._sut.Record(99, MediaViewSource.DetailViewer);
		await this._sut.FlushAsync();

		(await this.LoadHistoriesAsync()).ShouldBeEmpty();
	}

	/// <summary>
	/// 設定をオフにすると記録せず、それまでの記録は残ることを検証します。
	/// </summary>
	[Fact]
	public async Task Record_WhenDisabled_KeepsExistingHistory() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		this._sut.Record(1, MediaViewSource.DetailViewer);
		this._uiConfig.RecordViewHistory.Value = false;
		var file = new TestFileModel { Id = 1 };

		this._sut.Record(file, MediaViewSource.DetailViewer);
		await this._sut.FlushAsync();

		file.LastViewedTime.ShouldBeNull();
		(await this.LoadHistoriesAsync()).Length.ShouldBe(1);
	}

	/// <summary>
	/// 消去すると、それより前に開いた分は保存の途中のものも含めて消え、あとに開いた分だけが残ることを検証します。
	/// </summary>
	[Fact]
	public async Task ClearAsync_RemovesOnlyHistoryRecordedBefore() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2));
		var notified = 0;
		using var subscription = FileNotifications.ViewHistoryCleared.Subscribe(_ => Interlocked.Increment(ref notified));
		this._sut.Record(1, MediaViewSource.DetailViewer);
		this._sut.Record(2, MediaViewSource.DetailViewer);

		var clearing = this._sut.ClearAsync();
		this._sut.Record(2, MediaViewSource.ExternalProgram);
		await clearing;
		await this._sut.FlushAsync();

		notified.ShouldBe(1);
		(await this.LoadHistoriesAsync()).ShouldBe([(2, this.Now, MediaViewSource.ExternalProgram)]);
		(await this.LoadLastViewedTimesAsync()).ShouldBe([null, this.Now]);
	}

	/// <summary>
	/// 保存に失敗しても例外にせず次の記録を続け、消去の失敗は呼び出し元に伝えることを検証します。
	/// </summary>
	[Fact]
	public async Task WriteFailure_IsReportedOnlyForClear() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1));
		var shouldFail = true;
		var coordinator = new Mock<IDatabaseWriteCoordinator>();
		coordinator.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns<Func<CancellationToken, Task>, CancellationToken>((operation, ct) => shouldFail
				? Task.FromException(new InvalidOperationException("write failed"))
				: operation(ct));
		using var sut = this.CreateService(coordinator.Object);

		sut.Record(1, MediaViewSource.DetailViewer);
		await sut.FlushAsync();
		await Should.ThrowAsync<InvalidOperationException>(() => sut.ClearAsync());
		shouldFail = false;
		sut.Record(1, MediaViewSource.DetailViewer);
		await sut.FlushAsync();

		(await this.LoadHistoriesAsync()).Length.ShouldBe(1);
	}

	/// <summary>
	/// テスト対象のサービスを生成します。
	/// </summary>
	/// <param name="coordinator">DB 書き込み直列化サービス</param>
	/// <returns>サービス</returns>
	private MediaViewHistoryService CreateService(IDatabaseWriteCoordinator coordinator) {
		return new MediaViewHistoryService(this._dbFactory, coordinator, this._uiConfig, NullLogger<MediaViewHistoryService>.Instance, this._timeProvider);
	}

	/// <summary>
	/// DB から履歴を、記録した順に読み込みます。
	/// </summary>
	/// <returns>メディアアイテム ID・開いた日時・どこで開いたか</returns>
	private async Task<(long, DateTime, MediaViewSource)[]> LoadHistoriesAsync() {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		MediaItemViewHistory[] rows = await db.MediaItemViewHistories.AsNoTracking().OrderBy(x => x.MediaItemViewHistoryId).ToArrayAsync();
		return [.. rows.Select(x => (x.MediaItemId, x.ViewedTime, x.ViewSource))];
	}

	/// <summary>
	/// DB から最終閲覧日時を、メディアアイテム ID の順に読み込みます。
	/// </summary>
	/// <returns>最終閲覧日時</returns>
	private async Task<DateTime?[]> LoadLastViewedTimesAsync() {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItems.OrderBy(x => x.MediaItemId).Select(x => x.LastViewedTime).ToArrayAsync();
	}
}