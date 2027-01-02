using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.FileHashUpdater;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.FileHashUpdater;

/// <summary>
/// <see cref="FileHashUpdaterService"/> の単体テスト。
/// </summary>
public sealed class FileHashUpdaterServiceTests : IDisposable {
	private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "MediaDeckFileHashTests_" + Guid.NewGuid().ToString("N"));
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly DatabaseWriteCoordinator _writeCoordinator = new();
	private readonly FileHashUpdaterService _sut;

	/// <summary>
	/// <see cref="FileHashUpdaterServiceTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FileHashUpdaterServiceTests() {
		Directory.CreateDirectory(this._tempDir);
		this._sut = new FileHashUpdaterService(this._dbFactory, this._writeCoordinator, NullLogger<FileHashUpdaterService>.Instance);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._sut.Dispose();
		this._writeCoordinator.Dispose();
		this._dbFactory.Dispose();
		TestFiles.DeleteDirectory(this._tempDir);
	}

	/// <summary>
	/// 途中のファイルが読めなくても残りの処理が続き、先頭が同じファイルだけが全体のハッシュまで計算されることを検証します。
	/// </summary>
	[Fact]
	public async Task EnqueueHashUpdateRange_WithUnreadableFile_ContinuesAndHashesDuplicateCandidates() {
		var missing = Path.Combine(this._tempDir, "missing.jpg");
		var first = this.CreateFile("first.jpg", 1);
		var second = this.CreateFile("second.jpg", 1);
		var unique = this.CreateFile("unique.jpg", 2);
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(1, missing),
			TestMediaItems.Create(2, first),
			TestMediaItems.Create(3, second),
			TestMediaItems.Create(4, unique));

		this._sut.EnqueueHashUpdateRange([1, 2, 3, 4]);
		await this.WaitUntilAsync(items => items[2].FullHash != null && items[3].FullHash != null);

		var result = await this.GetItemsAsync();
		result[1].PreHash.ShouldBeNull();
		result[2].PreHash.ShouldBe(FileHashUtility.ComputeFileHash(first));
		result[2].FullHash.ShouldBe(FileHashUtility.ComputeFullFileHash(first));
		result[3].FullHash.ShouldBe(result[2].FullHash);
		result[4].PreHash.ShouldNotBeNull();
		result[4].FullHash.ShouldBeNull();
	}

	/// <summary>
	/// 重複の相手がいなくなったファイルの全体のハッシュが消え、重複しているファイルのものは残ることを検証します。
	/// </summary>
	[Fact]
	public async Task ClearFullHash_RemovesOnlyHashesWithoutDuplicates() {
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			CreateHashed(1, "same", "full"),
			CreateHashed(2, "same", "full"),
			CreateHashed(3, "single", "full"),
			CreateHashed(4, "pair", "full"),
			CreateHashed(5, "pair", "full", isExists: false));

		await this._sut.ClearFullHashForNonDuplicatePreHashAsync(CancellationToken.None);

		var result = await this.GetItemsAsync();
		result.Values.Where(x => x.FullHash != null).Select(x => x.MediaItemId).Order().ShouldBe([1L, 2L, 5L]);
		result[3].FullHashUpdatedTime.ShouldBeNull();
	}

	/// <summary>
	/// 存在しないファイル、読み込めなかったファイル、フォルダグループが、一括更新の対象にならないことを検証します。
	/// </summary>
	[Fact]
	public async Task EnqueueAllHashUpdatesAsync_SkipsItemsThatCannotBeHashed() {
		var normal = this.CreateFile("normal.jpg", 1);
		var broken = this.CreateFile("broken.jpg", 2);
		var gone = this.CreateFile("gone.jpg", 3);
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(1, normal),
			TestMediaItems.Create(2, broken, configure: x => x.HealthStatus = FileHealthStatus.ReadError),
			TestMediaItems.Create(3, gone, configure: x => x.IsExists = false),
			TestMediaItems.Create(4, this._tempDir, MediaType.FolderGroup));

		await this._sut.EnqueueAllHashUpdatesAsync();
		await this.WaitUntilAsync(items => items[1].PreHash != null && this._sut.PreHashWorker.IsIdle);

		(await this.GetItemsAsync()).Values.Where(x => x.PreHash != null).Select(x => x.MediaItemId).ShouldBe([1L]);
	}

	/// <summary>
	/// 中身が変わって先頭のハッシュが新しくなった重複ファイルだけ、全体のハッシュが計算し直されることを検証します。
	/// </summary>
	[Fact]
	public async Task CheckAndEnqueueFullHashUpdatesAsync_RecalculatesOnlyOutdatedHashes() {
		var outdated = this.CreateFile("outdated.jpg", 1);
		var latest = this.CreateFile("latest.jpg", 1);
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			CreateHashed(1, "same", "old", outdated, preHashTime: new DateTime(2026, 1, 3)),
			CreateHashed(2, "same", "kept", latest));

		await this._sut.CheckAndEnqueueFullHashUpdatesAsync();
		await this.WaitUntilAsync(items => items[1].FullHash != "old" && this._sut.FullHashWorker.IsIdle);

		var result = await this.GetItemsAsync();
		result[1].FullHash.ShouldBe(FileHashUtility.ComputeFullFileHash(outdated));
		result[2].FullHash.ShouldBe("kept");
	}

	/// <summary>
	/// 中身が変わったファイルの全体のハッシュは PreHash の更新と同時に消え、変わっていないファイルのものは残ることを検証します（#395）。
	/// </summary>
	/// <param name="isPreHashChanged">先頭のハッシュが変わったかどうか</param>
	/// <param name="isWrittenAfterFullHash">全体のハッシュを計算したあとに書き込まれたかどうか</param>
	/// <param name="expectedFullHash">PreHash の更新直後の全体のハッシュ</param>
	[Theory]
	[InlineData(true, true, null)]
	[InlineData(true, false, null)]
	[InlineData(false, true, null)]
	[InlineData(false, false, "full")]
	public async Task PreHashUpdate_ClearsOutdatedFullHash(bool isPreHashChanged, bool isWrittenAfterFullHash, string? expectedFullHash) {
		var path = this.CreateFile("target.jpg", 1);
		File.SetLastWriteTime(path, new DateTime(2026, 1, isWrittenAfterFullHash ? 3 : 1));
		var preHash = FileHashUtility.ComputeFileHash(path);
		await TestMediaItems.SeedAsync(this._dbFactory, CreateHashed(1, isPreHashChanged ? "old" : preHash, "full", path));

		await this._sut.UpdatePreHashAsync(1, CancellationToken.None);

		(await this.GetItemsAsync())[1].FullHash.ShouldBe(expectedFullHash);
	}

	/// <summary>
	/// クラウドにしかないファイルは、一括更新でも個別の更新でも、ダウンロードしてよい設定の場合だけハッシュを計算することを検証します。
	/// 記録が古くても、ファイルの今の状態で判断します。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い</param>
	/// <param name="expectedIds">ハッシュを計算するファイルの ID</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, new[] { 1L })]
	[InlineData(CloudOnlyFileScanMode.Download, new[] { 1L, 2L, 3L })]
	public async Task EnqueueAllHashUpdatesAsync_ReadsCloudOnlyFilesOnlyWhenDownloadIsAllowed(CloudOnlyFileScanMode scanMode, long[] expectedIds) {
		var local = this.CreateFile("local.jpg", 1);
		var cloud = this.CreateFile("cloud.jpg", 2);
		var freed = this.CreateFile("freed.jpg", 3);
		await TestMediaItems.SeedAsync(
			this._dbFactory,
			TestMediaItems.Create(1, local),
			TestMediaItems.Create(2, cloud, configure: x => x.IsCloudOnly = true),
			TestMediaItems.Create(3, freed));
		var policy = new TestCloudOnlyFiles(cloud, freed).CreatePolicy(TestConfigModelFactory.Create(), scanMode);
		using var sut = new FileHashUpdaterService(this._dbFactory, this._writeCoordinator, NullLogger<FileHashUpdaterService>.Instance, cloudOnlyFiles: policy);

		await sut.EnqueueAllHashUpdatesAsync();
		sut.EnqueueHashUpdate(3);
		await this.WaitUntilAsync(_ => sut.PreHashWorker.IsIdle);

		(await this.GetItemsAsync()).Values.Where(x => x.PreHash != null).Select(x => x.MediaItemId).Order().ShouldBe(expectedIds);
	}

	private static MediaItem CreateHashed(long id, string preHash, string fullHash, string? path = null, bool isExists = true, DateTime? preHashTime = null) {
		return TestMediaItems.Create(id, path, configure: x => {
			x.PreHash = preHash;
			x.PreHashUpdatedTime = preHashTime ?? new DateTime(2026, 1, 1);
			x.FullHash = fullHash;
			x.FullHashUpdatedTime = new DateTime(2026, 1, 2);
			x.IsExists = isExists;
		});
	}

	private string CreateFile(string name, byte content) {
		var path = Path.Combine(this._tempDir, name);
		File.WriteAllBytes(path, [content, content, content]);
		return path;
	}

	private async Task<Dictionary<long, MediaItem>> GetItemsAsync() {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItems.AsNoTracking().ToDictionaryAsync(x => x.MediaItemId);
	}

	/// <summary>
	/// 保存されたレコードが条件を満たすまで待機します。
	/// </summary>
	/// <param name="condition">待ち終える条件</param>
	/// <returns>完了を表すタスク</returns>
	private async Task WaitUntilAsync(Func<Dictionary<long, MediaItem>, bool> condition) {
		var timeout = DateTime.UtcNow + TestTimeouts.Wait;
		while (!condition(await this.GetItemsAsync())) {
			(DateTime.UtcNow < timeout).ShouldBeTrue("時間内にハッシュの更新が終わりませんでした");
			await Task.Delay(20);
		}
	}
}