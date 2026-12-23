namespace MediaDeck.MediaItemTypes.Video.Utils;

/// <summary>
/// 動画の再生をやめた位置を覚えるかどうかと、続きから再生するかどうかの基準をまとめたクラス。
/// </summary>
public static class VideoResumePolicy {
	/// <summary>
	/// 位置を覚える動画の長さの下限。これより短い動画は毎回最初から再生します。
	/// </summary>
	public static readonly TimeSpan MinimumDuration = TimeSpan.FromMinutes(5);

	/// <summary>
	/// 位置を覚える再生位置の下限。これより手前でやめた場合は、最初から再生します。
	/// </summary>
	public static readonly TimeSpan MinimumPosition = TimeSpan.FromSeconds(10);

	/// <summary>
	/// 見終わったとみなす残り時間の、動画の長さに対する割合。
	/// </summary>
	public const double FinishedRemainingRatio = 0.05;

	/// <summary>
	/// 再生をやめた位置として保存する値を求めます。
	/// </summary>
	/// <param name="position">再生をやめた位置。</param>
	/// <param name="duration">動画の長さ。</param>
	/// <returns>保存する位置（秒）。次に最初から再生する場合は <c>null</c>。</returns>
	public static double? GetPositionToStore(TimeSpan position, TimeSpan duration) {
		return ShouldResume(position.TotalSeconds, duration.TotalSeconds) ? position.TotalSeconds : null;
	}

	/// <summary>
	/// 保存した値から、続きから再生する位置を求めます。
	/// 保存したあとに別の内容のファイルへ置き換わっていることもあるため、今の動画の長さでもう一度判定します。
	/// </summary>
	/// <param name="storedSeconds">保存した位置（秒）。</param>
	/// <param name="durationSeconds">動画の長さ（秒）。不明な場合は <c>null</c>。</param>
	/// <returns>続きから再生する位置。最初から再生する場合は <c>null</c>。</returns>
	public static TimeSpan? GetResumePosition(double? storedSeconds, double? durationSeconds) {
		if (storedSeconds is not { } stored || !double.IsFinite(stored) || stored < MinimumPosition.TotalSeconds) {
			return null;
		}
		if (durationSeconds is { } duration && double.IsFinite(duration) && duration > 0 && !ShouldResume(stored, duration)) {
			return null;
		}
		return TimeSpan.FromSeconds(stored);
	}

	/// <summary>
	/// 続きから再生する対象の長さと位置かどうかを判定します。
	/// </summary>
	/// <param name="positionSeconds">再生をやめた位置（秒）。</param>
	/// <param name="durationSeconds">動画の長さ（秒）。</param>
	/// <returns>続きから再生する場合は <c>true</c>。</returns>
	private static bool ShouldResume(double positionSeconds, double durationSeconds) {
		return durationSeconds >= MinimumDuration.TotalSeconds
			&& positionSeconds >= MinimumPosition.TotalSeconds
			&& durationSeconds - positionSeconds > durationSeconds * FinishedRemainingRatio;
	}
}