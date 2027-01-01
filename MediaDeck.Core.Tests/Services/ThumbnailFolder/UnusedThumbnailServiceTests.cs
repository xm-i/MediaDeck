using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.ThumbnailFolder;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.ThumbnailFolder;

/// <summary>
/// <see cref="UnusedThumbnailService"/> のテストクラス。
/// </summary>
public sealed class UnusedThumbnailServiceTests : IDisposable {
	/// <summary>
	/// 登録から使われているサムネイルの、データベースに保存される名前。
	/// </summary>
	private const string UsedName = @"ab\00000000000000000000000000001a.jpg";

	private const string UsedPath = "ab/00000000000000000000000000001a.jpg";
	private const string UnusedPath = "ab/00000000000000000000000000002b.jpg";

	private readonly string _root = Directory.CreateTempSubdirectory("UnusedThumbnailServiceTests_").FullName;
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly PathConfigModel _pathConfig = new();
	private readonly StubAppPathProvider _pathProvider = new();

	/// <summary>
	/// <see cref="UnusedThumbnailServiceTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public UnusedThumbnailServiceTests() {
		this._pathConfig.ThumbnailFolderPath.Value = this._root;
	}

	/// <inheritdoc />
	public void Dispose() {
		this._dbFactory.Dispose();
		TestFiles.DeleteDirectory(this._root);
		this._pathProvider.Cleanup();
	}

	/// <summary>
	/// 使われていないもの、前のサイズのもの、書きかけの一時ファイルだけを見つけ、使用中のものは大小とも残すことを検証します。
	/// </summary>
	[Fact]
	public async Task Find_ReturnsOnlyUnusedThumbnails() {
		await this.SeedUsedThumbnailAsync();
		string[] unused = [
			$"300/{UnusedPath}",
			$"200/{UsedPath}",
			$"large/1920/{UnusedPath}",
			$"large/1280/{UsedPath}",
			$"300/{UsedPath}.0123456789abcdef0123456789abcdef.tmp",
			"300/ab/00000000000000000000000000003c-alpha.webp"
		];
		foreach (var path in unused) {
			this.AddFile(path);
		}
		using var sut = this.CreateSut();

		var result = await sut.FindAsync();

		result.Select(x => x.RelativePath).ShouldBe(unused, ignoreOrder: true);
		result.ShouldAllBe(x => x.FileSize == 3);
	}

	/// <summary>
	/// アプリが付ける名前や場所ではないファイルは、対象にしないことを検証します。
	/// </summary>
	/// <param name="path">サムネイルのフォルダからの相対パス。</param>
	[Theory]
	[InlineData("memo.txt")]
	[InlineData("300/ab/photo.jpg")]
	[InlineData("300/ab/00000000000000000000000000002b.png")]
	[InlineData("300/00000000000000000000000000002b.jpg")]
	[InlineData("photos/ab/00000000000000000000000000002b.jpg")]
	[InlineData("backup/300/ab/00000000000000000000000000002b.jpg")]
	public async Task Find_IgnoresOtherFiles(string path) {
		this.AddFile(path);
		using var sut = this.CreateSut();

		(await sut.FindAsync()).ShouldBeEmpty();
	}

	/// <summary>
	/// アプリの起動後に作られたファイルは、登録の途中かもしれないため対象にしないことを検証します。
	/// </summary>
	[Fact]
	public async Task Find_IgnoresFilesCreatedAfterAppStart() {
		this.AddFile($"300/{UnusedPath}");
		using var sut = this.CreateSut(DateTime.UtcNow.AddMinutes(-1));

		(await sut.FindAsync()).ShouldBeEmpty();
	}

	/// <summary>
	/// サムネイルのフォルダがまだ無い場合は、例外にせず、見つからなかったものとすることを検証します。
	/// </summary>
	[Fact]
	public async Task Find_WithoutFolder_ReturnsEmpty() {
		this._pathConfig.ThumbnailFolderPath.Value = Path.Combine(this._root, "missing");
		using var sut = this.CreateSut();

		(await sut.FindAsync()).ShouldBeEmpty();
	}

	/// <summary>
	/// 見つけたファイルだけを削除し、使用中のものと、削除までに使われるようになったものは残すことを検証します。
	/// </summary>
	[Fact]
	public async Task Delete_RemovesOnlyThumbnailsStillUnused() {
		await this.SeedUsedThumbnailAsync();
		var unused = this.AddFile($"300/{UnusedPath}");
		var usedLater = this.AddFile("300/ab/00000000000000000000000000003c.jpg");
		using var sut = this.CreateSut();
		var found = await sut.FindAsync();
		found.Count.ShouldBe(2);
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(2, configure: x => {
			x.ThumbnailFileName = @"ab\00000000000000000000000000003c.jpg";
			x.ThumbnailSize = 300;
		}));

		(await sut.DeleteAsync(found)).ShouldBeTrue();

		File.Exists(unused).ShouldBeFalse();
		File.Exists(usedLater).ShouldBeTrue();
		File.Exists(this.GetFullPath($"300/{UsedPath}")).ShouldBeTrue();
		File.Exists(this.GetFullPath($"large/1920/{UsedPath}")).ShouldBeTrue();
	}

	/// <summary>
	/// サムネイルに指定された元の画像は、使われていないものだけを見つけて削除し、使用中のものとほかのファイルは残すことを検証します。
	/// サムネイルのフォルダがない場合も、元の画像は調べます。
	/// </summary>
	[Fact]
	public async Task FindAndDelete_HandlesSourceImages() {
		this._pathConfig.ThumbnailFolderPath.Value = Path.Combine(this._root, "missing");
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1, configure: x => x.ThumbnailSourceFileName = @"ab\00000000000000000000000000001a.png"));
		var used = AddSource("ab/00000000000000000000000000001a.png");
		var unused = AddSource("ab/00000000000000000000000000002b.jpeg");
		var temporary = AddSource("ab/00000000000000000000000000003c.png.0123456789abcdef0123456789abcdef.tmp");
		var other = AddSource("ab/photo.png");
		using var sut = this.CreateSut();

		var found = await sut.FindAsync();

		found.Count.ShouldBe(2);
		(await sut.DeleteAsync(found)).ShouldBeTrue();
		new[] { used, unused, temporary, other }.Select(File.Exists).ShouldBe([true, false, false, true]);

		string AddSource(string relativePath) {
			var path = Path.Combine([this._pathProvider.BaseDirectory, "thumbnail-sources", .. relativePath.Split('/')]);
			Directory.CreateDirectory(Path.GetDirectoryName(path)!);
			File.WriteAllBytes(path, [1, 2, 3]);
			return path;
		}
	}

	/// <summary>
	/// 見つけたあとに同じ名前で作り直されたファイルは、削除しないことを検証します。
	/// </summary>
	[Fact]
	public async Task Delete_KeepsFilesRewrittenAfterFind() {
		var file = this.AddFile($"300/{UnusedPath}");
		using var sut = this.CreateSut();
		var found = await sut.FindAsync();
		found.Count.ShouldBe(1);
		File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddDays(1));

		(await sut.DeleteAsync(found)).ShouldBeTrue();

		File.Exists(file).ShouldBeTrue();
	}

	/// <summary>
	/// データベースを読めない場合は、何も削除せずに失敗とすることを検証します。
	/// </summary>
	[Fact]
	public async Task Delete_WhenDatabaseIsUnreadable_DeletesNothing() {
		var file = this.AddFile($"300/{UnusedPath}");
		using var sut = this.CreateSut();
		var found = await sut.FindAsync();
		// 接続がすべて閉じると、インメモリのデータベースは表ごと無くなる
		this._dbFactory.Dispose();

		await Should.ThrowAsync<Exception>(() => sut.DeleteAsync(found));

		File.Exists(file).ShouldBeTrue();
	}

	/// <summary>
	/// 大小のサムネイルを使っている登録と、そのファイルを用意します。
	/// </summary>
	/// <returns>完了を表すタスク。</returns>
	private async Task SeedUsedThumbnailAsync() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1, configure: x => {
			x.ThumbnailFileName = UsedName;
			x.ThumbnailSize = 300;
			x.LargeThumbnailSize = 1920;
		}));
		this.AddFile($"300/{UsedPath}");
		this.AddFile($"large/1920/{UsedPath}");
	}

	/// <summary>
	/// サムネイルのフォルダに 3 バイトのファイルを作ります。
	/// </summary>
	/// <param name="relativePath">相対パス。</param>
	/// <returns>作ったファイルのパス。</returns>
	private string AddFile(string relativePath) {
		var path = this.GetFullPath(relativePath);
		Directory.CreateDirectory(Path.GetDirectoryName(path)!);
		File.WriteAllBytes(path, [1, 2, 3]);
		return path;
	}

	/// <summary>
	/// 相対パスをフルパスにします。
	/// </summary>
	/// <param name="relativePath">相対パス。</param>
	/// <returns>フルパス。</returns>
	private string GetFullPath(string relativePath) {
		return Path.Combine([this._root, .. relativePath.Split('/')]);
	}

	/// <summary>
	/// テスト対象を作ります。
	/// </summary>
	/// <param name="appStartedAtUtc">アプリの起動日時。省略した場合は、テストで作るファイルがすべて起動より前になる日時。</param>
	/// <returns>テスト対象。</returns>
	private UnusedThumbnailService CreateSut(DateTime? appStartedAtUtc = null) {
		return new(this._dbFactory, this._pathConfig, this._pathProvider, NullLogger<UnusedThumbnailService>.Instance, appStartedAtUtc ?? DateTime.UtcNow.AddHours(1));
	}
}