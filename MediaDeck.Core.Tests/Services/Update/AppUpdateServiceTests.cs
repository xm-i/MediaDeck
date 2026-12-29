using System.Net;
using System.Text;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Services.Update;
using Microsoft.Extensions.Logging.Abstractions;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Services.Update;

/// <summary>
/// <see cref="AppUpdateService"/> の単体テストクラス
/// </summary>
public class AppUpdateServiceTests {
	private const string TestApiUrl = "https://example.test/repos/xm-i/MediaDeck/releases/latest";

	/// <summary>
	/// Unpackaged環境で新しいリリースが見つかった場合、<see cref="UpdateCheckStatus.UpdateAvailable"/> と更新情報を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WhenNewerReleaseExistsOnUnpackaged_ReturnsUpdateAvailable() {
		// Arrange
		// 英語以外では CHANGELOG も取得するため、実行環境の言語によらず英語に固定する
		using var cultureScope = new TestCultureScope("en-US");
		string? capturedUserAgent = null;
		string? capturedAccept = null;
		Uri? capturedUri = null;
		var publishedAt = new DateTimeOffset(2026, 11, 15, 10, 0, 0, TimeSpan.Zero);

		using var handler = new StubHttpMessageHandler((request, _) => {
			capturedUri = request.RequestUri;
			capturedUserAgent = request.Headers.UserAgent.ToString();
			capturedAccept = request.Headers.Accept.ToString();

			var json = """
				{
				  "tag_name": "v1.2.0",
				  "name": "Release v1.2.0",
				  "html_url": "https://github.com/xm-i/MediaDeck/releases/tag/v1.2.0",
				  "body": "### 新機能\n- アップデート通知を追加しました",
				  "published_at": "2026-11-15T10:00:00Z",
				  "draft": false,
				  "prerelease": false
				}
				""";
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
				Content = new StringContent(json, Encoding.UTF8, "application/json")
			});
		});

		var env = new StubAppEnvironmentService(true, new Version(1, 1, 0, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		capturedUri.ShouldBe(new Uri(TestApiUrl));
		capturedUserAgent.ShouldNotBeNullOrWhiteSpace();
		capturedUserAgent.ShouldContain("MediaDeck/1.1.0");
		capturedAccept.ShouldNotBeNull();
		capturedAccept.ShouldContain("application/vnd.github+json");

		result.Status.ShouldBe(UpdateCheckStatus.UpdateAvailable);
		result.UpdateInfo.ShouldNotBeNull();
		result.UpdateInfo.TagName.ShouldBe("v1.2.0");
		result.UpdateInfo.VersionText.ShouldBe("1.2.0");
		result.UpdateInfo.CurrentVersionText.ShouldBe("1.1.0");
		result.UpdateInfo.ReleaseName.ShouldBe("Release v1.2.0");
		result.UpdateInfo.ReleaseNotes.ShouldBe("### 新機能\n- アップデート通知を追加しました");
		result.UpdateInfo.HtmlUrl.ShouldBe("https://github.com/xm-i/MediaDeck/releases/tag/v1.2.0");
		result.UpdateInfo.PublishedAt.ShouldBe(publishedAt);

		service.AvailableUpdate.CurrentValue.ShouldBe(result.UpdateInfo);
		service.IsChecking.CurrentValue.ShouldBeFalse();
	}

	/// <summary>
	/// 4要素バージョン（1.1.0.0）と3要素タグ（v1.1.0）の比較で同一バージョンとして扱われることを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WhenSameVersionWithDifferentComponentCount_ReturnsUpToDate() {
		// Arrange
		using var handler = CreateJsonResponseHandler("""
			{
			  "tag_name": "v1.1.0",
			  "name": "Release v1.1.0",
			  "html_url": "https://github.com/xm-i/MediaDeck/releases/tag/v1.1.0",
			  "body": "",
			  "draft": false,
			  "prerelease": false
			}
			""");

		var env = new StubAppEnvironmentService(true, new Version(1, 1, 0, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		result.Status.ShouldBe(UpdateCheckStatus.UpToDate);
		result.UpdateInfo.ShouldBeNull();
		service.AvailableUpdate.CurrentValue.ShouldBeNull();
	}

	/// <summary>
	/// 現在バージョンより古いリリースしか存在しない場合、<see cref="UpdateCheckStatus.UpToDate"/> を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WhenOlderReleaseReturned_ReturnsUpToDate() {
		// Arrange
		using var handler = CreateJsonResponseHandler("""
			{
			  "tag_name": "v1.0.3",
			  "name": "Release v1.0.3",
			  "html_url": "https://github.com/xm-i/MediaDeck/releases/tag/v1.0.3",
			  "body": "old",
			  "draft": false,
			  "prerelease": false
			}
			""");

		var env = new StubAppEnvironmentService(true, new Version(1, 1, 0, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		result.Status.ShouldBe(UpdateCheckStatus.UpToDate);
		service.AvailableUpdate.CurrentValue.ShouldBeNull();
	}

	/// <summary>
	/// Packaged環境（Microsoft Store配布版）では通信せず <see cref="UpdateCheckStatus.NotSupported"/> を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WhenPackaged_DoesNotSendRequestAndReturnsNotSupported() {
		// Arrange
		var called = false;
		using var handler = new StubHttpMessageHandler((_, _) => {
			called = true;
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
		});

		var env = new StubAppEnvironmentService(false, new Version(1, 1, 0, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		called.ShouldBeFalse();
		result.Status.ShouldBe(UpdateCheckStatus.NotSupported);
		result.UpdateInfo.ShouldBeNull();
		service.AvailableUpdate.CurrentValue.ShouldBeNull();
	}

	/// <summary>
	/// draft や prerelease のリリースは更新として通知しないことを確認します。
	/// </summary>
	[Theory]
	[InlineData(true, false)]
	[InlineData(false, true)]
	public async Task CheckForUpdatesAsync_WhenDraftOrPrerelease_ReturnsFailed(bool draft, bool prerelease) {
		// Arrange
		var json = $$"""
			{
			  "tag_name": "v9.9.9",
			  "name": "Preview",
			  "html_url": "https://github.com/xm-i/MediaDeck/releases/tag/v9.9.9",
			  "body": "preview",
			  "draft": {{draft.ToString().ToLowerInvariant()}},
			  "prerelease": {{prerelease.ToString().ToLowerInvariant()}}
			}
			""";
		using var handler = CreateJsonResponseHandler(json);

		var env = new StubAppEnvironmentService(true, new Version(1, 1, 0, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		result.Status.ShouldBe(UpdateCheckStatus.Failed);
		service.AvailableUpdate.CurrentValue.ShouldBeNull();
	}

	/// <summary>
	/// 非HTTPSのURLや空のリリース名に対して安全なフォールバックが行われることを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WithUnsafeHtmlUrlAndEmptyName_UsesFallbacks() {
		// Arrange
		using var handler = CreateJsonResponseHandler("""
			{
			  "tag_name": "v1.2.0",
			  "name": "",
			  "html_url": "http://insecure.example.com/malicious",
			  "body": null,
			  "draft": false,
			  "prerelease": false
			}
			""");

		var env = new StubAppEnvironmentService(true, new Version(1, 1, 0, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		result.Status.ShouldBe(UpdateCheckStatus.UpdateAvailable);
		result.UpdateInfo.ShouldNotBeNull();
		result.UpdateInfo.ReleaseName.ShouldBe("v1.2.0");
		result.UpdateInfo.ReleaseNotes.ShouldBe(string.Empty);
		result.UpdateInfo.HtmlUrl.ShouldBe(AppUpdateService.FallbackReleasesPageUrl);
	}

	/// <summary>
	/// HTTPエラー、ネットワーク例外、不正なJSONの場合に <see cref="UpdateCheckStatus.Failed"/> を返しチェック中状態が解除されることを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WhenServerErrorOrExceptionOccurs_ReturnsFailedAndResetsIsChecking() {
		// Arrange: HTTP 500
		using var errorHandler = new StubHttpMessageHandler((_, _) => {
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError));
		});
		var env = new StubAppEnvironmentService(true, new Version(1, 1, 0, 0));
		using var errorService = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, errorHandler, TestApiUrl);

		// Act
		var errorResult = await errorService.CheckForUpdatesAsync();

		// Assert
		errorResult.Status.ShouldBe(UpdateCheckStatus.Failed);
		errorResult.FailureReason.ShouldBe(AppUpdateFailureReason.Unknown);
		errorService.IsChecking.CurrentValue.ShouldBeFalse();

		// Arrange: HttpRequestException
		using var throwingHandler = new StubHttpMessageHandler((_, _) => {
			throw new HttpRequestException("Network failure");
		});
		using var throwingService = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, throwingHandler, TestApiUrl);

		// Act
		var throwingResult = await throwingService.CheckForUpdatesAsync();

		// Assert
		throwingResult.Status.ShouldBe(UpdateCheckStatus.Failed);
		throwingResult.FailureReason.ShouldBe(AppUpdateFailureReason.Network);
		throwingService.IsChecking.CurrentValue.ShouldBeFalse();

		// Arrange: Invalid JSON
		using var invalidJsonHandler = CreateJsonResponseHandler("{ invalid json }");
		using var invalidJsonService = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, invalidJsonHandler, TestApiUrl);

		// Act
		var invalidJsonResult = await invalidJsonService.CheckForUpdatesAsync();

		// Assert
		invalidJsonResult.Status.ShouldBe(UpdateCheckStatus.Failed);
		invalidJsonService.IsChecking.CurrentValue.ShouldBeFalse();
	}

	/// <summary>
	/// キャンセル時に <see cref="OperationCanceledException"/> が伝播し、<see cref="AppUpdateService.IsChecking"/> が解除されることを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WhenCanceled_ThrowsOperationCanceledExceptionAndResetsIsChecking() {
		// Arrange
		using var cts = new CancellationTokenSource();
		using var handler = new StubHttpMessageHandler((_, ct) => {
			cts.Cancel();
			ct.ThrowIfCancellationRequested();
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
		});

		var env = new StubAppEnvironmentService(true, new Version(1, 1, 0, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl);

		// Act & Assert
		await Should.ThrowAsync<OperationCanceledException>(() => service.CheckForUpdatesAsync(cts.Token));
		service.IsChecking.CurrentValue.ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="AppUpdateService.TryParseVersion"/> が各種タグ形式を正しく解析・除外することを確認します。
	/// </summary>
	[Theory]
	[InlineData("v1.2.0", true, "1.2.0.0")]
	[InlineData("V1.2.3.4", true, "1.2.3.4")]
	[InlineData("1.2", true, "1.2.0.0")]
	[InlineData("v1.2.0+build5", true, "1.2.0.0")]
	[InlineData("v1.2.0-beta.1", false, null)]
	[InlineData("", false, null)]
	[InlineData(null, false, null)]
	[InlineData("invalid", false, null)]
	public void TryParseVersion_ParsesExpectedFormats(string? tagName, bool expectedSuccess, string? expectedNormalized) {
		// Act
		var success = AppUpdateService.TryParseVersion(tagName, out var version);

		// Assert
		success.ShouldBe(expectedSuccess);
		if (expectedSuccess) {
			version.ShouldNotBeNull();
			version.ToString().ShouldBe(expectedNormalized);
		} else {
			version.ShouldBeNull();
		}
	}

	/// <summary>
	/// Velopack自動更新環境でパッケージ更新があり、GitHub API補完も成功した場合に両方の情報が統合された更新情報が返されることを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WithAutoUpdateInstallerAndGitHubMetadata_ReturnsMergedUpdateInfo() {
		// Arrange
		var publishedAt = new DateTimeOffset(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);
		using var handler = CreateJsonResponseHandler("""
			{
			  "tag_name": "v1.3.0",
			  "name": "MediaDeck v1.3.0",
			  "html_url": "https://github.com/xm-i/MediaDeck/releases/tag/v1.3.0",
			  "body": "GitHub release notes",
			  "published_at": "2026-12-01T09:00:00Z",
			  "draft": false,
			  "prerelease": false
			}
			""");
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			checkResult: new UpdatePackageInfo {
				Version = new Version(1, 3, 0, 0),
				VersionText = "1.3.0",
				ReleaseNotes = "Velopack notes"
			});
		var env = new StubAppEnvironmentService(true, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		service.IsAutoUpdateSupported.ShouldBeTrue();
		result.Status.ShouldBe(UpdateCheckStatus.UpdateAvailable);
		result.UpdateInfo.ShouldNotBeNull();
		result.UpdateInfo.TagName.ShouldBe("v1.3.0");
		result.UpdateInfo.VersionText.ShouldBe("1.3.0");
		result.UpdateInfo.CurrentVersionText.ShouldBe("1.1.1");
		result.UpdateInfo.ReleaseName.ShouldBe("MediaDeck v1.3.0");
		result.UpdateInfo.ReleaseNotes.ShouldBe("Velopack notes");
		result.UpdateInfo.HtmlUrl.ShouldBe("https://github.com/xm-i/MediaDeck/releases/tag/v1.3.0");
		result.UpdateInfo.PublishedAt.ShouldBe(publishedAt);
	}

	/// <summary>
	/// Velopack自動更新環境でパッケージ更新がある場合、GitHub APIがエラーを返してもパッケージ情報へフォールバックして成功することを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WithAutoUpdateInstallerWhenGitHubApiFails_FallsBackToPackageInfo() {
		// Arrange
		using var handler = new StubHttpMessageHandler((_, _) => {
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
		});
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			checkResult: new UpdatePackageInfo {
				Version = new Version(1, 4, 0, 0),
				VersionText = "1.4.0",
				ReleaseNotes = "Embedded markdown notes"
			});
		var env = new StubAppEnvironmentService(true, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		result.Status.ShouldBe(UpdateCheckStatus.UpdateAvailable);
		result.UpdateInfo.ShouldNotBeNull();
		result.UpdateInfo.TagName.ShouldBe("v1.4.0");
		result.UpdateInfo.ReleaseName.ShouldBe("Release v1.4.0");
		result.UpdateInfo.ReleaseNotes.ShouldBe("Embedded markdown notes");
		result.UpdateInfo.HtmlUrl.ShouldBe("https://github.com/xm-i/MediaDeck/releases/tag/v1.4.0");
		result.UpdateInfo.PublishedAt.ShouldBeNull();
	}

	/// <summary>
	/// Velopack自動更新環境でパッケージ更新がない場合、GitHub APIを呼び出さずに <see cref="UpdateCheckStatus.UpToDate"/> を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WithAutoUpdateInstallerWhenNoUpdate_DoesNotCallGitHubApiAndReturnsUpToDate() {
		// Arrange
		var apiCalled = false;
		using var handler = new StubHttpMessageHandler((_, _) => {
			apiCalled = true;
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
		});
		var installer = new StubUpdatePackageInstaller(isAutoUpdateInstalled: true, checkResult: null);
		var env = new StubAppEnvironmentService(true, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		apiCalled.ShouldBeFalse();
		result.Status.ShouldBe(UpdateCheckStatus.UpToDate);
		service.AvailableUpdate.CurrentValue.ShouldBeNull();
	}

	/// <summary>
	/// <see cref="AppUpdateService.DownloadAndApplyUpdateAsync"/> が進捗と状態を正しく遷移させ、適用と再起動を1回実行することを確認します。
	/// </summary>
	[Fact]
	public async Task DownloadAndApplyUpdateAsync_WhenSucceeded_ReportsProgressAndAppliesUpdate() {
		// Arrange
		using var handler = CreateJsonResponseHandler("{}");
		var states = new List<AppUpdateInstallState>();
		var progresses = new List<int>();
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			downloadAction: (progress, _) => {
				progress?.Invoke(0);
				progress?.Invoke(50);
				progress?.Invoke(100);
				return Task.CompletedTask;
			});
		var env = new StubAppEnvironmentService(true, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);
		using var stateSub = service.InstallState.Subscribe(s => states.Add(s));
		using var progressSub = service.DownloadProgress.Subscribe(p => progresses.Add(p));

		// Act
		var result = await service.DownloadAndApplyUpdateAsync();

		// Assert
		result.Status.ShouldBe(UpdateInstallStatus.AppliedAndRestarting);
		installer.ApplyCallCount.ShouldBe(1);
		installer.AppliedUpdate.ShouldBeSameAs(installer.LastDownloadedUpdate);
		service.InstallState.CurrentValue.ShouldBe(AppUpdateInstallState.RestartPending);
		service.DownloadProgress.CurrentValue.ShouldBe(100);
		states.ShouldContain(AppUpdateInstallState.Downloading);
		states.ShouldContain(AppUpdateInstallState.Applying);
		progresses.ShouldContain(50);
		progresses.ShouldContain(100);

		// 再起動待ちの間は同じ更新を再びダウンロード・適用しない
		var secondResult = await service.DownloadAndApplyUpdateAsync();
		secondResult.Status.ShouldBe(UpdateInstallStatus.NotAvailable);
		installer.ApplyCallCount.ShouldBe(1);
	}

	/// <summary>
	/// ダウンロードが通信の時間切れで終わった場合は、中断ではなく、通信の失敗として知らせることを確認します。
	/// </summary>
	[Fact]
	public async Task DownloadAndApplyUpdateAsync_WhenRequestTimesOut_ReportsNetworkFailure() {
		using var handler = CreateJsonResponseHandler("{}");
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			downloadAction: (_, _) => throw new TaskCanceledException("timeout", new TimeoutException()));
		var env = new StubAppEnvironmentService(true, new Version(1, 1, 0, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		(await service.DownloadAndApplyUpdateAsync()).Status.ShouldBe(UpdateInstallStatus.Failed);

		service.InstallState.CurrentValue.ShouldBe(AppUpdateInstallState.Failed);
		service.FailureReason.CurrentValue.ShouldBe(AppUpdateFailureReason.Network);
	}

	/// <summary>
	/// ダウンロード中に <see cref="AppUpdateService.CancelInstall"/> を呼ぶと <see cref="UpdateInstallStatus.Canceled"/> を返し、状態と進捗が初期化されることを確認します。
	/// </summary>
	[Fact]
	public async Task DownloadAndApplyUpdateAsync_WhenCanceledViaCancelInstall_ResetsStateAndReturnsCanceled() {
		// Arrange
		using var handler = CreateJsonResponseHandler("{}");
		var downloadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			downloadAction: async (progress, ct) => {
				progress?.Invoke(35);
				downloadStarted.TrySetResult();
				await Task.Delay(Timeout.InfiniteTimeSpan, ct);
			});
		var env = new StubAppEnvironmentService(true, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		// Act
		var task = service.DownloadAndApplyUpdateAsync();
		await downloadStarted.Task.WaitAsync(TestTimeouts.Wait);
		service.CancelInstall();
		var result = await task.WaitAsync(TestTimeouts.Wait);

		// Assert
		result.Status.ShouldBe(UpdateInstallStatus.Canceled);
		installer.ApplyCallCount.ShouldBe(0);
		service.InstallState.CurrentValue.ShouldBe(AppUpdateInstallState.Idle);
		service.DownloadProgress.CurrentValue.ShouldBe(0);
	}

	/// <summary>
	/// ダウンロード中に更新確認を呼んでも、インストーラーへ確認し直さず現在の結果を返すことを確認します。
	/// 確認し直すと、ダウンロード中の更新と適用する更新が入れ替わるおそれがあるためです。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WhileDownloading_DoesNotRecheckInstaller() {
		// Arrange
		using var handler = CreateJsonResponseHandler("{}");
		var downloadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			checkResult: new UpdatePackageInfo { Version = new Version(1, 2, 0, 0), VersionText = "1.2.0" },
			downloadAction: async (_, ct) => {
				downloadStarted.TrySetResult();
				await Task.Delay(Timeout.InfiniteTimeSpan, ct);
			});
		var env = new StubAppEnvironmentService(true, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);
		await service.CheckForUpdatesAsync();
		var installTask = service.DownloadAndApplyUpdateAsync();
		await downloadStarted.Task.WaitAsync(TestTimeouts.Wait);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		installer.CheckCallCount.ShouldBe(1);
		result.Status.ShouldBe(UpdateCheckStatus.UpdateAvailable);
		result.UpdateInfo.ShouldBe(service.AvailableUpdate.CurrentValue);

		service.CancelInstall();
		(await installTask.WaitAsync(TestTimeouts.Wait)).Status.ShouldBe(UpdateInstallStatus.Canceled);
	}

	/// <summary>
	/// 更新の進行中にもう一度呼ぶと、失敗にはせず <see cref="UpdateInstallStatus.AlreadyInProgress"/> を返し、進行中の状態を保つことを確認します。
	/// </summary>
	[Fact]
	public async Task DownloadAndApplyUpdateAsync_WhileInstalling_ReturnsAlreadyInProgressWithoutFailing() {
		// Arrange
		using var handler = CreateJsonResponseHandler("{}");
		var downloadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			checkResult: new UpdatePackageInfo { Version = new Version(1, 2, 0, 0), VersionText = "1.2.0" },
			downloadAction: async (_, ct) => {
				downloadStarted.TrySetResult();
				await Task.Delay(Timeout.InfiniteTimeSpan, ct);
			});
		var env = new StubAppEnvironmentService(true, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);
		await service.CheckForUpdatesAsync();
		var installTask = service.DownloadAndApplyUpdateAsync();
		await downloadStarted.Task.WaitAsync(TestTimeouts.Wait);

		// Act
		var result = await service.DownloadAndApplyUpdateAsync();

		// Assert
		result.Status.ShouldBe(UpdateInstallStatus.AlreadyInProgress);
		service.InstallState.CurrentValue.ShouldBe(AppUpdateInstallState.Downloading);
		service.FailureReason.CurrentValue.ShouldBe(AppUpdateFailureReason.None);

		service.CancelInstall();
		(await installTask.WaitAsync(TestTimeouts.Wait)).Status.ShouldBe(UpdateInstallStatus.Canceled);
	}

	/// <summary>
	/// ダウンロード例外発生時に <see cref="UpdateInstallStatus.Failed"/> となり、その後再実行できることを確認します。
	/// </summary>
	[Fact]
	public async Task DownloadAndApplyUpdateAsync_WhenDownloadFails_SetsFailedStateAndAllowsRetry() {
		// Arrange
		using var handler = CreateJsonResponseHandler("{}");
		var shouldFail = true;
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			downloadAction: (progress, _) => {
				if (shouldFail) {
					throw new HttpRequestException("Download failed");
				}
				progress?.Invoke(100);
				return Task.CompletedTask;
			});
		var env = new StubAppEnvironmentService(true, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		// Act 1: Failure
		var failedResult = await service.DownloadAndApplyUpdateAsync();

		// Assert 1
		failedResult.Status.ShouldBe(UpdateInstallStatus.Failed);
		service.InstallState.CurrentValue.ShouldBe(AppUpdateInstallState.Failed);
		service.FailureReason.CurrentValue.ShouldBe(AppUpdateFailureReason.Network);
		installer.ApplyCallCount.ShouldBe(0);

		// Act 2: Retry succeeds
		shouldFail = false;
		var retryResult = await service.DownloadAndApplyUpdateAsync();

		// Assert 2
		retryResult.Status.ShouldBe(UpdateInstallStatus.AppliedAndRestarting);
		service.FailureReason.CurrentValue.ShouldBe(AppUpdateFailureReason.None);
		service.InstallState.CurrentValue.ShouldBe(AppUpdateInstallState.RestartPending);
		installer.ApplyCallCount.ShouldBe(1);
	}

	/// <summary>
	/// 自動更新非対応環境（インストーラー未導入のUnpackaged版または開発用Packaged版）では <see cref="UpdateInstallStatus.NotSupported"/> を返すことを確認します。
	/// </summary>
	[Theory]
	[InlineData(true, false)]
	[InlineData(false, false)]
	public async Task DownloadAndApplyUpdateAsync_WhenNotSupported_ReturnsNotSupported(bool isUnpackaged, bool isAutoUpdateInstalled) {
		// Arrange
		using var handler = CreateJsonResponseHandler("{}");
		var installer = new StubUpdatePackageInstaller(isAutoUpdateInstalled: isAutoUpdateInstalled);
		var env = new StubAppEnvironmentService(isUnpackaged, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		// Act
		var result = await service.DownloadAndApplyUpdateAsync();

		// Assert
		service.IsAutoUpdateSupported.ShouldBeFalse();
		result.Status.ShouldBe(UpdateInstallStatus.NotSupported);
		installer.ApplyCallCount.ShouldBe(0);
	}

	/// <summary>
	/// Store版で更新が見つかり、GitHub APIから新しいリリース情報が補完できた場合、バージョン・ノート・Store URIが設定されることを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_OnStoreWithNewerGitHubRelease_MergesMetadataAndUsesStoreUri() {
		// Arrange
		var publishedAt = new DateTimeOffset(2026, 12, 2, 12, 0, 0, TimeSpan.Zero);
		using var handler = CreateJsonResponseHandler("""
			{
			  "tag_name": "v1.3.0",
			  "name": "Release v1.3.0",
			  "html_url": "https://github.com/xm-i/MediaDeck/releases/tag/v1.3.0",
			  "body": "Store release notes from GitHub",
			  "published_at": "2026-12-02T12:00:00Z",
			  "draft": false,
			  "prerelease": false
			}
			""");
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			checkResult: new UpdatePackageInfo {
				Version = null,
				VersionText = null,
				ReleaseNotes = string.Empty,
				CustomDownloadPageUrl = AppUpdateService.MicrosoftStoreProductUri
			});
		var env = new StubAppEnvironmentService(false, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		service.IsAutoUpdateSupported.ShouldBeTrue();
		result.Status.ShouldBe(UpdateCheckStatus.UpdateAvailable);
		result.UpdateInfo.ShouldNotBeNull();
		result.UpdateInfo.TagName.ShouldBe("v1.3.0");
		result.UpdateInfo.VersionText.ShouldBe("1.3.0");
		result.UpdateInfo.CurrentVersionText.ShouldBe("1.1.1");
		result.UpdateInfo.ReleaseName.ShouldBe("Release v1.3.0");
		result.UpdateInfo.ReleaseNotes.ShouldBe("Store release notes from GitHub");
		result.UpdateInfo.HtmlUrl.ShouldBe(AppUpdateService.MicrosoftStoreProductUri);
		result.UpdateInfo.PublishedAt.ShouldBe(publishedAt);
	}

	/// <summary>
	/// Store版でインストールされる版が GitHub の最新リリースより古い場合（審査待ちなど）、
	/// 最新リリースではなくその版のタグのリリース情報を表示に使うことを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_OnStoreWhenStoreVersionIsOlderThanLatestGitHubRelease_UsesReleaseOfStoreVersion() {
		// Arrange
		// 英語以外では CHANGELOG も取得するため、実行環境の言語によらず英語に固定する
		using var cultureScope = new TestCultureScope("en-US");
		var requestedUrls = new List<string>();
		using var handler = new StubHttpMessageHandler((request, _) => {
			var url = request.RequestUri!.ToString();
			requestedUrls.Add(url);
			var tag = url.EndsWith("/tags/v1.2.0", StringComparison.Ordinal) ? "v1.2.0" : "v1.3.0";
			var json = $$"""{"tag_name":"{{tag}}","name":"Release {{tag}}","html_url":"https://github.com/xm-i/MediaDeck/releases/tag/{{tag}}","body":"notes {{tag}}","draft":false,"prerelease":false}""";
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
				Content = new StringContent(json, Encoding.UTF8, "application/json")
			});
		});
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			checkResult: new UpdatePackageInfo {
				Version = new Version(1, 2, 0, 0),
				VersionText = "1.2.0",
				ReleaseNotes = string.Empty,
				CustomDownloadPageUrl = AppUpdateService.MicrosoftStoreProductUri
			});
		var env = new StubAppEnvironmentService(false, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		result.Status.ShouldBe(UpdateCheckStatus.UpdateAvailable);
		result.UpdateInfo.ShouldNotBeNull();
		result.UpdateInfo.VersionText.ShouldBe("1.2.0");
		result.UpdateInfo.TagName.ShouldBe("v1.2.0");
		result.UpdateInfo.ReleaseNotes.ShouldBe("notes v1.2.0");
		result.UpdateInfo.HtmlUrl.ShouldBe(AppUpdateService.MicrosoftStoreProductUri);
		string[] expectedUrls = [TestApiUrl, "https://example.test/repos/xm-i/MediaDeck/releases/tags/v1.2.0"];
		requestedUrls.ShouldBe(expectedUrls);
	}

	/// <summary>
	/// 英語と日本語を併記したリリースの本文（JSON の文字列の中身）
	/// </summary>
	private const string BilingualBody = @"### English\n- Added\n\n### 日本語\n- 追加しました";

	/// <summary>
	/// ダウンロードのリンク、英語の更新内容、他の言語の CHANGELOG へのリンクの順に並ぶリリースの本文（JSON の文字列の中身）
	/// </summary>
	private const string EnglishOnlyBody = @"### Download\n- **Installer**: [x64](https://github.com/xm-i/MediaDeck/releases/download/v1.3.0/MediaDeck-win-x64-Setup.exe)\n\n### English\n- Added\n\n### Other languages\n[日本語](https://github.com/xm-i/MediaDeck/blob/v1.3.0/docs/changelog/CHANGELOG.ja.md#v130)";

	/// <summary>
	/// 表示言語がリリースノートに載っているときは、CHANGELOG を取得せずにリリースノートからその言語の部分だけを使うことを確認します。
	/// </summary>
	/// <param name="culture">UI カルチャ名</param>
	/// <param name="expected">期待する更新内容</param>
	[Theory]
	[InlineData("en-US", "- Added")]
	[InlineData("ja-JP", "- 追加しました")]
	public async Task CheckForUpdatesAsync_WhenDisplayLanguageIsInReleaseNotes_UsesOnlyThatLanguage(string culture, string expected) {
		using var cultureScope = new TestCultureScope(culture);
		var requestedUrls = new List<string>();

		var result = await CheckWithChangelogAsync(requestedUrls, _ => throw new InvalidOperationException("CHANGELOG を取得する必要はありません。"));

		result.UpdateInfo.ShouldNotBeNull();
		result.UpdateInfo.ReleaseNotes.ShouldBe(expected);
		requestedUrls.ShouldHaveSingleItem().ShouldBe(TestApiUrl);
	}

	/// <summary>
	/// リリースの本文が英語だけのとき、日本語では更新先の版の CHANGELOG を使い、英語ではリンクを除いた本文を使うことを確認します。
	/// </summary>
	/// <param name="culture">UI カルチャ名</param>
	/// <param name="expected">期待する更新内容</param>
	/// <param name="expectedChangelogUrls">CHANGELOG の取得先として期待する URL</param>
	[Theory]
	[InlineData("en-US", "- Added")]
	[InlineData("ja-JP", "- 追加しました", "https://raw.githubusercontent.com/xm-i/MediaDeck/v1.3.0/docs/changelog/CHANGELOG.ja.md")]
	public async Task CheckForUpdatesAsync_WhenReleaseBodyIsEnglishOnly_UsesDisplayLanguage(string culture, string expected, params string[] expectedChangelogUrls) {
		using var cultureScope = new TestCultureScope(culture);
		var requestedUrls = new List<string>();

		var result = await CheckWithChangelogAsync(requestedUrls, _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
			Content = new StringContent("# 更新履歴\n\n## v1.3.0\n\n- 追加しました\n\n## v1.2.0\n\n- 以前", Encoding.UTF8, "text/plain")
		}), EnglishOnlyBody);

		result.UpdateInfo.ShouldNotBeNull();
		result.UpdateInfo.ReleaseNotes.ShouldBe(expected);
		requestedUrls.ShouldBe([TestApiUrl, .. expectedChangelogUrls]);
	}

	/// <summary>
	/// 英語・日本語以外で表示しているときは、更新先の版のタグの CHANGELOG からその言語の更新内容を使うことを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_WhenDisplayLanguageHasTranslatedChangelog_UsesTranslatedNotes() {
		using var cultureScope = new TestCultureScope("zh-CN");
		var requestedUrls = new List<string>();

		var result = await CheckWithChangelogAsync(requestedUrls, _ => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
			Content = new StringContent("# 更新日志\n\n## v1.3.0\n\n- 新增\n\n## v1.2.0\n\n- 旧", Encoding.UTF8, "text/plain")
		}));

		result.UpdateInfo.ShouldNotBeNull();
		result.UpdateInfo.ReleaseNotes.ShouldBe("- 新增");
		string[] expectedUrls = [TestApiUrl, "https://raw.githubusercontent.com/xm-i/MediaDeck/v1.3.0/docs/changelog/CHANGELOG.zh-Hans.md"];
		requestedUrls.ShouldBe(expectedUrls);
	}

	/// <summary>
	/// 表示言語の CHANGELOG が見つからない、その版が載っていない、または通信に失敗した場合は、英語の更新内容で更新を通知することを確認します。
	/// </summary>
	/// <param name="failure">失敗の種類</param>
	[Theory]
	[InlineData("NotFound")]
	[InlineData("MissingVersion")]
	[InlineData("NetworkError")]
	[InlineData("Timeout")]
	public async Task CheckForUpdatesAsync_WhenTranslatedChangelogIsUnavailable_FallsBackToEnglish(string failure) {
		using var cultureScope = new TestCultureScope("de-DE");

		var result = await CheckWithChangelogAsync([], _ => failure switch {
			"NotFound" => Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound)),
			"MissingVersion" => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("## v1.2.0\n\n- Alt") }),
			"NetworkError" => throw new HttpRequestException("network"),
			_ => throw new TaskCanceledException("timeout"),
		});

		result.Status.ShouldBe(UpdateCheckStatus.UpdateAvailable);
		result.UpdateInfo.ShouldNotBeNull();
		result.UpdateInfo.ReleaseNotes.ShouldBe("- Added");
	}

	/// <summary>
	/// v1.3.0 のリリースがある状態で更新を確認します。
	/// </summary>
	/// <param name="requestedUrls">要求した URL の記録先</param>
	/// <param name="changelogHandler">CHANGELOG の要求への応答</param>
	/// <param name="body">リリースの本文（JSON の文字列の中身）</param>
	/// <returns>更新確認の結果</returns>
	private static async Task<UpdateCheckResult> CheckWithChangelogAsync(
		List<string> requestedUrls,
		Func<HttpRequestMessage, Task<HttpResponseMessage>> changelogHandler,
		string body = BilingualBody) {
		using var handler = new StubHttpMessageHandler((request, _) => {
			var url = request.RequestUri!.ToString();
			requestedUrls.Add(url);
			if (url != TestApiUrl) {
				return changelogHandler(request);
			}

			var json = $$"""{"tag_name":"v1.3.0","name":"Release v1.3.0","html_url":"https://github.com/xm-i/MediaDeck/releases/tag/v1.3.0","body":"{{body}}","draft":false,"prerelease":false}""";
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
				Content = new StringContent(json, Encoding.UTF8, "application/json")
			});
		});
		var env = new StubAppEnvironmentService(true, new Version(1, 2, 0, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl);

		return await service.CheckForUpdatesAsync();
	}

	/// <summary>
	/// リリースページの URL は、このリポジトリのリリースページ配下の HTTPS だけを受け付けることを確認します。
	/// </summary>
	/// <param name="htmlUrl">検証する URL</param>
	/// <param name="expected">期待する URL</param>
	[Theory]
	[InlineData("https://github.com/xm-i/MediaDeck/releases/tag/v1.2.0", "https://github.com/xm-i/MediaDeck/releases/tag/v1.2.0")]
	[InlineData("https://github.com/xm-i/MediaDeck/releases", "https://github.com/xm-i/MediaDeck/releases")]
	[InlineData("https://evil.example.com/xm-i/MediaDeck/releases/tag/v1.2.0", AppUpdateService.FallbackReleasesPageUrl)]
	[InlineData("https://github.com/someone/else/releases/tag/v1.2.0", AppUpdateService.FallbackReleasesPageUrl)]
	[InlineData("https://github.com/xm-i/MediaDeck/releases-evil", AppUpdateService.FallbackReleasesPageUrl)]
	[InlineData("http://github.com/xm-i/MediaDeck/releases/tag/v1.2.0", AppUpdateService.FallbackReleasesPageUrl)]
	public void ResolveSafeHtmlUrl_AcceptsOnlyReleasesPageOfThisRepository(string htmlUrl, string expected) {
		AppUpdateService.ResolveSafeHtmlUrl(htmlUrl).ShouldBe(expected);
	}

	/// <summary>
	/// 失敗の原因となった例外から、利用者に伝える失敗の理由を判定できることを確認します。
	/// </summary>
	[Fact]
	public void ClassifyFailure_ReturnsReasonForException() {
		AppUpdateService.ClassifyFailure(new HttpRequestException("network")).ShouldBe(AppUpdateFailureReason.Network);
		AppUpdateService.ClassifyFailure(new InvalidOperationException("wrapped", new HttpRequestException("network"))).ShouldBe(AppUpdateFailureReason.Network);
		AppUpdateService.ClassifyFailure(new HttpIOException(HttpRequestError.ResponseEnded)).ShouldBe(AppUpdateFailureReason.Network);
		AppUpdateService.ClassifyFailure(new TaskCanceledException("timeout", new TimeoutException())).ShouldBe(AppUpdateFailureReason.Network);
		AppUpdateService.ClassifyFailure(new HttpRequestException("limit", null, HttpStatusCode.Forbidden)).ShouldBe(AppUpdateFailureReason.RateLimited);
		AppUpdateService.ClassifyFailure(new HttpRequestException("limit", null, HttpStatusCode.TooManyRequests)).ShouldBe(AppUpdateFailureReason.RateLimited);
		AppUpdateService.ClassifyFailure(new HttpRequestException("server", null, HttpStatusCode.InternalServerError)).ShouldBe(AppUpdateFailureReason.Unknown);
		AppUpdateService.ClassifyFailure(new UnauthorizedAccessException("denied")).ShouldBe(AppUpdateFailureReason.InstallLocationNotWritable);
		AppUpdateService.ClassifyFailure(new IOException("disk full", unchecked((int)0x80070070))).ShouldBe(AppUpdateFailureReason.DiskFull);
		AppUpdateService.ClassifyFailure(new IOException("other")).ShouldBe(AppUpdateFailureReason.Unknown);
		AppUpdateService.ClassifyFailure(new InvalidOperationException("other")).ShouldBe(AppUpdateFailureReason.Unknown);
	}

	/// <summary>
	/// 最新リリース取得APIのURLから指定タグのリリース取得APIのURLを組み立てられること、形式が違う場合は <c>null</c> を返すことを確認します。
	/// </summary>
	[Theory]
	[InlineData("https://api.github.com/repos/xm-i/MediaDeck/releases/latest", "v1.2.0", "https://api.github.com/repos/xm-i/MediaDeck/releases/tags/v1.2.0")]
	[InlineData("https://example.test/other", "v1.2.0", null)]
	public void BuildTagReleaseApiUrl_BuildsTagUrlFromLatestUrl(string latestUrl, string tagName, string? expected) {
		AppUpdateService.BuildTagReleaseApiUrl(latestUrl, tagName).ShouldBe(expected);
	}

	/// <summary>
	/// Store版で更新が見つかった場合、GitHub APIがエラーまたは同一バージョンを返してもフォールバックして <see cref="UpdateCheckStatus.UpdateAvailable"/> を返すことを確認します。
	/// </summary>
	[Theory]
	[InlineData(HttpStatusCode.Forbidden, "{}")]
	[InlineData(HttpStatusCode.OK, """{"tag_name":"v1.1.1","name":"Same","html_url":"https://github.com/xm-i/MediaDeck/releases/tag/v1.1.1","body":"same","draft":false,"prerelease":false}""")]
	public async Task CheckForUpdatesAsync_OnStoreWhenGitHubFallbackNeeded_ReturnsUnknownVersionUpdateAvailable(HttpStatusCode statusCode, string body) {
		// Arrange
		using var handler = new StubHttpMessageHandler((_, _) => {
			return Task.FromResult(new HttpResponseMessage(statusCode) {
				Content = new StringContent(body, Encoding.UTF8, "application/json")
			});
		});
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			checkResult: new UpdatePackageInfo {
				Version = null,
				VersionText = null,
				ReleaseNotes = string.Empty,
				CustomDownloadPageUrl = AppUpdateService.MicrosoftStoreProductUri
			});
		var env = new StubAppEnvironmentService(false, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		result.Status.ShouldBe(UpdateCheckStatus.UpdateAvailable);
		result.UpdateInfo.ShouldNotBeNull();
		result.UpdateInfo.VersionText.ShouldBe(string.Empty);
		result.UpdateInfo.CurrentVersionText.ShouldBe("1.1.1");
		result.UpdateInfo.TagName.ShouldBe(string.Empty);
		result.UpdateInfo.ReleaseName.ShouldBe(string.Empty);
		result.UpdateInfo.HtmlUrl.ShouldBe(AppUpdateService.MicrosoftStoreProductUri);
	}

	/// <summary>
	/// Store版で更新がない場合、GitHub APIを呼び出さずに <see cref="UpdateCheckStatus.UpToDate"/> を返すことを確認します。
	/// </summary>
	[Fact]
	public async Task CheckForUpdatesAsync_OnStoreWhenNoUpdate_DoesNotCallGitHubApiAndReturnsUpToDate() {
		// Arrange
		var apiCalled = false;
		using var handler = new StubHttpMessageHandler((_, _) => {
			apiCalled = true;
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
		});
		var installer = new StubUpdatePackageInstaller(isAutoUpdateInstalled: true, checkResult: null);
		var env = new StubAppEnvironmentService(false, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		// Act
		var result = await service.CheckForUpdatesAsync();

		// Assert
		apiCalled.ShouldBeFalse();
		result.Status.ShouldBe(UpdateCheckStatus.UpToDate);
		service.AvailableUpdate.CurrentValue.ShouldBeNull();
	}

	/// <summary>
	/// Store版の更新適用中にユーザーキャンセル（<see cref="OperationCanceledException"/>）が発生した場合、<see cref="UpdateInstallStatus.Canceled"/> を返し状態と進捗をリセットすることを確認します。
	/// </summary>
	[Fact]
	public async Task DownloadAndApplyUpdateAsync_OnStoreWhenApplyIsCanceledByUser_ResetsStateAndReturnsCanceled() {
		// Arrange
		using var handler = CreateJsonResponseHandler("{}");
		var installer = new StubUpdatePackageInstaller(
			isAutoUpdateInstalled: true,
			downloadAction: (progress, _) => {
				progress?.Invoke(100);
				return Task.CompletedTask;
			},
			applyAction: _ => throw new OperationCanceledException("Store dialog canceled by user"));
		var env = new StubAppEnvironmentService(false, new Version(1, 1, 1, 0));
		using var service = new AppUpdateService(env, NullLogger<AppUpdateService>.Instance, handler, TestApiUrl, installer);

		// Act
		var result = await service.DownloadAndApplyUpdateAsync();

		// Assert
		result.Status.ShouldBe(UpdateInstallStatus.Canceled);
		installer.ApplyCallCount.ShouldBe(1);
		service.InstallState.CurrentValue.ShouldBe(AppUpdateInstallState.Idle);
		service.DownloadProgress.CurrentValue.ShouldBe(0);
	}

	/// <summary>
	/// JSON文字列をHTTP 200で返すスタブハンドラーを生成します。
	/// </summary>
	/// <param name="json">レスポンスJSON</param>
	/// <returns>スタブ <see cref="HttpMessageHandler"/></returns>
	private static StubHttpMessageHandler CreateJsonResponseHandler(string json) {
		return new StubHttpMessageHandler((_, _) => {
			return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) {
				Content = new StringContent(json, Encoding.UTF8, "application/json")
			});
		});
	}

	/// <summary>
	/// 単体テスト用の <see cref="IAppEnvironmentService"/> スタブ
	/// </summary>
	private sealed class StubAppEnvironmentService : IAppEnvironmentService {
		/// <summary>
		/// <see cref="StubAppEnvironmentService"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		/// <param name="isUnpackaged">Unpackaged版かどうか</param>
		/// <param name="currentVersion">現在のバージョン</param>
		public StubAppEnvironmentService(bool isUnpackaged, Version currentVersion) {
			this.IsUnpackaged = isUnpackaged;
			this.CurrentVersion = currentVersion;
		}

		/// <inheritdoc />
		public bool IsUnpackaged {
			get;
		}

		/// <inheritdoc />
		public Version CurrentVersion {
			get;
		}
	}

	/// <summary>
	/// 単体テスト用のスタブ <see cref="HttpMessageHandler"/>
	/// </summary>
	private sealed class StubHttpMessageHandler : HttpMessageHandler {
		private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _handler;

		/// <summary>
		/// <see cref="StubHttpMessageHandler"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		/// <param name="handler">リクエスト処理デリゲート</param>
		public StubHttpMessageHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> handler) {
			this._handler = handler;
		}

		/// <inheritdoc />
		protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
			return this._handler(request, cancellationToken);
		}
	}

	/// <summary>
	/// 単体テスト用の <see cref="IUpdatePackageInstaller"/> スタブ
	/// </summary>
	private sealed class StubUpdatePackageInstaller : IUpdatePackageInstaller {
		private readonly UpdatePackageInfo? _checkResult;
		private readonly Func<Action<int>?, CancellationToken, Task> _downloadAction;
		private readonly Func<CancellationToken, Task> _applyAction;

		/// <summary>
		/// <see cref="StubUpdatePackageInstaller"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		/// <param name="isAutoUpdateInstalled">自動更新環境として振る舞うかどうか</param>
		/// <param name="checkResult">確認時に返す更新パッケージ情報</param>
		/// <param name="downloadAction">ダウンロード時の処理デリゲート</param>
		/// <param name="applyAction">適用時の処理デリゲート</param>
		public StubUpdatePackageInstaller(
			bool isAutoUpdateInstalled,
			UpdatePackageInfo? checkResult = null,
			Func<Action<int>?, CancellationToken, Task>? downloadAction = null,
			Func<CancellationToken, Task>? applyAction = null) {
			this.IsAutoUpdateInstalled = isAutoUpdateInstalled;
			this._checkResult = checkResult;
			this._downloadAction = downloadAction ?? ((_, _) => Task.CompletedTask);
			this._applyAction = applyAction ?? (_ => Task.CompletedTask);
		}

		/// <summary>
		/// <see cref="ApplyUpdatesAndRestartAsync"/> が呼び出された回数
		/// </summary>
		public int ApplyCallCount {
			get;
			private set;
		}

		/// <inheritdoc />
		public bool IsAutoUpdateInstalled {
			get;
		}

		/// <summary>
		/// <see cref="CheckForUpdatesAsync"/> が呼び出された回数
		/// </summary>
		public int CheckCallCount {
			get;
			private set;
		}

		/// <summary>
		/// 最後に <see cref="ApplyUpdatesAndRestartAsync"/> へ渡された更新パッケージ
		/// </summary>
		public DownloadedUpdate? AppliedUpdate {
			get;
			private set;
		}

		/// <summary>
		/// 最後に <see cref="DownloadUpdatesAsync"/> が返した更新パッケージ
		/// </summary>
		public DownloadedUpdate? LastDownloadedUpdate {
			get;
			private set;
		}

		/// <inheritdoc />
		public UpdateLaunchStatus GetLaunchStatus() {
			return new UpdateLaunchStatus(null, null);
		}

		/// <inheritdoc />
		public Task<UpdatePackageInfo?> CheckForUpdatesAsync(CancellationToken cancellationToken = default) {
			this.CheckCallCount++;
			return Task.FromResult(this._checkResult);
		}

		/// <inheritdoc />
		public async Task<DownloadedUpdate> DownloadUpdatesAsync(Action<int>? progress = null, CancellationToken cancellationToken = default) {
			await this._downloadAction(progress, cancellationToken);
			this.LastDownloadedUpdate = new StubDownloadedUpdate();
			return this.LastDownloadedUpdate;
		}

		/// <inheritdoc />
		public Task ApplyUpdatesAndRestartAsync(DownloadedUpdate downloadedUpdate, CancellationToken cancellationToken = default) {
			this.ApplyCallCount++;
			this.AppliedUpdate = downloadedUpdate;
			return this._applyAction(cancellationToken);
		}
	}

	/// <summary>
	/// 単体テスト用の <see cref="DownloadedUpdate"/> スタブ
	/// </summary>
	private sealed class StubDownloadedUpdate : DownloadedUpdate {
	}
}