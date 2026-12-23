using MediaDeck.MediaItemTypes.Video.Utils;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="VideoResumePolicy"/> の単体テスト。
/// </summary>
public sealed class VideoResumePolicyTests {
	/// <summary>
	/// 5 分以上の動画を途中でやめた位置だけを覚え、短い動画・開始直後・残り 5% 以下では覚えないことを検証します。
	/// </summary>
	/// <param name="positionSeconds">再生をやめた位置（秒）</param>
	/// <param name="durationSeconds">動画の長さ（秒）</param>
	/// <param name="expected">保存する値（秒）</param>
	[Theory]
	[InlineData(600, 3600, 600d)]
	// 長さの下限
	[InlineData(100, 299.9, null)]
	[InlineData(100, 300, 100d)]
	// 再生位置の下限
	[InlineData(9.9, 3600, null)]
	[InlineData(10, 3600, 10d)]
	// 見終わったとみなす位置（1000 秒の動画では残り 50 秒）
	[InlineData(949.9, 1000, 949.9)]
	[InlineData(950, 1000, null)]
	[InlineData(1000, 1000, null)]
	// 長さが分からない動画
	[InlineData(600, 0, null)]
	public void GetPositionToStore_KeepsOnlyPositionsWorthResuming(double positionSeconds, double durationSeconds, double? expected) {
		VideoResumePolicy
			.GetPositionToStore(TimeSpan.FromSeconds(positionSeconds), TimeSpan.FromSeconds(durationSeconds))
			.ShouldBe(expected);
	}

	/// <summary>
	/// 保存した位置から続きの位置を求め、長さが変わって対象外になった動画や不正な値では最初から再生することを検証します。
	/// </summary>
	/// <param name="storedSeconds">保存した位置（秒）</param>
	/// <param name="durationSeconds">動画の長さ（秒）</param>
	/// <param name="expected">続きから再生する位置（秒）</param>
	[Theory]
	[InlineData(600d, 3600d, 600d)]
	[InlineData(null, 3600d, null)]
	// 長さが未登録の動画は、保存したときの判定をそのまま使う
	[InlineData(600d, null, 600d)]
	[InlineData(600d, 0d, 600d)]
	// 短い内容のファイルに置き換わった
	[InlineData(600d, 610d, null)]
	[InlineData(600d, 120d, null)]
	[InlineData(-1d, 3600d, null)]
	[InlineData(double.NaN, 3600d, null)]
	[InlineData(double.PositiveInfinity, null, null)]
	public void GetResumePosition_RevalidatesStoredPosition(double? storedSeconds, double? durationSeconds, double? expected) {
		VideoResumePolicy.GetResumePosition(storedSeconds, durationSeconds)?.TotalSeconds.ShouldBe(expected!.Value);
		VideoResumePolicy.GetResumePosition(storedSeconds, durationSeconds).HasValue.ShouldBe(expected.HasValue);
	}
}