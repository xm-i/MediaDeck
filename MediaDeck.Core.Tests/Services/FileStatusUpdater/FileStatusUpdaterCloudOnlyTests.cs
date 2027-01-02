using System.Collections.Concurrent;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.FileStatusUpdater;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.FileStatusUpdater;

/// <summary>
/// <see cref="FileStatusUpdaterService"/> の、中身がクラウドにしかないファイルの扱いの単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class FileStatusUpdaterCloudOnlyTests : IDisposable {
	/// <summary>記録されている更新日時。</summary>
	private static readonly DateTime _time = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Local);

	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly DatabaseWriteCoordinator _writeCoordinator = new();
	private readonly Mock<IMediaItemTypeProvider> _provider = new();
	private readonly ConcurrentQueue<long> _hashed = new();
	private readonly ConcurrentQueue<long> _reanalyzed = new();

	/// <summary>
	/// テストで使用したリソースを解放します。
	/// </summary>
	public void Dispose() {
		this._writeCoordinator.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// クラウドにしかないかどうかを今の状態に合わせて一覧へ知らせ、ダウンロードされた未読み込みのファイルだけを読み込むことを検証します。
	/// </summary>
	[Fact]
	public async Task UpdateFileInfo_RecordsCloudOnlyStateAndReadsDownloadedFiles() {
		// ID は、共有される通知でほかのテストと重ならない値にする
		await TestMediaItems.SeedAsync(this._dbFactory,
			this.Create(9_100_001, isCloudOnly: false, currentIsCloudOnly: true),
			this.Create(9_100_002, isCloudOnly: true, currentIsCloudOnly: false),
			this.Create(9_100_003, isCloudOnly: true, currentIsCloudOnly: false, FileHealthStatus.NotRead),
			this.Create(9_100_004, isCloudOnly: true, currentIsCloudOnly: true, FileHealthStatus.NotRead),
			this.Create(9_100_005, isCloudOnly: true, currentIsCloudOnly: null));
		var notified = new List<IReadOnlyDictionary<long, bool>>();
		using var subscription = FileNotifications.CloudOnlyStatesChanged.Subscribe(notified.Add);

		await this.UpdateAsync(CloudOnlyFileScanMode.RegisterWithoutDownload);

		var items = await this.GetItemsAsync();
		items[9_100_001].IsCloudOnly.ShouldBeTrue();
		items[9_100_002].IsCloudOnly.ShouldBeFalse();
		items[9_100_004].HealthStatus.ShouldBe(FileHealthStatus.NotRead);
		// 見つからないファイルは、前の状態のまま残す
		items[9_100_005].ShouldSatisfyAllConditions(
			x => x.IsExists.ShouldBeFalse(),
			x => x.IsCloudOnly.ShouldBeTrue());
		notified.ShouldHaveSingleItem().ShouldBe(new Dictionary<long, bool> { [9_100_001] = true, [9_100_002] = false }, ignoreOrder: true);
		this._reanalyzed.ShouldBe([9_100_003]);
	}

	/// <summary>
	/// クラウドにしかないファイルのハッシュは、ダウンロードしてよい設定の場合だけ計算することを検証します。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <param name="isHashed">計算するかどうか。</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.Exclude, false)]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, false)]
	[InlineData(CloudOnlyFileScanMode.Download, true)]
	public async Task UpdateFileInfo_HashesCloudOnlyFileOnlyWhenDownloadIsAllowed(CloudOnlyFileScanMode scanMode, bool isHashed) {
		await TestMediaItems.SeedAsync(this._dbFactory, this.Create(1, isCloudOnly: true, currentIsCloudOnly: true));

		await this.UpdateAsync(scanMode);

		this._hashed.ShouldBe(isHashed ? [1L] : []);
	}

	/// <summary>
	/// クラウドにしかないまま中身が変わった読み込みエラーのファイルを、ダウンロードしてよい設定なら読み直し、そうでなければ未読み込みにすることを検証します。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <param name="isReanalyzed">読み直すかどうか。</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, false)]
	[InlineData(CloudOnlyFileScanMode.Download, true)]
	public async Task UpdateFileInfo_WhenErrorFileChangesInCloud_BecomesUnreadOrIsReanalyzed(CloudOnlyFileScanMode scanMode, bool isReanalyzed) {
		await TestMediaItems.SeedAsync(this._dbFactory, this.Create(1, isCloudOnly: true, currentIsCloudOnly: true, FileHealthStatus.ReadError, currentTime: _time.AddDays(1)));

		await this.UpdateAsync(scanMode);

		var item = (await this.GetItemsAsync())[1];
		this._reanalyzed.ShouldBe(isReanalyzed ? [1L] : []);
		(item.HealthStatus, item.ErrorMessage).ShouldBe(isReanalyzed ? (FileHealthStatus.ReadError, "broken") : (FileHealthStatus.NotRead, null));
	}

	/// <summary>
	/// 登録済みのファイルと、その今の状態を用意します。
	/// </summary>
	/// <param name="id">メディアアイテム ID。</param>
	/// <param name="isCloudOnly">クラウドにしかないものとして記録されているかどうか。</param>
	/// <param name="currentIsCloudOnly">今、クラウドにしかないかどうか。<c>null</c> の場合はファイルが見つからない。</param>
	/// <param name="healthStatus">読み取り状態。</param>
	/// <param name="currentTime">今の更新日時。省略すると記録されているものと同じ。</param>
	/// <returns>登録済みのファイルのレコード。</returns>
	private MediaItem Create(long id, bool isCloudOnly, bool? currentIsCloudOnly, FileHealthStatus healthStatus = FileHealthStatus.Normal, DateTime? currentTime = null) {
		var item = TestMediaItems.Create(id, configure: x => {
			x.IsCloudOnly = isCloudOnly;
			x.HealthStatus = healthStatus;
			x.ErrorMessage = healthStatus == FileHealthStatus.ReadError ? "broken" : null;
			x.FileSize = 100;
			x.CreationTime = _time;
			x.ModifiedTime = _time;
			x.LastAccessTime = _time;
		});
		this._provider.Setup(x => x.GetPathStatus(item.FilePath)).Returns(currentIsCloudOnly is { } value
			? new MediaItemPathStatus(true, 100, _time, currentTime ?? _time, _time, value)
			: new MediaItemPathStatus(false, 0, default, default, default));
		return item;
	}

	/// <summary>
	/// ファイルの状態を更新し、頼まれた再解析が終わるまで待ちます。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	private async Task UpdateAsync(CloudOnlyFileScanMode scanMode) {
		var typeService = new Mock<IMediaItemTypeService>();
		typeService.Setup(x => x.GetMediaItemTypeProvider(MediaType.Image)).Returns(this._provider.Object);
		var fileOperator = new Mock<IMediaItemOperator>();
		fileOperator.Setup(x => x.TargetMediaType).Returns(MediaType.Image);
		fileOperator
			.Setup(x => x.ReanalyzeMediaItemAsync(It.IsAny<long>(), It.IsAny<CancellationToken>()))
			.ReturnsAsync((long id, CancellationToken _) => {
				this._reanalyzed.Enqueue(id);
				return null;
			});
		typeService.Setup(x => x.CreateMediaItemOperators()).Returns([fileOperator.Object]);
		var factory = new Mock<IMediaItemFactory>();
		factory.Setup(x => x.MediaType).Returns(MediaType.Image);
		typeService.Setup(x => x.GetMediaItemFactory(It.IsAny<string>())).Returns(factory.Object);
		var hashUpdater = new Mock<IFileHashUpdaterService>();
		hashUpdater.Setup(x => x.EnqueueHashUpdate(It.IsAny<long>())).Callback<long>(this._hashed.Enqueue);
		var config = TestConfigModelFactory.Create();
		var cloudOnlyFiles = new TestCloudOnlyFiles().CreatePolicy(config, scanMode);
		using var registrar = new FileRegistrar(config, NullLogger<FileRegistrar>.Instance, typeService.Object, cloudOnlyFiles: cloudOnlyFiles);
		using var sut = new FileStatusUpdaterService(this._dbFactory, hashUpdater.Object, typeService.Object, this._writeCoordinator, fileRegistrar: registrar, cloudOnlyFiles: cloudOnlyFiles);

		await sut.UpdateFileInfo();
		using var timeout = new CancellationTokenSource(TestTimeouts.Wait);
		while (!registrar.Worker.IsIdle) {
			await Task.Delay(10, timeout.Token);
		}
	}

	/// <summary>
	/// 保存されているレコードを取得します。
	/// </summary>
	/// <returns>ID ごとのレコード。</returns>
	private async Task<Dictionary<long, MediaItem>> GetItemsAsync() {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItems.AsNoTracking().ToDictionaryAsync(x => x.MediaItemId);
	}
}