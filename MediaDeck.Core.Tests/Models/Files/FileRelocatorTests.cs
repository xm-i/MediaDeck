using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Services.FileChangeMonitor;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="FileRelocator"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class FileRelocatorTests : IDisposable {
	private readonly string _tempDir;
	private readonly string _libraryDir;
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly AppNotificationDispatcher _notificationDispatcher = new();
	private readonly List<AppNotification> _notifications = [];
	private readonly IDisposable _subscription;
	private readonly FileChangeTracker _tracker;
	private readonly FileRegistrar _fileRegistrar;
	private readonly FileChangeMonitorService _monitor;
	private readonly Mock<IOpenFileReleaseService> _openFileReleaseService = new();
	private readonly List<string[]> _releasedPaths = [];
	private readonly FileRelocator _relocator;

	/// <summary>
	/// <see cref="FileRelocatorTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FileRelocatorTests() {
		this._tempDir = Path.Combine(Path.GetTempPath(), "MediaDeckFileRelocatorTests_" + Guid.NewGuid().ToString("N"));
		this._libraryDir = Path.Combine(this._tempDir, "library");
		Directory.CreateDirectory(this._libraryDir);
		this._subscription = this._notificationDispatcher.Notify.Subscribe(this._notifications.Add);

		var config = TestConfigModelFactory.Create();
		this._tracker = new FileChangeTracker(this._dbFactory, NullLogger<FileChangeTracker>.Instance, config);
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		this._fileRegistrar = new FileRegistrar(config, NullLogger<FileRegistrar>.Instance, mediaItemTypeService.Object);
		this._monitor = new FileChangeMonitorService(
			this._dbFactory,
			this._tracker,
			NullLogger<FileChangeMonitorService>.Instance,
			this._notificationDispatcher,
			this._fileRegistrar,
			new DatabaseWriteCoordinator(),
			new StubStringProvider(),
			new Mock<IFilePathService>().Object,
			TestTagUsageCountUpdater.Create());

		var folderManagerConfig = new FolderManagerConfigModel();
		folderManagerConfig.Folders.Add(new FolderModel { FolderPath = this._libraryDir });
		this._openFileReleaseService
			.Setup(x => x.ReleaseAsync(It.IsAny<IEnumerable<string>>()))
			.Callback<IEnumerable<string>>(x => this._releasedPaths.Add([.. x]))
			.Returns(Task.CompletedTask);
		this._relocator = new FileRelocator(this._dbFactory, this._monitor, folderManagerConfig, this._openFileReleaseService.Object, this._notificationDispatcher, new StubStringProvider(), NullLogger<FileRelocator>.Instance);
	}

	/// <summary>
	/// テストで作ったファイルとリソースを破棄します。
	/// </summary>
	public void Dispose() {
		this._subscription.Dispose();
		this._monitor.Dispose();
		this._fileRegistrar.Dispose();
		this._dbFactory.Dispose();
		if (Directory.Exists(this._tempDir)) {
			TestFiles.DeleteDirectory(this._tempDir);
		}
	}

	/// <summary>
	/// Windows で使えないファイル名を判定できることを検証します。
	/// </summary>
	/// <param name="fileName">判定するファイル名。</param>
	/// <param name="expected">期待する判定結果。</param>
	[Theory]
	[InlineData("photo.jpg", FileNameValidationResult.Valid)]
	[InlineData("写真 2026.png", FileNameValidationResult.Valid)]
	[InlineData("console.jpg", FileNameValidationResult.Valid)]
	[InlineData("", FileNameValidationResult.Empty)]
	[InlineData("   ", FileNameValidationResult.Empty)]
	[InlineData("a/b.jpg", FileNameValidationResult.InvalidCharacters)]
	[InlineData("a\\b.jpg", FileNameValidationResult.InvalidCharacters)]
	[InlineData("what?.jpg", FileNameValidationResult.InvalidCharacters)]
	[InlineData("a\tb.jpg", FileNameValidationResult.InvalidCharacters)]
	[InlineData("photo.", FileNameValidationResult.InvalidEnding)]
	[InlineData("photo.jpg ", FileNameValidationResult.InvalidEnding)]
	[InlineData("CON", FileNameValidationResult.Reserved)]
	[InlineData("nul.txt", FileNameValidationResult.Reserved)]
	[InlineData("COM1.jpg", FileNameValidationResult.Reserved)]
	public void ValidateFileName_ReturnsExpectedResult(string fileName, FileNameValidationResult expected) {
		FileRelocator.ValidateFileName(fileName).ShouldBe(expected);
	}

	/// <summary>
	/// 登録済みフォルダと同じか、その中にあるパスだけを登録済みフォルダの中と判定することを検証します。
	/// </summary>
	[Fact]
	public void IsInsideRegisteredFolders_MatchesSelfAndDescendantsOnly() {
		var root = Path.Combine(this._tempDir, "lib");
		string[] folders = [root];

		FileRelocator.IsInsideRegisteredFolders(root, folders).ShouldBeTrue();
		FileRelocator.IsInsideRegisteredFolders(Path.Combine(root, "sub", "deep"), folders).ShouldBeTrue();
		FileRelocator.IsInsideRegisteredFolders(root + "2", folders).ShouldBeFalse();
		FileRelocator.IsInsideRegisteredFolders(this._tempDir, folders).ShouldBeFalse();
	}

	/// <summary>
	/// 子フォルダを名前順に列挙し、子フォルダの有無を判定できることを検証します。
	/// </summary>
	[Fact]
	public void GetChildFolders_ReturnsSortedChildren() {
		Directory.CreateDirectory(Path.Combine(this._libraryDir, "b"));
		Directory.CreateDirectory(Path.Combine(this._libraryDir, "a", "inner"));
		File.WriteAllBytes(Path.Combine(this._libraryDir, "file.jpg"), [1]);

		FileRelocator.GetChildFolders(this._libraryDir).Select(x => Path.GetFileName(x)).ShouldBe(["a", "b"]);
		FileRelocator.HasChildFolders(this._libraryDir).ShouldBeTrue();
		FileRelocator.HasChildFolders(Path.Combine(this._libraryDir, "b")).ShouldBeFalse();
		FileRelocator.GetChildFolders(Path.Combine(this._tempDir, "missing")).ShouldBeEmpty();
	}

	/// <summary>
	/// 名前を変更すると実ファイルと DB のパスが変わり、評価などは同じアイテムのまま残ることを検証します。
	/// </summary>
	[Fact]
	public async Task RenameAsync_RenamesFileAndUpdatesDatabase() {
		var oldPath = this.CreateFile("old.jpg");
		await this.AddMediaItemAsync(1, oldPath, MediaType.Image, rate: 4);

		var result = await this._relocator.RenameAsync(CreateModel(1, oldPath, MediaType.Image), "new.jpg");

		result.ShouldBe(FileRenameResult.Success);
		var newPath = Path.Combine(this._libraryDir, "new.jpg");
		File.Exists(oldPath).ShouldBeFalse();
		File.Exists(newPath).ShouldBeTrue();
		var item = await this.GetMediaItemAsync(1);
		item.FilePath.ShouldBe(newPath);
		item.DirectoryPath.ShouldBe(this._libraryDir);
		item.Rate.ShouldBe(4);
	}

	/// <summary>
	/// 名前を変更する前に、アプリ自身が開いているファイルを閉じさせることを検証します。
	/// </summary>
	[Fact]
	public async Task RenameAsync_ReleasesOpenFileBeforeMoving() {
		var oldPath = this.CreateFile("old.mp4");
		await this.AddMediaItemAsync(1, oldPath, MediaType.Video);
		var releasedCountAtMove = -1;
		this._relocator.MoveFile = (from, to) => {
			releasedCountAtMove = this._releasedPaths.Count;
			File.Move(from, to);
		};

		var result = await this._relocator.RenameAsync(CreateModel(1, oldPath, MediaType.Video), "new.mp4");

		result.ShouldBe(FileRenameResult.Success);
		releasedCountAtMove.ShouldBe(1);
		this._releasedPaths.ShouldHaveSingleItem().ShouldBe([oldPath]);
	}

	/// <summary>
	/// 裏の処理がファイルを使用中のときは、使い終わるまで試し直し、そのたびにアプリ自身が開いているファイルを閉じさせることを検証します。
	/// </summary>
	[Fact]
	public async Task RenameAsync_WhenFileIsInUse_RetriesUntilReleased() {
		var oldPath = this.CreateFile("old.mp4");
		await this.AddMediaItemAsync(1, oldPath, MediaType.Video);
		var attempts = this.BlockMoves(3);

		var result = await this._relocator.RenameAsync(CreateModel(1, oldPath, MediaType.Video), "new.mp4");

		result.ShouldBe(FileRenameResult.Success);
		attempts().ShouldBe(4);
		this._releasedPaths.Count.ShouldBe(4);
		(await this.GetMediaItemAsync(1)).FilePath.ShouldBe(Path.Combine(this._libraryDir, "new.mp4"));
	}

	/// <summary>
	/// 使用中のままのファイルはあきらめて失敗とし、使用中以外のエラーでは試し直さないことを検証します。
	/// </summary>
	[Fact]
	public async Task RenameAsync_GivesUpWhenFileStaysInUse_AndDoesNotRetryOtherErrors() {
		var oldPath = this.CreateFile("old.mp4");
		await this.AddMediaItemAsync(1, oldPath, MediaType.Video);
		var attempts = this.BlockMoves(int.MaxValue);

		(await this._relocator.RenameAsync(CreateModel(1, oldPath, MediaType.Video), "new.mp4")).ShouldBe(FileRenameResult.Failed);

		attempts().ShouldBe(30);
		File.Exists(oldPath).ShouldBeTrue();
		(await this.GetMediaItemAsync(1)).FilePath.ShouldBe(oldPath);

		var deniedAttempts = 0;
		this._relocator.MoveFile = (_, _) => {
			deniedAttempts++;
			throw new UnauthorizedAccessException();
		};
		(await this._relocator.RenameAsync(CreateModel(1, oldPath, MediaType.Video), "new.mp4")).ShouldBe(FileRenameResult.Failed);
		deniedAttempts.ShouldBe(1);
	}

	/// <summary>
	/// 移動する前に、対象のファイルをまとめて閉じさせ、使用中のファイルは試し直すことを検証します。
	/// </summary>
	[Fact]
	public async Task MoveAsync_ReleasesOpenFilesAndRetriesFileInUse() {
		var destination = Path.Combine(this._libraryDir, "dest");
		Directory.CreateDirectory(destination);
		var first = this.CreateFile("a.mp4");
		var second = this.CreateFile("b.mp4");
		await this.AddMediaItemAsync(1, first, MediaType.Video);
		await this.AddMediaItemAsync(2, second, MediaType.Video);
		var attempts = this.BlockMoves(2);

		var result = await this._relocator.MoveAsync(
			[CreateModel(1, first, MediaType.Video), CreateModel(2, second, MediaType.Video)],
			destination);

		result.ShouldBe(new FileMoveResult(2, 0, 0));
		attempts().ShouldBe(4);
		this._releasedPaths[0].ShouldBe([first, second]);
		this._releasedPaths.Skip(1).ShouldAllBe(x => x.SequenceEqual(new[] { first }));
	}

	/// <summary>
	/// 最初の指定した回数だけ、使用中のエラー（共有違反）で移動を失敗させます。
	/// </summary>
	/// <param name="count">失敗させる回数。</param>
	/// <returns>移動を試した回数を取得するデリゲート。</returns>
	private Func<int> BlockMoves(int count) {
		var attempts = 0;
		this._relocator.MoveRetryDelay = TimeSpan.Zero;
		this._relocator.MoveFile = (from, to) => {
			attempts++;
			if (attempts <= count) {
				throw new IOException("in use", unchecked((int)0x80070020));
			}
			File.Move(from, to);
		};
		return () => attempts;
	}

	/// <summary>
	/// 同じ名前のファイルがある場合は名前を変更せず、DB もそのままにすることを検証します。
	/// </summary>
	[Fact]
	public async Task RenameAsync_ReturnsAlreadyExists_WhenTargetExists() {
		var oldPath = this.CreateFile("old.jpg");
		this.CreateFile("taken.jpg");
		await this.AddMediaItemAsync(1, oldPath, MediaType.Image);

		var result = await this._relocator.RenameAsync(CreateModel(1, oldPath, MediaType.Image), "taken.jpg");

		result.ShouldBe(FileRenameResult.AlreadyExists);
		File.Exists(oldPath).ShouldBeTrue();
		(await this.GetMediaItemAsync(1)).FilePath.ShouldBe(oldPath);
	}

	/// <summary>
	/// 使えない名前や、元のファイルが無い場合の結果を検証します。
	/// </summary>
	[Fact]
	public async Task RenameAsync_ReturnsErrors_ForInvalidNameOrMissingSource() {
		var path = this.CreateFile("old.jpg");
		var missing = Path.Combine(this._libraryDir, "missing.jpg");

		(await this._relocator.RenameAsync(CreateModel(1, path, MediaType.Image), "a?.jpg")).ShouldBe(FileRenameResult.InvalidName);
		(await this._relocator.RenameAsync(CreateModel(1, path, MediaType.Image), "old.jpg")).ShouldBe(FileRenameResult.Unchanged);
		(await this._relocator.RenameAsync(CreateModel(2, missing, MediaType.Image), "x.jpg")).ShouldBe(FileRenameResult.SourceNotFound);
		(await this._relocator.RenameAsync(CreateModel(3, this._libraryDir, MediaType.FolderGroup), "x")).ShouldBe(FileRenameResult.InvalidName);
	}

	/// <summary>
	/// 登録済みフォルダの中へ移動すると実ファイルと DB のパスが変わり、同じ名前のファイルがあるものは飛ばすことを検証します。
	/// </summary>
	[Fact]
	public async Task MoveAsync_MovesFilesAndSkipsConflicts() {
		var destination = Path.Combine(this._libraryDir, "dest");
		Directory.CreateDirectory(destination);
		var first = this.CreateFile("first.jpg");
		var conflict = this.CreateFile("conflict.jpg");
		File.WriteAllBytes(Path.Combine(destination, "conflict.jpg"), [9]);
		await this.AddMediaItemAsync(1, first, MediaType.Image);
		await this.AddMediaItemAsync(2, conflict, MediaType.Image);

		var result = await this._relocator.MoveAsync(
			[CreateModel(1, first, MediaType.Image), CreateModel(2, conflict, MediaType.Image)],
			destination);

		result.ShouldBe(new FileMoveResult(1, 1, 0));
		var movedPath = Path.Combine(destination, "first.jpg");
		File.Exists(movedPath).ShouldBeTrue();
		var moved = await this.GetMediaItemAsync(1);
		moved.FilePath.ShouldBe(movedPath);
		moved.DirectoryPath.ShouldBe(destination);
		(await this.GetMediaItemAsync(2)).FilePath.ShouldBe(conflict);
		File.Exists(conflict).ShouldBeTrue();
		this._notifications.Select(x => x.Message).ShouldBe(["FileRelocator_Moved", "FileRelocator_MoveSkipped_Message"]);
	}

	/// <summary>
	/// 登録済みフォルダの外へは移動しないことを検証します。
	/// </summary>
	[Fact]
	public async Task MoveAsync_RefusesDestinationOutsideLibrary() {
		var outside = Path.Combine(this._tempDir, "outside");
		Directory.CreateDirectory(outside);
		var path = this.CreateFile("photo.jpg");
		await this.AddMediaItemAsync(1, path, MediaType.Image);

		var result = await this._relocator.MoveAsync([CreateModel(1, path, MediaType.Image)], outside);

		result.ShouldBe(new FileMoveResult(0, 0, 1));
		File.Exists(path).ShouldBeTrue();
		(await this.GetMediaItemAsync(1)).FilePath.ShouldBe(path);
	}

	/// <summary>
	/// 一部のファイルが見つからなくても残りは移動され、失敗した件数が通知されることを検証します。
	/// </summary>
	[Fact]
	public async Task MoveAsync_WhenOneSourceIsMissing_MovesOthersAndNotifiesFailure() {
		var destination = Path.Combine(this._libraryDir, "dest");
		Directory.CreateDirectory(destination);
		var missing = Path.Combine(this._libraryDir, "missing.jpg");
		var photo = this.CreateFile("photo.jpg");
		await this.AddMediaItemAsync(1, missing, MediaType.Image);
		await this.AddMediaItemAsync(2, photo, MediaType.Image);

		var result = await this._relocator.MoveAsync(
			[CreateModel(1, missing, MediaType.Image), CreateModel(2, photo, MediaType.Image)],
			destination);

		result.ShouldBe(new FileMoveResult(1, 0, 1));
		(await this.GetMediaItemAsync(1)).FilePath.ShouldBe(missing);
		(await this.GetMediaItemAsync(2)).FilePath.ShouldBe(Path.Combine(destination, "photo.jpg"));
		this._notifications.Select(x => x.Message).ShouldBe(["FileRelocator_Moved", "FileRelocator_MoveFailed_Message"]);
	}

	/// <summary>
	/// 別々のフォルダにある同じ名前のファイルをまとめて移動しても、先に移動したファイルが上書きされないことを検証します。
	/// </summary>
	[Fact]
	public async Task MoveAsync_SameNameFromDifferentFolders_DoesNotOverwrite() {
		var destination = Path.Combine(this._libraryDir, "dest");
		var sub = Path.Combine(this._libraryDir, "sub");
		Directory.CreateDirectory(destination);
		Directory.CreateDirectory(sub);
		var first = this.CreateFile("photo.jpg");
		var second = this.CreateFile(Path.Combine("sub", "photo.jpg"));
		File.WriteAllBytes(second, [9]);
		await this.AddMediaItemAsync(1, first, MediaType.Image);
		await this.AddMediaItemAsync(2, second, MediaType.Image);

		var result = await this._relocator.MoveAsync(
			[CreateModel(1, first, MediaType.Image), CreateModel(2, second, MediaType.Image)],
			destination);

		result.ShouldBe(new FileMoveResult(1, 1, 0));
		File.ReadAllBytes(Path.Combine(destination, "photo.jpg")).ShouldBe([1, 2, 3]);
		File.ReadAllBytes(second).ShouldBe([9]);
		(await this.GetMediaItemAsync(2)).FilePath.ShouldBe(second);
	}

	/// <summary>
	/// 移動先に、ファイルが消えたあとも DB に残っている古い登録があっても、移動したファイルの登録先が実際の場所と一致することを検証します。
	/// </summary>
	[Fact]
	public async Task MoveAsync_WhenStaleRecordRemainsAtDestination_KeepsDatabaseConsistentWithDisk() {
		var destination = Path.Combine(this._libraryDir, "dest");
		Directory.CreateDirectory(destination);
		var photo = this.CreateFile("photo.jpg");
		var other = this.CreateFile("other.jpg");
		await this.AddMediaItemAsync(1, photo, MediaType.Image);
		await this.AddMediaItemAsync(2, other, MediaType.Image);
		var stalePath = Path.Combine(destination, "photo.jpg");
		await this.AddMediaItemAsync(3, stalePath, MediaType.Image);

		var result = await this._relocator.MoveAsync(
			[
				CreateModel(1, photo, MediaType.Image),
				CreateModel(2, other, MediaType.Image),
				CreateModel(3, stalePath, MediaType.Image)
			],
			destination);

		result.ShouldBe(new FileMoveResult(1, 2, 0));
		File.Exists((await this.GetMediaItemAsync(1)).FilePath).ShouldBeTrue();
		File.Exists((await this.GetMediaItemAsync(2)).FilePath).ShouldBeTrue();
	}

	/// <summary>
	/// 変更後の名前に、ファイルが消えたあとも DB に残っている古い登録があっても、登録先が実際の場所と一致することを検証します。
	/// </summary>
	[Fact]
	public async Task RenameAsync_WhenStaleRecordRemainsAtNewName_KeepsDatabaseConsistentWithDisk() {
		var oldPath = this.CreateFile("old.jpg");
		await this.AddMediaItemAsync(1, oldPath, MediaType.Image);
		await this.AddMediaItemAsync(2, Path.Combine(this._libraryDir, "new.jpg"), MediaType.Image, rate: 5);

		// DB と同じく、大文字と小文字の違いは同じパスとみなす
		var result = await this._relocator.RenameAsync(CreateModel(1, oldPath, MediaType.Image), "NEW.jpg");

		result.ShouldBe(FileRenameResult.AlreadyRegistered);
		(await this.GetMediaItemAsync(1)).FilePath.ShouldBe(oldPath);
		File.Exists(oldPath).ShouldBeTrue();
		(await this.GetMediaItemAsync(2)).Rate.ShouldBe(5);
	}

	/// <summary>
	/// 移動の途中で想定外の例外が起きたファイルを失敗として数え、ほかのファイルの移動と DB への反映を続けることを検証します（#390）。
	/// </summary>
	[Fact]
	public async Task MoveAsync_WhenUnexpectedExceptionOccurs_ContinuesAndUpdatesMovedItems() {
		var destination = Path.Combine(this._libraryDir, "sub");
		Directory.CreateDirectory(destination);
		var first = this.CreateFile("a.jpg");
		// ヌル文字を含むパスは、入出力の例外ではなく ArgumentException になる
		var broken = Path.Combine(this._libraryDir, "b\0.jpg");
		var last = this.CreateFile("c.jpg");
		await this.AddMediaItemAsync(1, first, MediaType.Image);
		await this.AddMediaItemAsync(3, last, MediaType.Image);

		var result = await this._relocator.MoveAsync([
			CreateModel(1, first, MediaType.Image),
			CreateModel(2, broken, MediaType.Image),
			CreateModel(3, last, MediaType.Image),
		], destination);

		result.ShouldBe(new FileMoveResult(2, 0, 1));
		(await this.GetMediaItemAsync(1)).FilePath.ShouldBe(Path.Combine(destination, "a.jpg"));
		(await this.GetMediaItemAsync(3)).FilePath.ShouldBe(Path.Combine(destination, "c.jpg"));
	}

	/// <summary>
	/// DB へ反映できなかったときは名前の変更を失敗とし、ファイル名を元に戻すことを検証します（#391）。
	/// </summary>
	[Fact]
	public async Task RenameAsync_WhenDatabaseUpdateFails_RestoresFileNameAndFails() {
		var oldPath = this.CreateFile("old.jpg");
		await this.AddMediaItemAsync(1, oldPath, MediaType.Image);
		await this.RejectPathUpdatesAsync();

		var result = await this._relocator.RenameAsync(CreateModel(1, oldPath, MediaType.Image), "new.jpg");

		result.ShouldBe(FileRenameResult.Failed);
		File.Exists(oldPath).ShouldBeTrue();
		File.Exists(Path.Combine(this._libraryDir, "new.jpg")).ShouldBeFalse();
		(await this.GetMediaItemAsync(1)).FilePath.ShouldBe(oldPath);
		this._notifications.Select(x => x.Message).ShouldBe(["FileChangeMonitor_ApplyError_Message"]);
	}

	/// <summary>
	/// DB へ反映できなかったときは移動を失敗として数え、すべてのファイルを元の場所へ戻すことを検証します（#391）。
	/// </summary>
	[Fact]
	public async Task MoveAsync_WhenDatabaseUpdateFails_RestoresFilesAndCountsAsFailed() {
		var destination = Path.Combine(this._libraryDir, "dest");
		Directory.CreateDirectory(destination);
		var first = this.CreateFile("a.jpg");
		var second = this.CreateFile("b.jpg");
		await this.AddMediaItemAsync(1, first, MediaType.Image);
		await this.AddMediaItemAsync(2, second, MediaType.Image);
		await this.RejectPathUpdatesAsync();

		var result = await this._relocator.MoveAsync(
			[CreateModel(1, first, MediaType.Image), CreateModel(2, second, MediaType.Image)],
			destination);

		result.ShouldBe(new FileMoveResult(0, 0, 2));
		File.Exists(first).ShouldBeTrue();
		File.Exists(second).ShouldBeTrue();
		Directory.GetFiles(destination).ShouldBeEmpty();
		this._notifications.Select(x => x.Message).ShouldBe(["FileChangeMonitor_ApplyError_Message", "FileRelocator_MoveFailed_Message"]);
	}

	/// <summary>
	/// 登録の書き換えがすべて失敗するようにします。
	/// </summary>
	private async Task RejectPathUpdatesAsync() {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER RejectUpdates BEFORE UPDATE ON MediaItems BEGIN SELECT RAISE(ABORT, 'rejected'); END;");
	}

	private string CreateFile(string name) {
		var path = Path.Combine(this._libraryDir, name);
		File.WriteAllBytes(path, [1, 2, 3]);
		return path;
	}

	private async Task AddMediaItemAsync(long id, string path, MediaType type, int rate = 0) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		db.MediaItems.Add(new MediaItem { MediaItemId = id, MediaType = type, FilePath = path, DirectoryPath = Path.GetDirectoryName(path) ?? "", Description = "", IsUnderFolderGroup = false, Rate = rate });
		await db.SaveChangesAsync();
	}

	private async Task<MediaItem> GetMediaItemAsync(long id) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItems.SingleAsync(x => x.MediaItemId == id);
	}

	private static IMediaItemModel CreateModel(long id, string path, MediaType type) {
		var mock = new Mock<IMediaItemModel>();
		mock.SetupGet(x => x.Id).Returns(id);
		mock.SetupGet(x => x.FilePath).Returns(path);
		mock.SetupGet(x => x.MediaType).Returns(type);
		return mock.Object;
	}
}