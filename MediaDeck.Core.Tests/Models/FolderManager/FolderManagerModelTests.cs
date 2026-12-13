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
			Directory.Delete(existing, true);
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
	///     キーと引数をそのまま連結して返す文字列プロバイダー（通知に引数が含まれることを検証するため）。
	/// </summary>
	private sealed class ArgumentEchoStringProvider : IStringProvider {
		public string GetString(string key) {
			return key;
		}

		public string GetString(string key, params object?[] args) {
			return $"{key}: {string.Join(", ", args)}";
		}
	}
}