using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Maps;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.Database;
using Microsoft.EntityFrameworkCore;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Maps;

/// <summary>
/// <see cref="MediaItemLocationEditor"/> のテスト。
/// </summary>
public sealed class MediaItemLocationEditorTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly AppNotificationDispatcher _notificationDispatcher = new();
	private readonly List<AppNotification> _notifications = [];
	private readonly IDisposable _subscription;
	private readonly MediaItemLocationEditor _editor;

	/// <summary>
	/// <see cref="MediaItemLocationEditorTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MediaItemLocationEditorTests() {
		this._subscription = this._notificationDispatcher.Notify.Subscribe(this._notifications.Add);
		var locationFactory = new Mock<ILocationFactory>();
		locationFactory.Setup(x => x.Create(It.IsAny<double>(), It.IsAny<double>(), It.IsAny<double?>()))
			.Returns<double, double, double?>((lat, lon, alt) => {
				var location = new Mock<ILocation>();
				location.Setup(x => x.Latitude).Returns(lat);
				location.Setup(x => x.Longitude).Returns(lon);
				location.Setup(x => x.Altitude).Returns(alt);
				return location.Object;
			});
		this._editor = new MediaItemLocationEditor(this._dbFactory, new DatabaseWriteCoordinator(), locationFactory.Object, this._notificationDispatcher, new StubStringProvider());
	}

	/// <summary>
	/// テストで使ったリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._subscription.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 指定したアイテムだけの位置情報を DB に保存し、読み込み済みのモデルにも反映することを検証します。
	/// </summary>
	[Fact]
	public async Task SetLocationAsync_UpdatesDatabaseAndLoadedModels() {
		await this.AddItemsAsync(1, 2, 3);
		var model = new Mock<IMediaItemModel>();
		model.Setup(x => x.Id).Returns(1);
		model.SetupProperty(x => x.Location);
		var other = new Mock<IMediaItemModel>();
		other.Setup(x => x.Id).Returns(3);
		other.SetupProperty(x => x.Location);

		var count = await this._editor.SetLocationAsync([1, 2], [model.Object, other.Object], 35.5, 139.5);

		count.ShouldBe(2);
		await using var db = await this._dbFactory.CreateDbContextAsync();
		var items = await db.MediaItems.OrderBy(x => x.MediaItemId).ToListAsync();
		items[0].Latitude.ShouldBe(35.5);
		items[0].Longitude.ShouldBe(139.5);
		items[1].Latitude.ShouldBe(35.5);
		items[2].Latitude.ShouldBeNull();
		(await db.Positions.CountAsync()).ShouldBe(1);
		model.Object.Location.ShouldNotBeNull();
		model.Object.Location!.Latitude.ShouldBe(35.5);
		other.Object.Location.ShouldBeNull();
		this._notifications.ShouldHaveSingleItem();
	}

	/// <summary>
	/// 同じ地点を続けて設定しても位置の行を重複して作らないこと、経度を正規化することを検証します。
	/// </summary>
	[Fact]
	public async Task SetLocationAsync_ReusesPositionAndNormalizesLongitude() {
		await this.AddItemsAsync(1, 2);

		await this._editor.SetLocationAsync([1], [], 10, 190);
		await this._editor.SetLocationAsync([2], [], 10, -170);

		await using var db = await this._dbFactory.CreateDbContextAsync();
		(await db.Positions.CountAsync()).ShouldBe(1);
		var longitudes = await db.MediaItems.Select(x => x.Longitude).ToListAsync();
		longitudes.ShouldAllBe(x => x == -170);
	}

	/// <summary>
	/// 範囲外の緯度は受け付けないことを検証します。
	/// </summary>
	[Fact]
	public async Task SetLocationAsync_RejectsInvalidLatitude() {
		await Should.ThrowAsync<ArgumentOutOfRangeException>(() => this._editor.SetLocationAsync([1], [], 91, 0));
	}

	/// <summary>
	/// SQLite の変数の上限を超える件数のファイルでも、位置情報をまとめて設定できることを検証します（#371）。
	/// </summary>
	[Fact]
	public async Task SetLocationAsync_OverSqliteVariableLimit_UpdatesAllItems() {
		// 分けて問い合わせる境目の前後と両端だけを登録し、残りは DB にない ID にする
		var ids = Enumerable.Range(1, TestMediaItems.OverSqliteVariableLimit).Select(x => (long)x).ToArray();
		long[] storedIds = [ids[0], ids[499], ids[500], ids[^1]];
		await this.AddItemsAsync([.. storedIds, ids.Length + 1]);

		var count = await this._editor.SetLocationAsync(ids, [], 35.5, 139.5);

		count.ShouldBe(storedIds.Length);
		await using var db = await this._dbFactory.CreateDbContextAsync();
		(await db.MediaItems.Where(x => x.Latitude == 35.5 && x.Longitude == 139.5).Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync()).ShouldBe(storedIds);
	}

	/// <summary>
	/// 地図からの手動位置設定時に逆ジオコーディング結果が保存され、取得済みの座標へ再設定しても再検索しないことを検証します。
	/// </summary>
	[Fact]
	public async Task SetLocationAsync_SavesGeocodingResult_AndSkipsAcquiredCoordinate() {
		await this.AddItemsAsync(1, 2);
		var locationFactory = new Mock<ILocationFactory>();
		var geocodingService = new Mock<MediaDeck.Composition.Interfaces.Services.IReverseGeocodingService>();
		geocodingService
			.Setup(x => x.ReverseGeocodeAsync(35.68, 139.76, null, It.IsAny<CancellationToken>()))
			.ReturnsAsync(new MediaDeck.Composition.Interfaces.Services.ReverseGeocodingResult(
				"日本 東京 千代田区",
				[
					new MediaDeck.Composition.Interfaces.Services.ReverseGeocodingAddress("country", "日本"),
					new MediaDeck.Composition.Interfaces.Services.ReverseGeocodingAddress("region", "東京"),
					new MediaDeck.Composition.Interfaces.Services.ReverseGeocodingAddress("locality", "千代田区"),
				],
				IsFallback: false));

		var editor = new MediaItemLocationEditor(
			this._dbFactory,
			new DatabaseWriteCoordinator(),
			locationFactory.Object,
			this._notificationDispatcher,
			new StubStringProvider(),
			geocodingService.Object);

		await editor.SetLocationAsync([1], [], 35.68, 139.76);
		await editor.SetLocationAsync([2], [], 35.68, 139.76);

		geocodingService.Verify(
			x => x.ReverseGeocodeAsync(35.68, 139.76, null, It.IsAny<CancellationToken>()),
			Times.Once);

		await using var db = await this._dbFactory.CreateDbContextAsync();
		var position = await db.Positions.Include(p => p.Addresses).SingleAsync();
		position.IsAcquired.ShouldBeTrue();
		position.DisplayName.ShouldBe("日本 東京 千代田区");
		position.Addresses.OrderBy(a => a.SequenceNumber).Select(a => (a.SequenceNumber, a.Type, a.Name)).ShouldBe([
			(0, "country", "日本"),
			(1, "region", "東京"),
			(2, "locality", "千代田区"),
		]);
	}

	private async Task AddItemsAsync(params long[] ids) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		foreach (var id in ids) {
			db.MediaItems.Add(new MediaItem { MediaItemId = id, MediaType = MediaType.Image, FilePath = $"C:\\{id}.jpg", DirectoryPath = "C:\\", Description = "", IsUnderFolderGroup = false });
		}
		await db.SaveChangesAsync();
	}
}