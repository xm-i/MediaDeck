using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace MediaDeck.MediaItemTypes.Video.Utils;

/// <summary>
/// 内蔵動画プレイヤーの操作（再生速度・スキップ・A-B リピート・静止画保存）で使う計算をまとめたクラス。
/// </summary>
public static class VideoPlaybackHelper {
	/// <summary>
	/// 選べる再生速度。
	/// </summary>
	public static IReadOnlyList<double> SpeedOptions {
		get;
	} = [0.25, 0.5, 0.75, 1, 1.25, 1.5, 2, 3, 4];

	/// <summary>
	/// 再生位置を 0 から動画の長さまでの範囲に収めます。
	/// </summary>
	/// <param name="ticks">再生位置。</param>
	/// <param name="durationTicks">動画の長さ。</param>
	/// <returns>範囲に収めた再生位置。</returns>
	public static long ClampTime(long ticks, long durationTicks) {
		return Math.Clamp(ticks, 0, Math.Max(durationTicks, 0));
	}

	/// <summary>
	/// 再生速度を「1.5x」のような表示用の文字列にします。
	/// </summary>
	/// <param name="speed">再生速度。</param>
	/// <returns>表示用の文字列。</returns>
	public static string FormatSpeed(double speed) {
		return speed.ToString("0.##", CultureInfo.InvariantCulture) + "x";
	}

	/// <summary>
	/// 再生位置を「00:01:23」の形式にします。
	/// </summary>
	/// <param name="ticks">再生位置。</param>
	/// <returns>表示用の文字列。</returns>
	public static string FormatTime(long ticks) {
		return TimeSpan.FromTicks(Math.Max(ticks, 0)).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);
	}

	/// <summary>
	/// A-B リピートで、A 地点へ戻すべきかどうかを判定します。A 地点と B 地点が決まっていて、再生位置が B 地点に達したときに戻します。
	/// </summary>
	/// <param name="startTicks">A 地点。</param>
	/// <param name="endTicks">B 地点。</param>
	/// <param name="currentTicks">再生位置。</param>
	/// <returns>A 地点へ戻すべき場合は <c>true</c>。</returns>
	public static bool ShouldRepeat(long? startTicks, long? endTicks, long currentTicks) {
		return startTicks is { } start && endTicks is { } end && start < end && currentTicks >= end;
	}

	/// <summary>
	/// 静止画の保存先パスを作ります。「ピクチャ\MediaDeck\動画名_再生位置_日時.png」です。
	/// </summary>
	/// <param name="picturesFolder">ピクチャフォルダ。</param>
	/// <param name="videoPath">動画のパス。</param>
	/// <param name="position">再生位置。</param>
	/// <param name="now">現在日時。</param>
	/// <returns>保存先パス。</returns>
	public static string CreateSnapshotPath(string picturesFolder, string? videoPath, TimeSpan position, DateTime now) {
		var videoName = string.IsNullOrEmpty(videoPath) ? "video" : Path.GetFileNameWithoutExtension(videoPath);
		var positionText = TimeSpan.FromTicks(Math.Max(position.Ticks, 0)).ToString(@"hh\-mm\-ss", CultureInfo.InvariantCulture);
		var fileName = $"{videoName}_{positionText}_{now.ToString("yyyyMMddHHmmssfff", CultureInfo.InvariantCulture)}.png";
		return Path.Combine(picturesFolder, "MediaDeck", fileName);
	}
}