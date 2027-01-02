using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.FileChangeMonitor;
using Microsoft.Extensions.Logging.Abstractions;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.FileChangeMonitor;

/// <summary>
/// <see cref="FileChangeTracker"/> の、中身がクラウドにしかないファイルの扱いの単体テスト。
/// </summary>
public sealed class FileChangeTrackerCloudOnlyTests : IDisposable {
	private readonly string _root = Directory.CreateTempSubdirectory("MediaDeck_TrackerCloudOnly_").FullName;
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly ConfigModel _config = TestConfigModelFactory.Create();
	private readonly TestCloudOnlyFiles _cloudOnlyFiles = new();

	/// <summary>
	/// <see cref="FileChangeTrackerCloudOnlyTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FileChangeTrackerCloudOnlyTests() {
		this._config.FolderManagerConfig.Folders.Add(new FolderModel { FolderPath = this._root });
	}

	/// <summary>
	/// テストで使用したリソースを解放します。
	/// </summary>
	public void Dispose() {
		this._dbFactory.Dispose();
		TestFiles.DeleteDirectory(this._root);
	}

	/// <summary>
	/// クラウドにしかないかどうかの変化を知らせ、ダウンロードされた未読み込みのファイルだけ、そのあとに再解析を頼むことを検証します。
	/// 確認が必要な変更としては出しません。
	/// </summary>
	[Fact]
	public async Task OnChanged_ReportsCloudOnlyChangesAndReadsDownloadedFiles() {
		var downloaded = this.CreateFile("downloaded.jpg");
		var freed = this.CreateFile("freed.jpg");
		var cloud = this.CreateFile("cloud.jpg");
		var local = this.CreateFile("local.jpg");
		this._cloudOnlyFiles.Add(freed);
		this._cloudOnlyFiles.Add(cloud);
		await TestMediaItems.SeedAsync(this._dbFactory,
			CreateItem(1, downloaded, SetUnread),
			CreateItem(2, freed),
			CreateItem(3, cloud, SetUnread),
			CreateItem(4, local));
		using var tracker = this.CreateTracker();
		var events = new List<string>();
		using var changes = tracker.CloudOnlyChanged.Subscribe(x => events.AddRange(x.OrderBy(c => c.MediaItemId).Select(c => $"{c.MediaItemId}:{c.IsCloudOnly}")));
		using var requests = tracker.ReanalyzeRequested.Subscribe(x => events.AddRange(x.Select(r => $"read:{r.MediaItemId}")));

		foreach (var path in (string[])[downloaded, freed, cloud, local]) {
			tracker.OnChanged(path);
		}
		await tracker.ProcessPendingChangesAsync();

		events.ShouldBe(["1:False", "2:True", "read:1"]);
		tracker.UnprocessedChanges.ShouldBeEmpty();
	}

	/// <summary>
	/// クラウドにしかないまま更新された読み込みエラーのファイルは、ダウンロードしてよい設定の場合だけ再解析を頼むことを検証します。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <param name="isRequested">再解析を頼むかどうか。</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, false)]
	[InlineData(CloudOnlyFileScanMode.Download, true)]
	public async Task OnChanged_WhenErrorFileChangesInCloud_RequestsReanalyzeOnlyWhenDownloadIsAllowed(CloudOnlyFileScanMode scanMode, bool isRequested) {
		var path = this.CreateFile("error.jpg");
		this._cloudOnlyFiles.Add(path);
		await TestMediaItems.SeedAsync(this._dbFactory, CreateItem(1, path, x => {
			x.IsCloudOnly = true;
			x.HealthStatus = FileHealthStatus.ReadError;
			x.FileSize++;
		}));
		using var tracker = this.CreateTracker(scanMode);
		var requested = new List<long>();
		using var requests = tracker.ReanalyzeRequested.Subscribe(x => requested.AddRange(x.Select(r => r.MediaItemId)));

		tracker.OnChanged(path);
		await tracker.ProcessPendingChangesAsync();

		requested.ShouldBe(isRequested ? [1L] : []);
	}

	/// <summary>
	/// ハッシュのない未読み込みのファイルの移動を、名前・サイズ・更新日時で見つけることを検証します。対象にしない設定でも、登録済みのファイルの移動は追います。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <param name="isSameBatch">削除と追加が、まとめて届くかどうか。</param>
	/// <param name="isDeletedFirst">まとめて届かない場合に、削除が先に届くかどうか。</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, true, true)]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, false, true)]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, false, false)]
	[InlineData(CloudOnlyFileScanMode.Exclude, true, true)]
	[InlineData(CloudOnlyFileScanMode.Exclude, false, true)]
	public async Task Move_OfUnreadFile_IsDetectedByNameSizeAndTime(CloudOnlyFileScanMode scanMode, bool isSameBatch, bool isDeletedFirst) {
		var newPath = this.CreateFile(Path.Combine("after", "photo.jpg"));
		var oldPath = Path.Combine(this._root, "before", "photo.jpg");
		this._cloudOnlyFiles.Add(newPath);
		await TestMediaItems.SeedAsync(this._dbFactory, CreateItem(1, newPath, x => {
			SetUnread(x);
			SetPath(x, oldPath);
		}));
		using var tracker = this.CreateTracker(scanMode);

		if (isDeletedFirst) {
			tracker.OnDeleted(oldPath);
		} else {
			tracker.OnCreated(newPath);
		}
		if (!isSameBatch) {
			await tracker.ProcessPendingChangesAsync();
			tracker.UnprocessedChanges.ShouldHaveSingleItem().ChangeType.ShouldBe(isDeletedFirst ? FileChangeType.Deleted : FileChangeType.Added);
		}
		if (isDeletedFirst) {
			tracker.OnCreated(newPath);
		} else {
			tracker.OnDeleted(oldPath);
		}
		await tracker.ProcessPendingChangesAsync();

		var change = tracker.UnprocessedChanges.ShouldHaveSingleItem();
		(change.ChangeType, change.MediaItemId, change.OldPath, change.NewPath).ShouldBe((FileChangeType.Moved, 1L, oldPath, newPath));
		this._cloudOnlyFiles.Downloaded.ShouldBeEmpty();
	}

	/// <summary>
	/// 読み込み済みでハッシュのあるファイルが、クラウドにしかない状態で移動した場合も、移動として見つけることを検証します。
	/// </summary>
	[Fact]
	public async Task Move_OfReadFileThatIsCloudOnly_IsDetected() {
		var newPath = this.CreateFile(Path.Combine("after", "photo.jpg"));
		var oldPath = Path.Combine(this._root, "before", "photo.jpg");
		this._cloudOnlyFiles.Add(newPath);
		await TestMediaItems.SeedAsync(this._dbFactory, CreateItem(1, newPath, x => {
			x.PreHash = FileHashUtility.ComputeFileHash(newPath);
			SetPath(x, oldPath);
		}));
		using var tracker = this.CreateTracker();

		tracker.OnDeleted(oldPath);
		tracker.OnCreated(newPath);
		await tracker.ProcessPendingChangesAsync();

		tracker.UnprocessedChanges.ShouldHaveSingleItem().ChangeType.ShouldBe(FileChangeType.Moved);
	}

	/// <summary>
	/// 名前・サイズ・更新日時のどれかが違うときは、別のファイルとして、削除と追加に分けることを検証します。
	/// </summary>
	/// <param name="difference">違うもの。</param>
	[Theory]
	[InlineData("name")]
	[InlineData("size")]
	[InlineData("time")]
	public async Task Move_WhenNameSizeOrTimeDiffers_IsNotMatched(string difference) {
		var newPath = this.CreateFile(Path.Combine("after", "photo.jpg"));
		this._cloudOnlyFiles.Add(newPath);
		var oldPath = Path.Combine(this._root, "before", difference == "name" ? "other.jpg" : "photo.jpg");
		await TestMediaItems.SeedAsync(this._dbFactory, CreateItem(1, newPath, x => {
			SetUnread(x);
			SetPath(x, oldPath);
			x.FileSize += difference == "size" ? 1 : 0;
			x.ModifiedTime = x.ModifiedTime.AddSeconds(difference == "time" ? 1 : 0);
		}));
		using var tracker = this.CreateTracker();

		tracker.OnDeleted(oldPath);
		tracker.OnCreated(newPath);
		await tracker.ProcessPendingChangesAsync();

		tracker.UnprocessedChanges.Select(x => x.ChangeType).ShouldBe([FileChangeType.Added, FileChangeType.Deleted], ignoreOrder: true);
	}

	/// <summary>
	/// 増えたクラウドにしかないファイルを、対象にしない設定では出さず、それ以外の設定では追加として出すことを検証します。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <param name="expectedCount">出す件数。</param>
	[Theory]
	[InlineData(CloudOnlyFileScanMode.Exclude, 0)]
	[InlineData(CloudOnlyFileScanMode.RegisterWithoutDownload, 1)]
	[InlineData(CloudOnlyFileScanMode.Download, 1)]
	public async Task OnCreated_FollowsScanMode(CloudOnlyFileScanMode scanMode, int expectedCount) {
		var path = this.CreateFile("new.jpg");
		this._cloudOnlyFiles.Add(path);
		using var tracker = this.CreateTracker(scanMode);

		tracker.OnCreated(path);
		await tracker.ProcessPendingChangesAsync();

		tracker.UnprocessedChanges.Count(x => x.ChangeType == FileChangeType.Added && x.NewPath == path).ShouldBe(expectedCount);
		tracker.UnprocessedChanges.Count.ShouldBe(expectedCount);
		this._cloudOnlyFiles.Downloaded.ShouldBeEmpty();
	}

	/// <summary>
	/// 今のファイルの状態に合わせたレコードを作ります。
	/// </summary>
	/// <param name="id">メディアアイテム ID。</param>
	/// <param name="path">ファイルのパス。</param>
	/// <param name="configure">追加の設定。</param>
	/// <returns>作ったレコード。</returns>
	private static MediaItem CreateItem(long id, string path, Action<MediaItem>? configure = null) {
		return TestMediaItems.Create(id, path, configure: x => {
			var file = new FileInfo(path);
			x.FileSize = file.Length;
			x.ModifiedTime = file.LastWriteTime;
			configure?.Invoke(x);
		});
	}

	/// <summary>
	/// レコードを、中身を読んでいない状態にします。
	/// </summary>
	/// <param name="item">対象のレコード。</param>
	private static void SetUnread(MediaItem item) {
		item.HealthStatus = FileHealthStatus.NotRead;
		item.IsCloudOnly = true;
	}

	/// <summary>
	/// 記録されているパスを変えます。
	/// </summary>
	/// <param name="item">対象のレコード。</param>
	/// <param name="path">新しいパス。</param>
	private static void SetPath(MediaItem item, string path) {
		item.FilePath = path;
		item.DirectoryPath = Path.GetDirectoryName(path)!;
	}

	/// <summary>
	/// 監視しているフォルダーの中にファイルを作ります。
	/// </summary>
	/// <param name="relativePath">フォルダーからの相対パス。</param>
	/// <returns>作ったファイルのパス。</returns>
	private string CreateFile(string relativePath) {
		var path = Path.Combine(this._root, relativePath);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllText(path, relativePath);
		return path;
	}

	/// <summary>
	/// テスト対象を作ります。
	/// </summary>
	/// <param name="scanMode">クラウドにしかないファイルの扱い。</param>
	/// <returns>テスト対象。</returns>
	private FileChangeTracker CreateTracker(CloudOnlyFileScanMode scanMode = CloudOnlyFileScanMode.RegisterWithoutDownload) {
		return new FileChangeTracker(this._dbFactory, NullLogger<FileChangeTracker>.Instance, this._config, this._cloudOnlyFiles.CreatePolicy(this._config, scanMode)) {
			// 自動の処理が先に動くと、まとめて届いたことにならない
			StabilityDelay = TimeSpan.FromMinutes(1)
		};
	}
}