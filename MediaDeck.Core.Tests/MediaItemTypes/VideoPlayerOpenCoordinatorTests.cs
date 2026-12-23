using MediaDeck.MediaItemTypes.Video.Services;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="VideoPlayerOpenCoordinator"/> の遅延オープン・非同期オープン・世代管理ロジックを検証する単体テスト。
/// </summary>
public sealed class VideoPlayerOpenCoordinatorTests {
	/// <summary>
	/// 遅延オープン準備で待機状態になり、既知の再生時間が設定されることを検証します。
	/// </summary>
	[Fact]
	public void PrepareDeferred_SetsStandbyAndKnownDuration() {
		var coordinator = new VideoPlayerOpenCoordinator();
		var videoPath = Path.Combine("videos", "sample.mp4");

		var version = coordinator.PrepareDeferred(videoPath, TimeSpan.FromSeconds(125));

		version.ShouldBe(1);
		coordinator.State.ShouldBe(VideoPlayerLoadState.Standby);
		coordinator.FilePath.ShouldBe(videoPath);
		coordinator.DeferredDurationTicks.ShouldBe(TimeSpan.FromSeconds(125).Ticks);
		coordinator.DeferredCurTimeTicks.ShouldBe(0);
		coordinator.HasDeferredMedia.ShouldBeTrue();
		coordinator.AutoPlayRequested.ShouldBeFalse();

		coordinator.PrepareDeferred(null);
		coordinator.State.ShouldBe(VideoPlayerLoadState.Idle);
		coordinator.HasDeferredMedia.ShouldBeFalse();
		coordinator.DeferredDurationTicks.ShouldBe(0);
	}

	/// <summary>
	/// 待機中の再生要求で自動再生付きのオープン要求が生成され、オープン中の再トグルでは新規要求を発行せず意図のみ反転することを検証します。
	/// </summary>
	[Fact]
	public void RequestPlayToggle_StartsOpenFromStandbyAndTogglesIntentWhileOpening() {
		var coordinator = new VideoPlayerOpenCoordinator();
		var videoPath = Path.Combine("videos", "clip.mp4");
		coordinator.PrepareDeferred(videoPath, TimeSpan.FromSeconds(60));

		var request = coordinator.RequestPlayToggle();
		request.ShouldNotBeNull();
		request.Value.FilePath.ShouldBe(videoPath);
		request.Value.AutoPlay.ShouldBeTrue();
		coordinator.State.ShouldBe(VideoPlayerLoadState.Opening);
		coordinator.IsOpeningForPlayback.ShouldBeTrue();

		// オープン中の再トグルは新規オープンを発行せず、一時停止へ意図変更する
		coordinator.RequestPlayToggle().ShouldBeNull();
		coordinator.AutoPlayRequested.ShouldBeFalse();
		coordinator.IsOpeningForPlayback.ShouldBeFalse();

		var completed = coordinator.TryCompleteOpen(request.Value.Version, videoPath, success: true, out var postCommand);
		completed.ShouldBeTrue();
		postCommand.Kind.ShouldBe(VideoPostOpenActionKind.Pause);
	}

	/// <summary>
	/// 待機中のシーク・スキップ要求でクランプされた目標位置付きオープンが発行され、オープン中の連続シークでは最後の位置のみが保持されることを検証します。
	/// </summary>
	[Fact]
	public void RequestSeekAndSkip_ClampsToDurationAndCoalescesWhileOpening() {
		var coordinator = new VideoPlayerOpenCoordinator();
		var videoPath = Path.Combine("videos", "long.mp4");
		coordinator.PrepareDeferred(videoPath, TimeSpan.FromSeconds(30));

		var request = coordinator.RequestSkipBy(TimeSpan.FromSeconds(10));
		request.ShouldNotBeNull();
		request.Value.AutoPlay.ShouldBeFalse();
		coordinator.DeferredCurTimeTicks.ShouldBe(TimeSpan.FromSeconds(10).Ticks);

		// オープン中の連続シークは総再生時間へクランプされ、新規オープンを発行しない
		coordinator.RequestSeek(TimeSpan.FromSeconds(45).Ticks).ShouldBeNull();
		coordinator.DeferredCurTimeTicks.ShouldBe(TimeSpan.FromSeconds(30).Ticks);

		var completed = coordinator.TryCompleteOpen(request.Value.Version, videoPath, success: true, out var postCommand);
		completed.ShouldBeTrue();
		postCommand.Kind.ShouldBe(VideoPostOpenActionKind.Seek);
		postCommand.TargetTicks.ShouldBe(TimeSpan.FromSeconds(30).Ticks);
	}

	/// <summary>
	/// 待機中のコマ送り・コマ戻し要求が適切な後処理アクションを生成することを検証します。
	/// </summary>
	[Fact]
	public void RequestStepFrame_GeneratesExpectedPostCommand() {
		var coordinator = new VideoPlayerOpenCoordinator();
		var videoPath = Path.Combine("videos", "frames.mp4");
		coordinator.PrepareDeferred(videoPath, TimeSpan.FromSeconds(20));

		var request = coordinator.RequestStepFrame(forward: true);
		request.ShouldNotBeNull();
		request.Value.AutoPlay.ShouldBeFalse();

		// オープン中に逆方向へ切り替えた場合は最後の方向が優先される
		coordinator.RequestStepFrame(forward: false).ShouldBeNull();

		var completed = coordinator.TryCompleteOpen(request.Value.Version, videoPath, success: true, out var postCommand);
		completed.ShouldBeTrue();
		postCommand.Kind.ShouldBe(VideoPostOpenActionKind.StepFrameBackward);
	}

	/// <summary>
	/// 世代不一致・別 URL の遅延完了イベントは無視され、失敗時は待機状態へ戻って再試行できることを検証します。
	/// </summary>
	[Fact]
	public void TryCompleteOpen_RejectsStaleEventsAndRecoversFromFailure() {
		var coordinator = new VideoPlayerOpenCoordinator();
		var firstPath = Path.Combine("videos", "first.mp4");
		var secondPath = Path.Combine("videos", "second.mp4");

		var firstReq = coordinator.BeginOpen(firstPath, autoPlay: true)!.Value;
		var secondReq = coordinator.BeginOpen(secondPath, autoPlay: false)!.Value;

		// 古い世代・別 URL の完了通知は拒否される
		coordinator.TryCompleteOpen(firstReq.Version, firstPath, success: true, out _).ShouldBeFalse();
		coordinator.TryCompleteOpen(secondReq.Version, firstPath, success: true, out _).ShouldBeFalse();
		coordinator.State.ShouldBe(VideoPlayerLoadState.Opening);

		// 失敗時は Standby へ戻り、再度操作可能になる
		coordinator.TryCompleteOpen(secondReq.Version, secondPath, success: false, out _).ShouldBeFalse();
		coordinator.State.ShouldBe(VideoPlayerLoadState.Standby);
		coordinator.HasDeferredMedia.ShouldBeTrue();

		var retryReq = coordinator.RequestPlayToggle();
		retryReq.ShouldNotBeNull();
		coordinator.TryCompleteOpen(retryReq.Value.Version, secondPath, success: true, out var postCommand).ShouldBeTrue();
		coordinator.State.ShouldBe(VideoPlayerLoadState.Opened);
		postCommand.Kind.ShouldBe(VideoPostOpenActionKind.Play);
	}

	/// <summary>
	/// 停止時に世代が更新され、それ以前のオープン完了通知が無効化されることを検証します。
	/// </summary>
	[Fact]
	public void Stop_ResetsStateAndInvalidatesInflightOpen() {
		var coordinator = new VideoPlayerOpenCoordinator();
		var videoPath = Path.Combine("videos", "sample.mp4");
		var request = coordinator.BeginOpen(videoPath, autoPlay: true)!.Value;

		var stopVersion = coordinator.Stop();

		stopVersion.ShouldBeGreaterThan(request.Version);
		coordinator.State.ShouldBe(VideoPlayerLoadState.Idle);
		coordinator.FilePath.ShouldBeNull();
		coordinator.HasDeferredMedia.ShouldBeFalse();
		coordinator.TryCompleteOpen(request.Version, videoPath, success: true, out _).ShouldBeFalse();
	}

	/// <summary>
	/// 待機中に指定位置から再生する要求を出すと、自動再生を指定しないオープンが発行され、
	/// 開き終えたら総再生時間にクランプした位置へシークして再生する後処理になることを検証します。
	/// </summary>
	[Fact]
	public void RequestPlayFrom_FromStandby_OpensWithoutAutoPlayAndSeeksThenPlays() {
		var coordinator = new VideoPlayerOpenCoordinator();
		var videoPath = Path.Combine("videos", "thumbnail.mp4");
		coordinator.PrepareDeferred(videoPath, TimeSpan.FromSeconds(30));

		var request = coordinator.RequestPlayFrom(TimeSpan.FromSeconds(45).Ticks);

		request.ShouldNotBeNull();
		// 先頭から再生が始まらないよう、プレイヤーには自動再生を指定しない
		request.Value.AutoPlay.ShouldBeFalse();
		coordinator.State.ShouldBe(VideoPlayerLoadState.Opening);
		coordinator.IsOpeningForPlayback.ShouldBeTrue();
		coordinator.DeferredCurTimeTicks.ShouldBe(TimeSpan.FromSeconds(30).Ticks);

		coordinator.TryCompleteOpen(request.Value.Version, videoPath, success: true, out var postCommand).ShouldBeTrue();
		postCommand.Kind.ShouldBe(VideoPostOpenActionKind.SeekAndPlay);
		postCommand.TargetTicks.ShouldBe(TimeSpan.FromSeconds(30).Ticks);
	}

	/// <summary>
	/// オープン中に指定位置から再生する要求を出すと、新しいオープンは発行せず、
	/// 先に出していたシーク要求を「指定位置へシークして再生」で置き換えることを検証します。
	/// </summary>
	[Fact]
	public void RequestPlayFrom_WhileOpening_ReplacesPostActionWithoutNewOpen() {
		var coordinator = new VideoPlayerOpenCoordinator();
		var videoPath = Path.Combine("videos", "opening.mp4");
		coordinator.PrepareDeferred(videoPath, TimeSpan.FromSeconds(60));
		var request = coordinator.RequestSeek(TimeSpan.FromSeconds(5).Ticks);
		request.ShouldNotBeNull();

		coordinator.RequestPlayFrom(TimeSpan.FromSeconds(12).Ticks).ShouldBeNull();

		coordinator.AutoPlayRequested.ShouldBeTrue();
		coordinator.DeferredCurTimeTicks.ShouldBe(TimeSpan.FromSeconds(12).Ticks);
		coordinator.TryCompleteOpen(request.Value.Version, videoPath, success: true, out var postCommand).ShouldBeTrue();
		postCommand.Kind.ShouldBe(VideoPostOpenActionKind.SeekAndPlay);
		postCommand.TargetTicks.ShouldBe(TimeSpan.FromSeconds(12).Ticks);
	}

	/// <summary>
	/// 対象の動画がない（アイドル状態）場合や開き終えている場合は、指定位置から再生する要求を受け付けず null を返すことを検証します。
	/// </summary>
	[Fact]
	public void RequestPlayFrom_WhenIdleOrOpened_ReturnsNull() {
		var coordinator = new VideoPlayerOpenCoordinator();
		coordinator.RequestPlayFrom(TimeSpan.FromSeconds(3).Ticks).ShouldBeNull();
		coordinator.State.ShouldBe(VideoPlayerLoadState.Idle);

		var videoPath = Path.Combine("videos", "opened.mp4");
		var request = coordinator.BeginOpen(videoPath, autoPlay: false);
		request.ShouldNotBeNull();
		coordinator.TryCompleteOpen(request.Value.Version, videoPath, success: true, out _).ShouldBeTrue();

		coordinator.RequestPlayFrom(TimeSpan.FromSeconds(3).Ticks).ShouldBeNull();
		coordinator.State.ShouldBe(VideoPlayerLoadState.Opened);
	}

	/// <summary>
	/// 開始位置を指定して待機すると、その位置を表示し、再生するとその位置へ移ってから再生が始まることを検証します。
	/// </summary>
	[Fact]
	public void PrepareDeferred_WithStartPosition_PlaysFromThatPosition() {
		var coordinator = new VideoPlayerOpenCoordinator();
		var videoPath = Path.Combine("videos", "movie.mp4");
		coordinator.PrepareDeferred(videoPath, TimeSpan.FromMinutes(60), TimeSpan.FromMinutes(20));

		coordinator.State.ShouldBe(VideoPlayerLoadState.Standby);
		coordinator.DeferredCurTimeTicks.ShouldBe(TimeSpan.FromMinutes(20).Ticks);

		var request = coordinator.RequestPlayToggle();
		request.ShouldNotBeNull();
		// 先頭から再生が始まらないよう、プレイヤーの自動再生は使わない
		request.Value.AutoPlay.ShouldBeFalse();
		coordinator.IsOpeningForPlayback.ShouldBeTrue();
		coordinator.TryCompleteOpen(request.Value.Version, videoPath, success: true, out var postCommand).ShouldBeTrue();
		postCommand.Kind.ShouldBe(VideoPostOpenActionKind.SeekAndPlay);
		postCommand.TargetTicks.ShouldBe(TimeSpan.FromMinutes(20).Ticks);
	}

	/// <summary>
	/// 開始位置があっても、最初から再生する要求やサムネイルの位置から再生する要求では、要求した位置から始まることを検証します。
	/// </summary>
	/// <param name="requestedMinutes">要求した位置（分）</param>
	[Theory]
	[InlineData(0)]
	[InlineData(12)]
	public void RequestPlayFrom_WithStartPosition_PrefersRequestedPosition(int requestedMinutes) {
		var coordinator = new VideoPlayerOpenCoordinator();
		var videoPath = Path.Combine("videos", "movie.mp4");
		var requested = TimeSpan.FromMinutes(requestedMinutes).Ticks;
		coordinator.PrepareDeferred(videoPath, TimeSpan.FromMinutes(60), TimeSpan.FromMinutes(20));

		var request = coordinator.RequestPlayFrom(requested);

		request.ShouldNotBeNull();
		coordinator.DeferredCurTimeTicks.ShouldBe(requested);
		coordinator.TryCompleteOpen(request.Value.Version, videoPath, success: true, out var postCommand).ShouldBeTrue();
		postCommand.Kind.ShouldBe(VideoPostOpenActionKind.SeekAndPlay);
		postCommand.TargetTicks.ShouldBe(requested);
	}

	/// <summary>
	/// 開いている途中で一時停止しても開始位置を保ち、もう一度再生するとその位置から始まることを検証します。
	/// </summary>
	[Fact]
	public void RequestPlayToggle_WhileOpeningFromStartPosition_KeepsPosition() {
		var coordinator = new VideoPlayerOpenCoordinator();
		var videoPath = Path.Combine("videos", "movie.mp4");
		var start = TimeSpan.FromMinutes(20).Ticks;

		coordinator.PrepareDeferred(videoPath, TimeSpan.FromMinutes(60), TimeSpan.FromMinutes(20));
		var request = coordinator.RequestPlayToggle()!.Value;
		coordinator.RequestPlayToggle().ShouldBeNull();
		coordinator.TryCompleteOpen(request.Version, videoPath, success: true, out var paused).ShouldBeTrue();
		paused.Kind.ShouldBe(VideoPostOpenActionKind.Seek);
		paused.TargetTicks.ShouldBe(start);

		coordinator.PrepareDeferred(videoPath, TimeSpan.FromMinutes(60), TimeSpan.FromMinutes(20));
		request = coordinator.RequestPlayToggle()!.Value;
		coordinator.RequestPlayToggle().ShouldBeNull();
		coordinator.RequestPlayToggle().ShouldBeNull();
		coordinator.TryCompleteOpen(request.Version, videoPath, success: true, out var playing).ShouldBeTrue();
		playing.Kind.ShouldBe(VideoPostOpenActionKind.SeekAndPlay);
		playing.TargetTicks.ShouldBe(start);
	}

	/// <summary>
	/// 続きから再生する動画のあとに別の動画を待機させると、先頭からの再生に戻ることを検証します。
	/// </summary>
	[Fact]
	public void PrepareDeferred_ForNextFile_ResetsStartPosition() {
		var coordinator = new VideoPlayerOpenCoordinator();
		coordinator.PrepareDeferred(Path.Combine("videos", "movie.mp4"), TimeSpan.FromMinutes(60), TimeSpan.FromMinutes(20));

		coordinator.PrepareDeferred(Path.Combine("videos", "next.mp4"), TimeSpan.FromMinutes(60));

		coordinator.DeferredCurTimeTicks.ShouldBe(0);
		coordinator.RequestPlayToggle()!.Value.AutoPlay.ShouldBeTrue();
	}
}