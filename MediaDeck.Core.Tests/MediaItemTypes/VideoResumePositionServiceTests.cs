using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services.Database;
using MediaDeck.Core.Tests.Models.Files.Sort;
using MediaDeck.Core.Tests.WebViewer;
using MediaDeck.MediaItemTypes.Video.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="VideoResumePositionService"/> の単体テスト。
/// </summary>
public sealed class VideoResumePositionServiceTests : IDisposable {
	private static readonly TimeSpan Duration = TimeSpan.FromHours(1);

	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly DatabaseWriteCoordinator _coordinator = new();
	private readonly UiConfigModel _uiConfig = new();
	private readonly ManualTimeProvider _timeProvider = new();
	private readonly VideoResumePositionService _sut;

	/// <summary>
	/// テスト対象を初期化します。
	/// </summary>
	public VideoResumePositionServiceTests() {
		this._sut = this.CreateService(this._coordinator);
	}

	/// <summary>
	/// テスト用リソースを解放します。
	/// </summary>
	public void Dispose() {
		this._sut.Dispose();
		this._coordinator.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 一覧に読み込んだ位置から始まり、再生をやめると新しい位置に変わって、DB にも保存されることを検証します。
	/// 同じ動画の別のモデル（別のタブなど）にも新しい位置が返ることを合わせて確かめます。
	/// </summary>
	[Fact]
	public async Task Report_WhenSuspended_UpdatesPositionAndSaves() {
		await this.SeedAsync(1, new VideoFile { Duration = 3600, Rotation = 90, ThumbnailTime = 720, ResumeTime = 300 });
		var file = CreateFile(1, resumeTime: 300);
		var sameFileInAnotherTab = CreateFile(1, resumeTime: 300);
		this._sut.GetResumePosition(file).ShouldBe(TimeSpan.FromSeconds(300));

		this._sut.Report(file, TimeSpan.FromSeconds(1200), Duration, isSuspended: true);

		this._sut.GetResumePosition(file).ShouldBe(TimeSpan.FromSeconds(1200));
		this._sut.GetResumePosition(sameFileInAnotherTab).ShouldBe(TimeSpan.FromSeconds(1200));
		await this._sut.FlushAsync();
		var saved = await this.LoadAsync(1);
		saved.ShouldNotBeNull();
		saved.ResumeTime.ShouldBe(1200);
		saved.Duration.ShouldBe(3600);
		saved.Rotation.ShouldBe(90);
		saved.ThumbnailTime.ShouldBe(720);
	}

	/// <summary>
	/// ほぼ最後まで見ると、覚えていた位置が消えて次は最初から再生することを検証します。
	/// </summary>
	[Fact]
	public async Task Report_WhenFinished_ClearsSavedPosition() {
		await this.SeedAsync(1, new VideoFile { Duration = 3600, ResumeTime = 300 });
		var file = CreateFile(1, resumeTime: 300);

		this._sut.Report(file, Duration, Duration, isSuspended: true);

		this._sut.GetResumePosition(file).ShouldBeNull();
		await this._sut.FlushAsync();
		(await this.LoadAsync(1))!.ResumeTime.ShouldBeNull();
	}

	/// <summary>
	/// 再生中は一定の間隔でだけ DB へ保存し、メモリー上の位置は毎回更新することを検証します。
	/// </summary>
	[Fact]
	public async Task Report_WhilePlaying_SavesOnlyAtInterval() {
		var written = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var coordinator = CreateCountingCoordinator(onWritten: () => written.TrySetResult());
		using var sut = this.CreateService(coordinator.Object);
		await this.SeedAsync(1, new VideoFile { Duration = 3600 });
		var file = CreateFile(1);

		for (var i = 0; i < 30; i++) {
			sut.Report(file, TimeSpan.FromSeconds(100 + i), Duration, isSuspended: false);
			sut.GetResumePosition(file).ShouldBe(TimeSpan.FromSeconds(100 + i));
			this._timeProvider.Now += TimeSpan.FromSeconds(1);
		}
		coordinator.Verify(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()), Times.Never);

		sut.Report(file, TimeSpan.FromSeconds(130), Duration, isSuspended: false);
		sut.Report(file, TimeSpan.FromSeconds(131), Duration, isSuspended: false);
		await written.Task.WaitAsync(TimeSpan.FromSeconds(10));
		(await this.LoadAsync(1))!.ResumeTime.ShouldBe(130);
		coordinator.Verify(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()), Times.Once);

		// 閉じる前の位置は、保存の間隔に関係なく書き込む
		await sut.FlushAsync();
		(await this.LoadAsync(1))!.ResumeTime.ShouldBe(131);
	}

	/// <summary>
	/// 位置が変わっていなければ DB へ書き込まないことを検証します（短い動画を何度再生しても書き込みは起きない）。
	/// </summary>
	[Fact]
	public async Task Report_WhenNothingToRemember_DoesNotWrite() {
		var coordinator = CreateCountingCoordinator();
		using var sut = this.CreateService(coordinator.Object);
		var shortFile = CreateFile(1, duration: 60);

		sut.Report(shortFile, TimeSpan.FromSeconds(30), TimeSpan.FromSeconds(60), isSuspended: true);
		await sut.FlushAsync();

		coordinator.Verify(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()), Times.Never);
	}

	/// <summary>
	/// 設定をオフにすると、続きの位置を返さず、新しい位置も記録しないことを検証します。オンに戻すと前の位置が使えます。
	/// </summary>
	[Fact]
	public async Task WhenDisabled_NeitherResumesNorRecords() {
		await this.SeedAsync(1, new VideoFile { Duration = 3600, ResumeTime = 300 });
		var file = CreateFile(1, resumeTime: 300);
		this._uiConfig.ResumeVideoPlayback.Value = false;

		this._sut.GetResumePosition(file).ShouldBeNull();
		this._sut.Report(file, TimeSpan.FromSeconds(1200), Duration, isSuspended: true);
		await this._sut.FlushAsync();
		(await this.LoadAsync(1))!.ResumeTime.ShouldBe(300);

		this._uiConfig.ResumeVideoPlayback.Value = true;
		this._sut.GetResumePosition(file).ShouldBe(TimeSpan.FromSeconds(300));
	}

	/// <summary>
	/// 動画情報の行がない動画では行を作って保存し、登録を削除された動画では何も作らないことを検証します。
	/// </summary>
	[Fact]
	public async Task Report_WithoutVideoRow_CreatesRowOnlyForRegisteredItem() {
		await this.SeedAsync(1, videoFile: null);

		this._sut.Report(CreateFile(1), TimeSpan.FromSeconds(600), Duration, isSuspended: true);
		this._sut.Report(CreateFile(99), TimeSpan.FromSeconds(600), Duration, isSuspended: true);
		await this._sut.FlushAsync();

		(await this.LoadAsync(1))!.ResumeTime.ShouldBe(600);
		(await this.LoadAsync(99)).ShouldBeNull();
	}

	/// <summary>
	/// 保存に失敗しても例外を投げず、次の保存でやり直すことを検証します。
	/// </summary>
	[Fact]
	public async Task Report_WhenSaveFails_RetriesOnNextFlush() {
		var shouldFail = true;
		var coordinator = CreateCountingCoordinator(shouldFail: () => shouldFail);
		using var sut = this.CreateService(coordinator.Object);
		await this.SeedAsync(1, new VideoFile { Duration = 3600 });

		sut.Report(CreateFile(1), TimeSpan.FromSeconds(600), Duration, isSuspended: true);
		await sut.FlushAsync();
		(await this.LoadAsync(1))!.ResumeTime.ShouldBeNull();

		shouldFail = false;
		await sut.FlushAsync();
		(await this.LoadAsync(1))!.ResumeTime.ShouldBe(600);
	}

	/// <summary>
	/// テスト対象のサービスを生成します。
	/// </summary>
	/// <param name="coordinator">DB 書き込み直列化サービス</param>
	/// <returns>サービス</returns>
	private VideoResumePositionService CreateService(IDatabaseWriteCoordinator coordinator) {
		return new VideoResumePositionService(
			this._dbFactory,
			coordinator,
			this._uiConfig,
			NullLogger<VideoResumePositionService>.Instance,
			this._timeProvider);
	}

	/// <summary>
	/// 受け取った書き込みをそのまま実行し、呼び出し回数を確かめられる直列化サービスのモックを生成します。
	/// </summary>
	/// <param name="shouldFail">書き込みを失敗させるかどうか</param>
	/// <param name="onWritten">書き込みが終わったときの処理</param>
	/// <returns>モック</returns>
	private static Mock<IDatabaseWriteCoordinator> CreateCountingCoordinator(Func<bool>? shouldFail = null, Action? onWritten = null) {
		var mock = new Mock<IDatabaseWriteCoordinator>();
		mock.Setup(x => x.ExecuteAsync(It.IsAny<Func<CancellationToken, Task>>(), It.IsAny<CancellationToken>()))
			.Returns<Func<CancellationToken, Task>, CancellationToken>(async (operation, ct) => {
				if (shouldFail?.Invoke() == true) {
					throw new InvalidOperationException("write failed");
				}
				await operation(ct);
				onWritten?.Invoke();
			});
		return mock;
	}

	/// <summary>
	/// 動画のモデルを生成します。
	/// </summary>
	/// <param name="id">メディアアイテム ID</param>
	/// <param name="resumeTime">一覧に読み込んだ、再生をやめた位置（秒）</param>
	/// <param name="duration">動画の長さ（秒）</param>
	/// <returns>モデル</returns>
	private static TestFileModel CreateFile(long id, double? resumeTime = null, double duration = 3600) {
		return new TestFileModel {
			Id = id,
			MediaType = MediaType.Video,
			Duration = duration,
			ResumeTime = resumeTime
		};
	}

	/// <summary>
	/// 動画を 1 件登録します。
	/// </summary>
	/// <param name="id">メディアアイテム ID</param>
	/// <param name="videoFile">動画情報の行。作らない場合は null</param>
	private async Task SeedAsync(long id, VideoFile? videoFile) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		db.MediaItems.Add(new MediaItem {
			MediaItemId = id,
			MediaType = MediaType.Video,
			DirectoryPath = "videos",
			FilePath = Path.Combine("videos", $"{id}.mp4"),
			Description = string.Empty,
			IsUnderFolderGroup = false,
			VideoFile = videoFile
		});
		await db.SaveChangesAsync();
	}

	/// <summary>
	/// DB から動画情報の行を読み込みます。
	/// </summary>
	/// <param name="id">メディアアイテム ID</param>
	/// <returns>動画情報の行。ない場合は null</returns>
	private async Task<VideoFile?> LoadAsync(long id) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.VideoFiles.AsNoTracking().SingleOrDefaultAsync(x => x.MediaItemId == id);
	}
}