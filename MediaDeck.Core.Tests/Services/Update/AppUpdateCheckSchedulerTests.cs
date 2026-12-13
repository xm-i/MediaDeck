using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Core.Services.Update;
using MediaDeck.Core.Stores.Config;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Update;

/// <summary>
/// <see cref="AppUpdateCheckScheduler"/> の単体テストクラス
/// </summary>
public class AppUpdateCheckSchedulerTests {
	/// <summary>
	/// 新しいバージョンが見つかったときに一度だけ通知し、同じバージョンでは繰り返し通知しないことを確認します。
	/// </summary>
	[Fact]
	public async Task CheckOnceAsync_WhenUpdateAvailable_NotifiesOncePerVersion() {
		// Arrange
		var sut = CreateSut();
		using var scheduler = sut.Scheduler;
		sut.UpdateMock.Setup(x => x.CheckForUpdatesAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, CreateUpdateInfo("1.2.0")));

		// Act
		await scheduler.CheckOnceAsync(CancellationToken.None);
		await scheduler.CheckOnceAsync(CancellationToken.None);

		// Assert
		sut.Notifications.Count.ShouldBe(1);
		sut.Notifications[0].Message.ShouldBe("UpdateAvailableNotification_MessageFormat");

		// Act: さらに新しいバージョンが出た場合は通知する
		sut.UpdateMock.Setup(x => x.CheckForUpdatesAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, CreateUpdateInfo("1.3.0")));
		await scheduler.CheckOnceAsync(CancellationToken.None);

		// Assert
		sut.Notifications.Count.ShouldBe(2);
	}

	/// <summary>
	/// スキップしたバージョンは通知しないことを確認します。
	/// </summary>
	[Fact]
	public async Task CheckOnceAsync_WhenVersionIsSkipped_DoesNotNotify() {
		// Arrange
		var sut = CreateSut();
		using var scheduler = sut.Scheduler;
		sut.Config.EnvironmentConfig.SkippedUpdateVersion.Value = "1.2.0";
		sut.UpdateMock.Setup(x => x.CheckForUpdatesAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(new UpdateCheckResult(UpdateCheckStatus.UpdateAvailable, CreateUpdateInfo("1.2.0")));

		// Act
		await scheduler.CheckOnceAsync(CancellationToken.None);

		// Assert
		sut.Notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// 最新の場合や確認に失敗した場合は通知しないことを確認します。
	/// </summary>
	/// <param name="status">確認結果のステータス</param>
	[Theory]
	[InlineData(UpdateCheckStatus.UpToDate)]
	[InlineData(UpdateCheckStatus.Failed)]
	[InlineData(UpdateCheckStatus.NotSupported)]
	public async Task CheckOnceAsync_WhenNoUpdate_DoesNotNotify(UpdateCheckStatus status) {
		// Arrange
		var sut = CreateSut();
		using var scheduler = sut.Scheduler;
		sut.UpdateMock.Setup(x => x.CheckForUpdatesAsync(It.IsAny<CancellationToken>()))
			.ReturnsAsync(new UpdateCheckResult(status));

		// Act
		await scheduler.CheckOnceAsync(CancellationToken.None);

		// Assert
		sut.Notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// 自動確認が設定で無効な場合は確認しないことを確認します。
	/// </summary>
	[Fact]
	public async Task CheckOnceAsync_WhenDisabled_DoesNotCheck() {
		// Arrange
		var sut = CreateSut();
		using var scheduler = sut.Scheduler;
		sut.Config.EnvironmentConfig.CheckForUpdatesOnStartup.Value = false;

		// Act
		await scheduler.CheckOnceAsync(CancellationToken.None);

		// Assert
		sut.UpdateMock.Verify(x => x.CheckForUpdatesAsync(It.IsAny<CancellationToken>()), Times.Never);
		sut.Notifications.ShouldBeEmpty();
	}

	/// <summary>
	/// テスト対象と依存オブジェクトを生成します。
	/// </summary>
	/// <returns>テスト対象と依存オブジェクト</returns>
	private static SchedulerSut CreateSut() {
		var config = TestConfigModelFactory.Create();
		var configStoreMock = new Mock<IConfigStore>();
		configStoreMock.SetupGet(x => x.Config).Returns(config);
		var notifications = new List<AppNotification>();
		var notificationMock = new Mock<IAppNotificationService>();
		notificationMock.Setup(x => x.Notify(It.IsAny<AppNotification>())).Callback<AppNotification>(notifications.Add);
		var updateMock = new Mock<IAppUpdateService>();
		var scheduler = new AppUpdateCheckScheduler(
			updateMock.Object,
			configStoreMock.Object,
			notificationMock.Object,
			new StubStringProvider(),
			NullLogger<AppUpdateCheckScheduler>.Instance);
		return new SchedulerSut(scheduler, updateMock, notifications, config);
	}

	/// <summary>
	/// テスト用の更新情報を生成します。
	/// </summary>
	/// <param name="versionText">バージョン文字列</param>
	/// <returns>更新情報</returns>
	private static AppUpdateInfo CreateUpdateInfo(string versionText) {
		return new AppUpdateInfo {
			TagName = $"v{versionText}",
			VersionText = versionText,
			CurrentVersionText = "1.1.1",
			ReleaseName = $"Release v{versionText}",
			ReleaseNotes = string.Empty,
			HtmlUrl = "https://github.com/xm-i/MediaDeck/releases"
		};
	}

	/// <summary>
	/// テスト対象と依存オブジェクトの組
	/// </summary>
	/// <param name="Scheduler">テスト対象</param>
	/// <param name="UpdateMock">更新サービスのモック</param>
	/// <param name="Notifications">送られた通知の一覧</param>
	/// <param name="Config">設定</param>
	private sealed record SchedulerSut(
		AppUpdateCheckScheduler Scheduler,
		Mock<IAppUpdateService> UpdateMock,
		List<AppNotification> Notifications,
		ConfigModel Config);
}