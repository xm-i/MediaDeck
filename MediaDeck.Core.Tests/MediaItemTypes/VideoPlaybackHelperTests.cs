using MediaDeck.MediaItemTypes.Video.Utils;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="VideoPlaybackHelper"/> の単体テスト。
/// </summary>
public sealed class VideoPlaybackHelperTests {
	/// <summary>
	/// 再生位置が 0 から動画の長さまでに収まることを検証します。
	/// </summary>
	/// <param name="ticks">再生位置。</param>
	/// <param name="duration">動画の長さ。</param>
	/// <param name="expected">期待する再生位置。</param>
	[Theory]
	[InlineData(50, 100, 50)]
	[InlineData(-10, 100, 0)]
	[InlineData(150, 100, 100)]
	[InlineData(10, 0, 0)]
	[InlineData(10, -1, 0)]
	public void ClampTime_KeepsWithinDuration(long ticks, long duration, long expected) {
		VideoPlaybackHelper.ClampTime(ticks, duration).ShouldBe(expected);
	}

	/// <summary>
	/// 再生速度を不要な 0 を付けずに表示することを検証します。
	/// </summary>
	/// <param name="speed">再生速度。</param>
	/// <param name="expected">期待する表示。</param>
	[Theory]
	[InlineData(1, "1x")]
	[InlineData(0.25, "0.25x")]
	[InlineData(1.5, "1.5x")]
	[InlineData(4, "4x")]
	public void FormatSpeed_FormatsWithoutTrailingZeros(double speed, string expected) {
		VideoPlaybackHelper.FormatSpeed(speed).ShouldBe(expected);
	}

	/// <summary>
	/// 選べる再生速度に等速が含まれ、昇順に並んでいることを検証します。
	/// </summary>
	[Fact]
	public void SpeedOptions_ContainNormalSpeedInOrder() {
		VideoPlaybackHelper.SpeedOptions.ShouldContain(1);
		VideoPlaybackHelper.SpeedOptions.ShouldBe(VideoPlaybackHelper.SpeedOptions.Order().ToArray());
	}

	/// <summary>
	/// 再生位置を時:分:秒で表示することを検証します。
	/// </summary>
	[Fact]
	public void FormatTime_FormatsAsHoursMinutesSeconds() {
		VideoPlaybackHelper.FormatTime(TimeSpan.FromSeconds(83).Ticks).ShouldBe("00:01:23");
		VideoPlaybackHelper.FormatTime(-1).ShouldBe("00:00:00");
	}

	/// <summary>
	/// A 地点と B 地点が決まっていて B 地点に達したときだけ A 地点へ戻すことを検証します。
	/// </summary>
	/// <param name="start">A 地点。</param>
	/// <param name="end">B 地点。</param>
	/// <param name="current">再生位置。</param>
	/// <param name="expected">戻すかどうか。</param>
	[Theory]
	[InlineData(10L, 20L, 20L, true)]
	[InlineData(10L, 20L, 25L, true)]
	[InlineData(10L, 20L, 15L, false)]
	[InlineData(null, 20L, 25L, false)]
	[InlineData(10L, null, 25L, false)]
	[InlineData(20L, 10L, 25L, false)]
	public void ShouldRepeat_OnlyAfterReachingPointB(long? start, long? end, long current, bool expected) {
		VideoPlaybackHelper.ShouldRepeat(start, end, current).ShouldBe(expected);
	}

	/// <summary>
	/// 静止画の保存先が「ピクチャ\MediaDeck\動画名_再生位置_日時.png」になることを検証します。
	/// </summary>
	[Fact]
	public void CreateSnapshotPath_UsesVideoNameAndPosition() {
		var pictures = Path.Combine(Path.GetTempPath(), "Pictures");
		var path = VideoPlaybackHelper.CreateSnapshotPath(
			pictures,
			Path.Combine(Path.GetTempPath(), "movie.mp4"),
			TimeSpan.FromSeconds(3723),
			new DateTime(2026, 12, 14, 9, 8, 7, 6));

		path.ShouldBe(Path.Combine(pictures, "MediaDeck", "movie_01-02-03_20261214090807006.png"));
		Path.GetFileName(VideoPlaybackHelper.CreateSnapshotPath(pictures, null, TimeSpan.Zero, new DateTime(2026, 1, 1))).ShouldStartWith("video_00-00-00_");
	}
}