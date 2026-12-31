using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.Geocoding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Geocoding;

/// <summary>
/// <see cref="BatchReverseGeocodingService"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class BatchReverseGeocodingServiceTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly Mock<IReverseGeocodingService> _reverseGeocoding = new();
	private readonly BatchReverseGeocodingService _sut;

	/// <summary>
	/// テスト用インメモリ DB とサービスを初期化します。
	/// </summary>
	public BatchReverseGeocodingServiceTests() {
		this._sut = new BatchReverseGeocodingService(
			this._dbFactory,
			CreatePassThroughCoordinator(),
			this._reverseGeocoding.Object,
			NullLogger<BatchReverseGeocodingService>.Instance);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._sut.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 座標総数と未取得件数が正しく返ることを検証します。
	/// </summary>
	[Fact]
	public async Task GetCountsAsync_ReturnsTotalAndUnacquiredCounts() {
		await this.SeedPositionsAsync(
			(35.68, 139.76, false, null, []),
			(34.69, 135.50, true, "日本 大阪府", [("country", "日本"), ("region", "大阪府")]),
			(43.06, 141.35, false, null, []));

		var counts = await this._sut.GetCountsAsync();

		counts.TotalPositions.ShouldBe(3);
		counts.UnacquiredPositions.ShouldBe(2);
	}

	/// <summary>
	/// <c>onlyUnacquired: true</c> では未取得座標のみが更新され、既存取得済みレコードが保持されることを検証します。
	/// </summary>
	[Fact]
	public async Task RunAsync_OnlyUnacquired_UpdatesOnlyUnacquiredPositions() {
		await this.SeedPositionsAsync(
			(35.68, 139.76, false, null, []),
			(34.69, 135.50, true, "既存の住所", [("country", "日本")]));

		this._reverseGeocoding
			.Setup(x => x.ReverseGeocodeAsync(35.68, 139.76, null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new ReverseGeocodingResult(
				"日本 東京 千代田区",
				[new("country", "日本"), new("region", "東京"), new("locality", "千代田区")],
				false));

		var result = await this._sut.RunAsync(onlyUnacquired: true);

		result.Status.ShouldBe(BatchReverseGeocodingStatus.Completed);
		result.TotalCount.ShouldBe(1);
		result.ProcessedCount.ShouldBe(1);
		result.ResolvedCount.ShouldBe(1);
		result.NoMatchCount.ShouldBe(0);
		this._reverseGeocoding.Verify(x => x.ReverseGeocodeAsync(34.69, 135.50, It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var tokyo = await db.Positions.Include(p => p.Addresses).SingleAsync(p => p.Latitude == 35.68 && p.Longitude == 139.76);
		tokyo.IsAcquired.ShouldBeTrue();
		tokyo.DisplayName.ShouldBe("日本 東京 千代田区");
		tokyo.Addresses.OrderBy(a => a.SequenceNumber).Select(a => (a.SequenceNumber, a.Type, a.Name)).ShouldBe([
			(0, "country", "日本"),
			(1, "region", "東京"),
			(2, "locality", "千代田区"),
		]);

		var osaka = await db.Positions.Include(p => p.Addresses).SingleAsync(p => p.Latitude == 34.69 && p.Longitude == 135.50);
		osaka.DisplayName.ShouldBe("既存の住所");
		osaka.Addresses.Single().Name.ShouldBe("日本");
	}

	/// <summary>
	/// <c>onlyUnacquired: false</c> で既存の <c>PositionAddresses</c> と同じ <c>SequenceNumber</c> を上書きしても
	/// EF Core の追跡衝突が起きずに更新されることを検証します。
	/// </summary>
	[Fact]
	public async Task RunAsync_AllPositions_OverwritesExistingAddressesWithoutTrackingConflict() {
		await this.SeedPositionsAsync(
			(35.68, 139.76, true, "古い表示名", [("country", "OldCountry"), ("region", "OldRegion")]));

		this._reverseGeocoding
			.Setup(x => x.ReverseGeocodeAsync(35.68, 139.76, null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new ReverseGeocodingResult(
				"日本 東京 千代田区",
				[new("country", "日本"), new("region", "東京"), new("locality", "千代田区")],
				false));

		var result = await this._sut.RunAsync(onlyUnacquired: false);

		result.Status.ShouldBe(BatchReverseGeocodingStatus.Completed);
		result.ProcessedCount.ShouldBe(1);
		result.ResolvedCount.ShouldBe(1);

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var pos = await db.Positions.Include(p => p.Addresses).SingleAsync();
		pos.IsAcquired.ShouldBeTrue();
		pos.DisplayName.ShouldBe("日本 東京 千代田区");
		pos.Addresses.OrderBy(a => a.SequenceNumber).Select(a => (a.SequenceNumber, a.Type, a.Name)).ShouldBe([
			(0, "country", "日本"),
			(1, "region", "東京"),
			(2, "locality", "千代田区"),
		]);
	}

	/// <summary>
	/// 該当なし座標および範囲外の不正座標でも中断せず <c>NoMatch</c> として処理されることを検証します。
	/// </summary>
	[Fact]
	public async Task RunAsync_NoMatchAndInvalidCoordinates_MarksAcquiredWithoutFailing() {
		await this.SeedPositionsAsync(
			(0.0, 0.0, false, null, []),
			(95.0, 139.76, false, null, []));

		this._reverseGeocoding
			.Setup(x => x.ReverseGeocodeAsync(0.0, 0.0, null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new ReverseGeocodingResult(null, [], false));

		var result = await this._sut.RunAsync(onlyUnacquired: true);

		result.Status.ShouldBe(BatchReverseGeocodingStatus.Completed);
		result.TotalCount.ShouldBe(2);
		result.ProcessedCount.ShouldBe(2);
		result.ResolvedCount.ShouldBe(0);
		result.NoMatchCount.ShouldBe(2);
		this._reverseGeocoding.Verify(x => x.ReverseGeocodeAsync(95.0, 139.76, It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var positions = await db.Positions.Include(p => p.Addresses).ToListAsync();
		positions.ShouldAllBe(p => p.IsAcquired && p.DisplayName == null && p.Addresses.Count == 0);
	}

	/// <summary>
	/// 地理 DB が利用できず <see cref="IReverseGeocodingService.ReverseGeocodeAsync"/> が <see langword="null"/> を返したとき、
	/// <see cref="BatchReverseGeocodingStatus.DatabaseUnavailable"/> を返して既存行を壊さないことを検証します。
	/// </summary>
	[Fact]
	public async Task RunAsync_WhenDatabaseUnavailable_ReturnsDatabaseUnavailableAndKeepsPositions() {
		await this.SeedPositionsAsync((35.68, 139.76, false, null, []));
		this._reverseGeocoding
			.Setup(x => x.ReverseGeocodeAsync(35.68, 139.76, null, It.IsAny<CancellationToken>()))
			.ReturnsAsync((ReverseGeocodingResult?)null);

		var result = await this._sut.RunAsync(onlyUnacquired: true);

		result.Status.ShouldBe(BatchReverseGeocodingStatus.DatabaseUnavailable);
		result.ProcessedCount.ShouldBe(0);

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var pos = await db.Positions.SingleAsync();
		pos.IsAcquired.ShouldBeFalse();
	}

	/// <summary>
	/// 同時実行が <see cref="BatchReverseGeocodingStatus.AlreadyInProgress"/> を返すことを検証します。
	/// </summary>
	[Fact]
	public async Task RunAsync_ConcurrentCall_ReturnsAlreadyInProgress() {
		await this.SeedPositionsAsync((35.68, 139.76, false, null, []));
		var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		this._reverseGeocoding
			.Setup(x => x.ReverseGeocodeAsync(35.68, 139.76, null, It.IsAny<CancellationToken>()))
			.Returns(async (double _, double _, string? _, CancellationToken ct) => {
				entered.TrySetResult();
				await release.Task.WaitAsync(ct);
				return new ReverseGeocodingResult("日本", [new("country", "日本")], false);
			});

		var firstTask = this._sut.RunAsync(onlyUnacquired: true);
		await entered.Task.WaitAsync(TestTimeouts.Wait);

		var secondResult = await this._sut.RunAsync(onlyUnacquired: true);
		secondResult.Status.ShouldBe(BatchReverseGeocodingStatus.AlreadyInProgress);
		this._sut.IsRunning.CurrentValue.ShouldBeTrue();

		release.TrySetResult();
		var firstResult = await firstTask.WaitAsync(TestTimeouts.Wait);
		firstResult.Status.ShouldBe(BatchReverseGeocodingStatus.Completed);
		this._sut.IsRunning.CurrentValue.ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="BatchReverseGeocodingService.Cancel"/> と外部 <see cref="CancellationToken"/> の動作を検証します。
	/// </summary>
	[Fact]
	public async Task Cancel_AndExternalCancellation_BehaveProperly() {
		await this.SeedPositionsAsync((35.68, 139.76, false, null, []));
		var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

		this._reverseGeocoding
			.Setup(x => x.ReverseGeocodeAsync(35.68, 139.76, null, It.IsAny<CancellationToken>()))
			.Returns(async (double _, double _, string? _, CancellationToken ct) => {
				entered.TrySetResult();
				var never = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
				using var reg = ct.Register(() => never.TrySetCanceled(ct));
				await never.Task;
				return null;
			});

		// 1. Cancel()
		var cancelTask = this._sut.RunAsync(onlyUnacquired: true);
		await entered.Task.WaitAsync(TestTimeouts.Wait);
		this._sut.Cancel();
		var canceledResult = await cancelTask.WaitAsync(TestTimeouts.Wait);
		canceledResult.Status.ShouldBe(BatchReverseGeocodingStatus.Canceled);
		this._sut.IsRunning.CurrentValue.ShouldBeFalse();

		// 2. 外部 CancellationToken
		entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var cts = new CancellationTokenSource();
		var externalTask = this._sut.RunAsync(onlyUnacquired: true, cancellationToken: cts.Token);
		await entered.Task.WaitAsync(TestTimeouts.Wait);
		cts.Cancel();
		await Should.ThrowAsync<OperationCanceledException>(async () => await externalTask.WaitAsync(TestTimeouts.Wait));
		this._sut.IsRunning.CurrentValue.ShouldBeFalse();
	}

	private async Task SeedPositionsAsync(params (double Lat, double Lon, bool IsAcquired, string? DisplayName, (string Type, string Name)[] Addresses)[] items) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		foreach (var (lat, lon, isAcquired, displayName, addresses) in items) {
			var position = new Position {
				Latitude = lat,
				Longitude = lon,
				IsAcquired = isAcquired,
				DisplayName = displayName,
				Addresses = addresses.Select((a, i) => new PositionAddress {
					Latitude = lat,
					Longitude = lon,
					SequenceNumber = i,
					Type = a.Type,
					Name = a.Name,
				}).ToList(),
			};
			await db.Positions.AddAsync(position);
		}
		await db.SaveChangesAsync();
	}

	private static IDatabaseWriteCoordinator CreatePassThroughCoordinator() {
		var mock = new Mock<IDatabaseWriteCoordinator>();
		mock.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns<Func<CancellationToken, Task>, CancellationToken>((op, ct) => op(ct));
		mock.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task<(int, int, int)>>>(), It.IsAny<CancellationToken>()))
			.Returns<Func<CancellationToken, Task<(int, int, int)>>, CancellationToken>((op, ct) => op(ct));
		return mock.Object;
	}
}