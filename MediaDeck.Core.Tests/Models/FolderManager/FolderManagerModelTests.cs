using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.FolderManager;
using MediaDeck.Core.Models.NotificationDispatcher;
using MediaDeck.Core.Stores.Config;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.FolderManager;

public class FolderManagerModelTests {
	private static (FolderManagerModel model, Mock<IConfigStore> configStoreMock, FolderManagerConfigModel config) CreateSut() {
		var (model, configStoreMock, config, _) = CreateSutWithNotifications();
		return (model, configStoreMock, config);
	}

	private static (FolderManagerModel model, Mock<IConfigStore> configStoreMock, FolderManagerConfigModel config, List<AppNotification> notifications) CreateSutWithNotifications() {
		var config = new FolderManagerConfigModel();
		var configStoreMock = new Mock<IConfigStore>();
		var mediaItemTypeService = new Mock<IMediaItemTypeService>();
		mediaItemTypeService.Setup(x => x.CreateMediaItemOperators()).Returns([]);
		var fileRegistrar = new FileRegistrar(TestConfigModelFactory.Create(), new Mock<Microsoft.Extensions.Logging.ILogger<FileRegistrar>>().Object, mediaItemTypeService.Object);
		var dispatcher = new AppNotificationDispatcher();
		var notifications = new List<AppNotification>();
		dispatcher.Notify.Subscribe(n => notifications.Add(n));
		var model = new FolderManagerModel(fileRegistrar, config, configStoreMock.Object, dispatcher, new ArgumentEchoStringProvider());
		return (model, configStoreMock, config, notifications);
	}

	/// <summary>
	///     AddFolderでフォルダが追加され、Saveが呼ばれることを確認します。
	/// </summary>
	[Fact]
	public void AddFolder_AddsFolderAndSaves() {
		var (model, configStoreMock, config) = CreateSut();

		model.AddFolder("/test/path");

		config.Folders.Count.ShouldBe(1);
		config.Folders[0].FolderPath.ShouldBe("/test/path");
		configStoreMock.Verify(x => x.Save(), Times.Once);
	}

	/// <summary>
	///     RemoveFolderでフォルダが削除され、Saveが呼ばれることを確認します。
	/// </summary>
	[Fact]
	public void RemoveFolder_RemovesFolderAndSaves() {
		var (model, configStoreMock, config) = CreateSut();
		var folder = new FolderModel { FolderPath = "/test/path" };
		config.Folders.Add(folder);

		model.RemoveFolder(folder);

		config.Folders.Count.ShouldBe(0);
		configStoreMock.Verify(x => x.Save(), Times.Once);
	}

	/// <summary>
	///     Foldersプロパティがconfigのフォルダリストを参照していることを確認します。
	/// </summary>
	[Fact]
	public void Folders_ReferencesSameListAsConfig() {
		var (model, _, config) = CreateSut();
		model.Folders.ShouldBeSameAs(config.Folders);
	}

	/// <summary>
	///     同じフォルダー（末尾の区切り文字や大文字・小文字の違いを含む）は追加されず、警告が通知されることを確認します。
	/// </summary>
	[Fact]
	public void AddFolder_WhenAlreadyAdded_DoesNotAddAndNotifies() {
		var (model, configStoreMock, config, notifications) = CreateSutWithNotifications();
		var path = Path.Combine(Path.GetTempPath(), "MD_FolderManager_Dup");

		model.AddFolder(path).ShouldBeTrue();
		model.AddFolder(path + Path.DirectorySeparatorChar).ShouldBeFalse();
		if (OperatingSystem.IsWindows()) {
			model.AddFolder(path.ToUpperInvariant()).ShouldBeFalse();
		}

		config.Folders.Count.ShouldBe(1);
		configStoreMock.Verify(x => x.Save(), Times.Once);
		notifications.ShouldContain(x => x.Severity == NotificationSeverity.Warning);
	}

	/// <summary>
	///     入れ子のフォルダー（親と子）は追加できることを確認します。
	/// </summary>
	[Fact]
	public void AddFolder_NestedFolder_IsAllowed() {
		var (model, _, config) = CreateSut();
		var parent = Path.Combine(Path.GetTempPath(), "MD_FolderManager_Parent");

		model.AddFolder(parent).ShouldBeTrue();
		model.AddFolder(Path.Combine(parent, "Child")).ShouldBeTrue();

		config.Folders.Count.ShouldBe(2);
	}

	/// <summary>
	///     一部のフォルダーのスキャンに失敗しても残りのフォルダーをスキャンし、失敗したフォルダーをエラー通知することを確認します。
	/// </summary>
	[Fact]
	public async Task Scan_WhenOneFolderFails_ContinuesAndNotifies() {
		var (model, configStoreMock, config, notifications) = CreateSutWithNotifications();
		var missing = Path.Combine(Path.GetTempPath(), $"MD_Missing_{Guid.NewGuid():N}");
		var existing = Path.Combine(Path.GetTempPath(), $"MD_Existing_{Guid.NewGuid():N}");
		Directory.CreateDirectory(existing);
		try {
			var missingFolder = new FolderModel { FolderPath = missing };
			var existingFolder = new FolderModel { FolderPath = existing };
			config.Folders.Add(missingFolder);
			config.Folders.Add(existingFolder);
			existingFolder.TotalCount.Value = -1;

			await model.Scan();

			// 2 件目のフォルダーもスキャンされている（空フォルダーなので件数は 0 になる）
			existingFolder.TotalCount.Value.ShouldBe(0);
			missingFolder.IsScanning.Value.ShouldBeFalse();
			configStoreMock.Verify(x => x.Save(), Times.Once);
			var error = notifications.ShouldHaveSingleItem();
			error.Severity.ShouldBe(NotificationSeverity.Error);
			error.Message.ShouldContain(missing);
		} finally {
			TestFiles.DeleteDirectory(existing);
		}
	}

	/// <summary>
	///     単一フォルダーのスキャンが失敗しても例外にならず、エラー通知されることを確認します。
	/// </summary>
	[Fact]
	public async Task ScanFolder_WhenFails_NotifiesWithoutThrowing() {
		var (model, _, _, notifications) = CreateSutWithNotifications();
		var missing = Path.Combine(Path.GetTempPath(), $"MD_Missing_{Guid.NewGuid():N}");

		await Should.NotThrowAsync(() => model.ScanFolder(new FolderModel { FolderPath = missing }));

		notifications.ShouldHaveSingleItem().Severity.ShouldBe(NotificationSeverity.Error);
	}

	/// <summary>
	///     FolderModel.ScanOnStartupの既定値がfalseであることを確認します。
	/// </summary>
	[Fact]
	public void FolderModel_ScanOnStartup_DefaultsToFalse() {
		var folder = new FolderModel();

		folder.ScanOnStartup.ShouldBeFalse();
	}

	/// <summary>
	///     SetScanOnStartupで対象フォルダーのみ値が更新されて保存され、同じ値を再設定しても保存されないことを確認します。
	/// </summary>
	[Fact]
	public void SetScanOnStartup_UpdatesTargetFolderAndSavesOnlyWhenChanged() {
		var (model, configStoreMock, config) = CreateSut();
		var folder1 = new FolderModel { FolderPath = Path.Combine(Path.GetTempPath(), "MD_Folder1") };
		var folder2 = new FolderModel { FolderPath = Path.Combine(Path.GetTempPath(), "MD_Folder2") };
		config.Folders.Add(folder1);
		config.Folders.Add(folder2);

		model.SetScanOnStartup(folder1, true);

		folder1.ScanOnStartup.ShouldBeTrue();
		folder2.ScanOnStartup.ShouldBeFalse();
		configStoreMock.Verify(x => x.Save(), Times.Once);

		model.SetScanOnStartup(folder1, true);

		configStoreMock.Verify(x => x.Save(), Times.Once);
	}

	/// <summary>
	///     ScanStartupFoldersAsyncで、ScanOnStartupがオンのフォルダーのみがスキャンされ、オフのフォルダーはスキップされることを確認します。
	/// </summary>
	[Fact]
	public async Task ScanStartupFoldersAsync_ScansOnlyEnabledFolders() {
		var (model, configStoreMock, config) = CreateSut();
		var enabledPath = Path.Combine(Path.GetTempPath(), $"MD_StartupEnabled_{Guid.NewGuid():N}");
		var disabledPath = Path.Combine(Path.GetTempPath(), $"MD_StartupDisabled_{Guid.NewGuid():N}");
		Directory.CreateDirectory(enabledPath);
		Directory.CreateDirectory(disabledPath);
		try {
			var enabledFolder = new FolderModel { FolderPath = enabledPath, ScanOnStartup = true };
			var disabledFolder = new FolderModel { FolderPath = disabledPath, ScanOnStartup = false };
			enabledFolder.TotalCount.Value = -1;
			disabledFolder.TotalCount.Value = -1;
			config.Folders.Add(enabledFolder);
			config.Folders.Add(disabledFolder);

			var scanned = await model.ScanStartupFoldersAsync();

			scanned.ShouldBeTrue();
			enabledFolder.TotalCount.Value.ShouldBe(0);
			disabledFolder.TotalCount.Value.ShouldBe(-1);
			configStoreMock.Verify(x => x.Save(), Times.Once);
		} finally {
			TestFiles.DeleteDirectory(enabledPath);
			TestFiles.DeleteDirectory(disabledPath);
		}
	}

	/// <summary>
	///     全フォルダーでScanOnStartupがオフのとき（欠損パスを含んでいても）、falseを返しスキャン・保存・通知を行わないことを確認します。
	/// </summary>
	[Fact]
	public async Task ScanStartupFoldersAsync_WhenAllDisabled_ReturnsFalseWithoutScanningOrNotifying() {
		var (model, configStoreMock, config, notifications) = CreateSutWithNotifications();
		var existing = Path.Combine(Path.GetTempPath(), $"MD_AllDisabled_{Guid.NewGuid():N}");
		var missing = Path.Combine(Path.GetTempPath(), $"MD_AllDisabledMissing_{Guid.NewGuid():N}");
		Directory.CreateDirectory(existing);
		try {
			var existingFolder = new FolderModel { FolderPath = existing, ScanOnStartup = false };
			var missingFolder = new FolderModel { FolderPath = missing, ScanOnStartup = false };
			existingFolder.TotalCount.Value = -1;
			config.Folders.Add(existingFolder);
			config.Folders.Add(missingFolder);

			var scanned = await model.ScanStartupFoldersAsync();

			scanned.ShouldBeFalse();
			existingFolder.TotalCount.Value.ShouldBe(-1);
			configStoreMock.Verify(x => x.Save(), Times.Never);
			notifications.ShouldBeEmpty();
		} finally {
			TestFiles.DeleteDirectory(existing);
		}
	}

	/// <summary>
	///     登録フォルダーが0件のとき、ScanStartupFoldersAsyncはfalseを返し保存しないことを確認します。
	/// </summary>
	[Fact]
	public async Task ScanStartupFoldersAsync_WhenNoFolders_ReturnsFalse() {
		var (model, configStoreMock, _) = CreateSut();

		var scanned = await model.ScanStartupFoldersAsync();

		scanned.ShouldBeFalse();
		configStoreMock.Verify(x => x.Save(), Times.Never);
	}

	/// <summary>
	///     ScanOnStartupがオンの複数フォルダーのうち1件が失敗しても残りのオンのフォルダーをスキャンし、失敗分のみエラー通知することを確認します。
	/// </summary>
	[Fact]
	public async Task ScanStartupFoldersAsync_WhenOneEnabledFolderFails_ContinuesAndNotifies() {
		var (model, configStoreMock, config, notifications) = CreateSutWithNotifications();
		var missingEnabled = Path.Combine(Path.GetTempPath(), $"MD_MissingEnabled_{Guid.NewGuid():N}");
		var missingDisabled = Path.Combine(Path.GetTempPath(), $"MD_MissingDisabled_{Guid.NewGuid():N}");
		var existingEnabled = Path.Combine(Path.GetTempPath(), $"MD_ExistingEnabled_{Guid.NewGuid():N}");
		Directory.CreateDirectory(existingEnabled);
		try {
			var missingEnabledFolder = new FolderModel { FolderPath = missingEnabled, ScanOnStartup = true };
			var missingDisabledFolder = new FolderModel { FolderPath = missingDisabled, ScanOnStartup = false };
			var existingEnabledFolder = new FolderModel { FolderPath = existingEnabled, ScanOnStartup = true };
			existingEnabledFolder.TotalCount.Value = -1;
			config.Folders.Add(missingEnabledFolder);
			config.Folders.Add(missingDisabledFolder);
			config.Folders.Add(existingEnabledFolder);

			var scanned = await model.ScanStartupFoldersAsync();

			scanned.ShouldBeTrue();
			existingEnabledFolder.TotalCount.Value.ShouldBe(0);
			missingEnabledFolder.IsScanning.Value.ShouldBeFalse();
			configStoreMock.Verify(x => x.Save(), Times.Once);
			var error = notifications.ShouldHaveSingleItem();
			error.Severity.ShouldBe(NotificationSeverity.Error);
			error.Message.ShouldContain(missingEnabled);
			error.Message.ShouldNotContain(missingDisabled);
		} finally {
			TestFiles.DeleteDirectory(existingEnabled);
		}
	}

	/// <summary>
	///     キーと引数をそのまま連結して返す文字列プロバイダー（通知に引数が含まれることを検証するため）。
	/// </summary>
	private sealed class ArgumentEchoStringProvider : IStringProvider {
		public string GetString(string key) {
			return key;
		}

		public string GetString(string key, params object?[] args) {
			return $"{key}: {string.Join(", ", args)}";
		}

		public string GetPluralString(string baseKey, long count, params object?[] args) {
			var effectiveArgs = args is { Length: > 0 } ? args : [count];
			return $"{baseKey}: {string.Join(", ", effectiveArgs)}";
		}
	}

	/// <summary>
	///     サブフォルダーの設定の既定値が「含める・除外なし」であり、変更すると保存されることを確認します。
	/// </summary>
	[Fact]
	public void SetIncludeSubfolders_ChangesValueAndSaves() {
		var (model, configStoreMock, _) = CreateSut();
		var folder = new FolderModel { FolderPath = "/test/path" };
		folder.IncludeSubfolders.ShouldBeTrue();
		folder.ExcludedFolders.ShouldBeEmpty();

		model.SetIncludeSubfolders(folder, true);
		configStoreMock.Verify(x => x.Save(), Times.Never);

		model.SetIncludeSubfolders(folder, false);
		folder.IncludeSubfolders.ShouldBeFalse();
		configStoreMock.Verify(x => x.Save(), Times.Once);
	}

	/// <summary>
	///     登録フォルダーの中のサブフォルダーだけを除外に追加でき、除外済みのフォルダーとその中は追加されないことを確認します。
	/// </summary>
	[Fact]
	public void AddExcludedFolder_AcceptsOnlyNewSubfolders() {
		var (model, configStoreMock, _) = CreateSut();
		var root = Path.Combine(Path.GetTempPath(), "MD_Root");
		var sub = Path.Combine(root, "Sub");
		var folder = new FolderModel { FolderPath = root };

		model.AddExcludedFolder(folder, root).ShouldBe(AddExcludedFolderResult.NotSubfolder);
		model.AddExcludedFolder(folder, root + "2").ShouldBe(AddExcludedFolderResult.NotSubfolder);
		configStoreMock.Verify(x => x.Save(), Times.Never);

		model.AddExcludedFolder(folder, sub + Path.DirectorySeparatorChar).ShouldBe(AddExcludedFolderResult.Added);
		model.AddExcludedFolder(folder, sub).ShouldBe(AddExcludedFolderResult.AlreadyExcluded);
		model.AddExcludedFolder(folder, Path.Combine(sub, "Deep")).ShouldBe(AddExcludedFolderResult.AlreadyExcluded);
		folder.ExcludedFolders.ShouldBe([sub]);
		configStoreMock.Verify(x => x.Save(), Times.Once);

		model.RemoveExcludedFolder(folder, sub);
		folder.ExcludedFolders.ShouldBeEmpty();
		configStoreMock.Verify(x => x.Save(), Times.Exactly(2));
	}
}