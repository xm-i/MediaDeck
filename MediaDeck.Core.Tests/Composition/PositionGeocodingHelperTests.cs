using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using Microsoft.EntityFrameworkCore;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Composition;

/// <summary>
/// <see cref="PositionGeocodingHelper"/> の単体テスト。
/// </summary>
public sealed class PositionGeocodingHelperTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <inheritdoc />
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// サービス未設定時および取得済み座標では <see langword="null"/> を返し、未登録・未取得・近傍の別座標では逆ジオコーディングを実行することを検証します。
	/// </summary>
	[Fact]
	public async Task ResolveIfNeededAsync_ReturnsNullWhenServiceIsNullOrAlreadyAcquired_AndResolvesWhenMissingOrUnacquired() {
		// 1. サービス未設定
		(await PositionGeocodingHelper.ResolveIfNeededAsync(this._dbFactory, null, 35.68, 139.76)).ShouldBeNull();

		const double missingLat = 35.68;
		const double missingLon = 139.76;
		const double unacquiredLat = 34.69;
		const double unacquiredLon = 135.50;
		const double acquiredLat = 43.06;
		const double acquiredLon = 141.35;
		const double nearbyLat = 43.0601;
		const double nearbyLon = 141.3501;

		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.Positions.AddRange(
				new Position { Latitude = unacquiredLat, Longitude = unacquiredLon, IsAcquired = false, Addresses = [] },
				new Position { Latitude = acquiredLat, Longitude = acquiredLon, IsAcquired = true, DisplayName = "北海道", Addresses = [] });
			await db.SaveChangesAsync();
		}

		var expectedMissing = new ReverseGeocodingResult("東京", [new("region", "東京")], false);
		var expectedUnacquired = new ReverseGeocodingResult("大阪", [new("region", "大阪")], false);
		var expectedNearby = new ReverseGeocodingResult("北海道近傍", [new("region", "北海道")], false);

		var service = new Mock<IReverseGeocodingService>();
		service.Setup(x => x.ReverseGeocodeAsync(missingLat, missingLon, null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(expectedMissing);
		service.Setup(x => x.ReverseGeocodeAsync(unacquiredLat, unacquiredLon, null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(expectedUnacquired);
		service.Setup(x => x.ReverseGeocodeAsync(nearbyLat, nearbyLon, null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(expectedNearby);

		// 2. DB に該当座標なし
		(await PositionGeocodingHelper.ResolveIfNeededAsync(this._dbFactory, service.Object, missingLat, missingLon))
			.ShouldBe(expectedMissing);

		// 3. DB に未取得座標あり
		(await PositionGeocodingHelper.ResolveIfNeededAsync(this._dbFactory, service.Object, unacquiredLat, unacquiredLon))
			.ShouldBe(expectedUnacquired);

		// 4. DB に取得済み座標あり（完全一致はスキップ）
		(await PositionGeocodingHelper.ResolveIfNeededAsync(this._dbFactory, service.Object, acquiredLat, acquiredLon))
			.ShouldBeNull();
		service.Verify(x => x.ReverseGeocodeAsync(acquiredLat, acquiredLon, It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);

		// 5. 近傍の別座標は未登録として扱われる
		(await PositionGeocodingHelper.ResolveIfNeededAsync(this._dbFactory, service.Object, nearbyLat, nearbyLon))
			.ShouldBe(expectedNearby);
	}

	/// <summary>
	/// 新規座標に対して結果なし・結果ありのそれぞれで期待どおりに <see cref="Position"/> と住所が登録されることを検証します。
	/// </summary>
	[Fact]
	public async Task UpsertPositionAsync_CreatesNewPosition_WithAndWithoutGeocodeResult() {
		const double emptyLat = 35.0;
		const double emptyLon = 139.0;
		const double resolvedLat = 35.68;
		const double resolvedLon = 139.76;

		var geocodeResult = new ReverseGeocodingResult(
			"日本 東京 千代田区",
			[new("country", "日本"), new("region", "東京"), new("locality", "千代田区")],
			false);

		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			await PositionGeocodingHelper.UpsertPositionAsync(db, emptyLat, emptyLon, null);
			await PositionGeocodingHelper.UpsertPositionAsync(db, resolvedLat, resolvedLon, geocodeResult);
			await db.SaveChangesAsync();
		}

		await using (var verifyDb = await this._dbFactory.CreateDbContextAsync()) {
			var emptyPos = await verifyDb.Positions.Include(p => p.Addresses).FirstAsync(p => !p.IsAcquired);
			emptyPos.DisplayName.ShouldBeNull();
			emptyPos.Addresses.ShouldBeEmpty();

			var resolvedPos = await verifyDb.Positions.Include(p => p.Addresses).FirstAsync(p => p.IsAcquired);
			resolvedPos.DisplayName.ShouldBe("日本 東京 千代田区");
			resolvedPos.Addresses.OrderBy(a => a.SequenceNumber).Select(a => (a.SequenceNumber, a.Type, a.Name)).ShouldBe([
				(0, "country", "日本"),
				(1, "region", "東京"),
				(2, "locality", "千代田区"),
			]);
		}
	}

	/// <summary>
	/// 既存の未取得座標に対して、住所が 0 件の場合および古い住所がある場合の両方で例外なく新しい住所へ更新されることを検証します。
	/// </summary>
	[Fact]
	public async Task UpsertPositionAsync_UpdatesExistingUnacquiredPosition_WithEmptyOrExistingAddresses() {
		const double noAddrLat = 35.1;
		const double noAddrLon = 139.1;
		const double withAddrLat = 35.2;
		const double withAddrLon = 139.2;

		await using (var seedDb = await this._dbFactory.CreateDbContextAsync()) {
			seedDb.Positions.Add(new Position {
				Latitude = noAddrLat,
				Longitude = noAddrLon,
				IsAcquired = false,
				Addresses = [],
			});
			seedDb.Positions.Add(new Position {
				Latitude = withAddrLat,
				Longitude = withAddrLon,
				IsAcquired = false,
				DisplayName = "古い表示名",
				Addresses = [
					new PositionAddress { Latitude = withAddrLat, Longitude = withAddrLon, SequenceNumber = 0, Type = "country", Name = "旧国" },
					new PositionAddress { Latitude = withAddrLat, Longitude = withAddrLon, SequenceNumber = 1, Type = "region", Name = "旧県" },
				],
			});
			await seedDb.SaveChangesAsync();
		}

		var updatedNoAddr = new ReverseGeocodingResult("新規住所", [new("country", "日本"), new("locality", "新宿区")], false);
		var updatedWithAddr = new ReverseGeocodingResult("更新後住所", [new("country", "日本")], false);

		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			await PositionGeocodingHelper.UpsertPositionAsync(db, noAddrLat, noAddrLon, updatedNoAddr);
			await PositionGeocodingHelper.UpsertPositionAsync(db, withAddrLat, withAddrLon, updatedWithAddr);
			await db.SaveChangesAsync();
		}

		await using (var verifyDb = await this._dbFactory.CreateDbContextAsync()) {
			var noAddrPos = (await verifyDb.Positions.FindAsync([noAddrLat, noAddrLon])).ShouldNotBeNull();
			await verifyDb.Entry(noAddrPos).Collection(p => p.Addresses).LoadAsync();
			noAddrPos.IsAcquired.ShouldBeTrue();
			noAddrPos.DisplayName.ShouldBe("新規住所");
			noAddrPos.Addresses.OrderBy(a => a.SequenceNumber).Select(a => (a.SequenceNumber, a.Type, a.Name)).ShouldBe([
				(0, "country", "日本"),
				(1, "locality", "新宿区"),
			]);

			var withAddrPos = (await verifyDb.Positions.FindAsync([withAddrLat, withAddrLon])).ShouldNotBeNull();
			await verifyDb.Entry(withAddrPos).Collection(p => p.Addresses).LoadAsync();
			withAddrPos.IsAcquired.ShouldBeTrue();
			withAddrPos.DisplayName.ShouldBe("更新後住所");
			withAddrPos.Addresses.OrderBy(a => a.SequenceNumber).Select(a => (a.SequenceNumber, a.Type, a.Name)).ShouldBe([
				(0, "country", "日本"),
			]);
		}
	}

	/// <summary>
	/// 既に取得済みの座標に対して別結果を渡しても既存情報が上書きされないことを検証します。
	/// </summary>
	[Fact]
	public async Task UpsertPositionAsync_DoesNotOverwriteAlreadyAcquiredPosition() {
		const double lat = 35.68;
		const double lon = 139.76;

		await using (var seedDb = await this._dbFactory.CreateDbContextAsync()) {
			seedDb.Positions.Add(new Position {
				Latitude = lat,
				Longitude = lon,
				IsAcquired = true,
				DisplayName = "既存の住所",
				Addresses = [
					new PositionAddress { Latitude = lat, Longitude = lon, SequenceNumber = 0, Type = "country", Name = "日本" },
				],
			});
			await seedDb.SaveChangesAsync();
		}

		var otherResult = new ReverseGeocodingResult("別の住所", [new("country", "米国")], false);
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			await PositionGeocodingHelper.UpsertPositionAsync(db, lat, lon, otherResult);
			await db.SaveChangesAsync();
		}

		await using (var verifyDb = await this._dbFactory.CreateDbContextAsync()) {
			var position = await verifyDb.Positions.Include(p => p.Addresses).SingleAsync();
			position.IsAcquired.ShouldBeTrue();
			position.DisplayName.ShouldBe("既存の住所");
			position.Addresses.Single().Name.ShouldBe("日本");
		}
	}

	/// <summary>
	/// 同一コンテキストで未保存のまま同じ座標を 2 回更新した際に、重複エラーにならず追跡中のエンティティへ結果が反映されることを検証します。
	/// </summary>
	[Fact]
	public async Task UpsertPositionAsync_CalledTwiceInSameContext_ReusesTrackedEntityAndAppliesResult() {
		const double lat = 35.68;
		const double lon = 139.76;
		var geocodeResult = new ReverseGeocodingResult("日本 東京", [new("country", "日本"), new("region", "東京")], false);

		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			await PositionGeocodingHelper.UpsertPositionAsync(db, lat, lon, null);
			await PositionGeocodingHelper.UpsertPositionAsync(db, lat, lon, geocodeResult);
			await db.SaveChangesAsync();
		}

		await using (var verifyDb = await this._dbFactory.CreateDbContextAsync()) {
			var position = await verifyDb.Positions.Include(p => p.Addresses).SingleAsync();
			position.IsAcquired.ShouldBeTrue();
			position.DisplayName.ShouldBe("日本 東京");
			position.Addresses.OrderBy(a => a.SequenceNumber).Select(a => (a.SequenceNumber, a.Type, a.Name)).ShouldBe([
				(0, "country", "日本"),
				(1, "region", "東京"),
			]);
		}
	}
}