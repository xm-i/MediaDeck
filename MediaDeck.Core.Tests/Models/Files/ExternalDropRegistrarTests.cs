using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.FolderManager;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Stores.Config;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="ExternalDropRegistrar"/> がアプリの外から落とされたファイル・フォルダを正しく振り分け、登録することを検証するテスト。
/// </summary>
public sealed class ExternalDropRegistrarTests : IDisposable {
	private readonly string _root;

	/// <summary>
	/// テスト用の一時フォルダを作成します。
	/// </summary>
	public ExternalDropRegistrarTests() {
		this._root = Path.Combine(Path.GetTempPath(), $"MediaDeck_ExternalDropTests_{Guid.NewGuid():N}");
		Directory.CreateDirectory(this._root);
	}

	/// <summary>
	/// テスト用の一時フォルダを削除します。
	/// </summary>
	public void Dispose() {
		if (Directory.Exists(this._root)) {
			TestFiles.DeleteDirectory(this._root);
		}
	}

	/// <summary>
	/// 登録済みフォルダの中のファイル・フォルダ（登録済みフォルダそのものを含む）はそのまま登録の対象になり、
	/// 外のファイルは親フォルダ、外のフォルダはそのフォルダが追加の対象になること。重複と、追加するフォルダの中のフォルダはまとめること。
	/// </summary>
	[Fact]
	public void CreatePlan_SplitsInsideAndFoldersToAdd() {
		var library = Path.Combine(this._root, "Library");
		var outside = Path.Combine(this._root, "Outside");
		var directories = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
			library,
			Path.Combine(library, "Sub"),
			outside,
			Path.Combine(outside, "Nested"),
		};

		var plan = ExternalDropRegistrar.CreatePlan(
			[
				Path.Combine(library, "a.jpg"),
				Path.Combine(library, "Sub"),
				library + Path.DirectorySeparatorChar,
				Path.Combine(this._root, "LibraryOther", "b.jpg"),
				Path.Combine(outside, "Nested"),
				outside,
				Path.Combine(outside, "c.jpg"),
				Path.Combine(this._root, "Loose", "d.jpg"),
				Path.Combine(this._root, "Loose", "e.jpg"),
			],
			[library],
			directories.Contains);

		plan.InsideRegisteredFolders.ShouldBe([Path.Combine(library, "a.jpg"), Path.Combine(library, "Sub"), library]);
		plan.FoldersToAdd.ShouldBe([Path.Combine(this._root, "LibraryOther"), outside, Path.Combine(this._root, "Loose")]);
	}

	/// <summary>
	/// 登録済みフォルダの中のファイルとフォルダを渡すと、対象のファイル（フォルダは配下すべて）だけを重複なく登録キューへ入れること。
	/// </summary>
	[Fact]
	public async Task RegisterAsync_EnqueuesTargetFilesOnly() {
		var sub = Path.Combine(this._root, "Sub");
		Directory.CreateDirectory(Path.Combine(sub, "Deep"));
		var top = Path.Combine(this._root, "top.jpg");
		await File.WriteAllTextAsync(top, string.Empty);
		await File.WriteAllTextAsync(Path.Combine(this._root, "note.txt"), string.Empty);
		await File.WriteAllTextAsync(Path.Combine(sub, "a.jpg"), string.Empty);
		await File.WriteAllTextAsync(Path.Combine(sub, "Deep", "b.JPG"), string.Empty);

		var (sut, registrar) = CreateSut();

		var count = await sut.RegisterAsync([top, Path.Combine(this._root, "note.txt"), sub, Path.Combine(sub, "a.jpg"), Path.Combine(this._root, "missing.jpg")]);

		count.ShouldBe(3);
		registrar.Worker.TargetCount.Value.ShouldBe(3);
	}

	/// <summary>
	/// 追加の対象のフォルダは登録フォルダに追加され、登録済みのフォルダは重複して追加されないこと。
	/// </summary>
	[Fact]
	public async Task AddFoldersAndScanAsync_AddsNewFoldersOnly() {
		var existing = Path.Combine(this._root, "Existing");
		var added = Path.Combine(this._root, "Added");
		Directory.CreateDirectory(existing);
		Directory.CreateDirectory(added);
		var (sut, _, config) = CreateSutWithConfig();
		config.Folders.Add(new FolderModel { FolderPath = existing });

		await sut.AddFoldersAndScanAsync([existing, added]);

		config.Folders.Select(x => x.FolderPath).ShouldBe([existing, added]);
	}

	private static (ExternalDropRegistrar Sut, FileRegistrar Registrar) CreateSut() {
		var (sut, registrar, _) = CreateSutWithConfig();
		return (sut, registrar);
	}

	private static (ExternalDropRegistrar Sut, FileRegistrar Registrar, FolderManagerConfigModel Config) CreateSutWithConfig() {
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		mediaItemTypeService.Setup(x => x.IsTargetPath(It.IsAny<string>()))
			.Returns((string path) => string.Equals(Path.GetExtension(path), ".jpg", StringComparison.OrdinalIgnoreCase));
		var registrar = new FileRegistrar(TestConfigModelFactory.Create(), new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>().Object, mediaItemTypeService.Object);
		var config = new FolderManagerConfigModel();
		var folderManager = new FolderManagerModel(registrar, config, new Mock<IConfigStore>().Object, new AppNotificationDispatcher(), new Mock<IStringProvider>().Object);
		return (new ExternalDropRegistrar(folderManager, registrar, mediaItemTypeService.Object), registrar, config);
	}

	/// <summary>
	/// 登録済みフォルダを落としたときは除外したサブフォルダを飛ばし、除外したフォルダそのものを落としたときは登録すること。
	/// </summary>
	[Fact]
	public async Task RegisterAsync_SkipsExcludedFolderUnlessDroppedDirectly() {
		var skip = Path.Combine(this._root, "Skip");
		Directory.CreateDirectory(skip);
		await File.WriteAllTextAsync(Path.Combine(this._root, "top.jpg"), string.Empty);
		await File.WriteAllTextAsync(Path.Combine(skip, "a.jpg"), string.Empty);
		await File.WriteAllTextAsync(Path.Combine(skip, "b.jpg"), string.Empty);
		var (sut, _, config) = CreateSutWithConfig();
		var folder = new FolderModel { FolderPath = this._root };
		folder.ExcludedFolders.Add(skip);
		config.Folders.Add(folder);

		(await sut.RegisterAsync([this._root])).ShouldBe(1);
		(await sut.RegisterAsync([skip])).ShouldBe(2);
	}
}