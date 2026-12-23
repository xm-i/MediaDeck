using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.MediaItemTypes.Video.Utils;

/// <summary>
/// 動画のホバープレビューを表示する対象・開始位置・表示範囲を決めるルール。
/// </summary>
public static class VideoHoverPreviewPolicy {
	/// <summary>
	/// カーソルを載せてからプレビューを始めるまでの待ち時間。カードの上を通り過ぎただけでは動画を開かないようにします。
	/// </summary>
	public static readonly TimeSpan StartDelay = TimeSpan.FromMilliseconds(500);

	/// <summary>
	/// プレビューできるファイルかどうかを判定します。
	/// </summary>
	/// <param name="file">対象のファイル。</param>
	/// <returns>実在し、読み取りエラーのない動画の場合は <c>true</c>。</returns>
	public static bool CanPreview(IMediaItemModel file) {
		ArgumentNullException.ThrowIfNull(file);
		return file.MediaType == MediaType.Video
			&& file.Exists
			&& file.HealthStatus != FileHealthStatus.ReadError
			&& !string.IsNullOrEmpty(file.FilePath);
	}

	/// <summary>
	/// プレビューを始める位置を求めます。サムネイルから自然に動き出すよう、サムネイルの位置から始めます。
	/// </summary>
	/// <param name="thumbnailSeconds">サムネイルの再生位置（秒）。不明な場合は null。</param>
	/// <param name="durationSeconds">動画の長さ（秒）。不明な場合は null。</param>
	/// <returns>開始位置。サムネイルの位置が分からない場合や、動画の長さを超えている場合は先頭。</returns>
	public static TimeSpan GetStartPosition(double? thumbnailSeconds, double? durationSeconds) {
		if (thumbnailSeconds is not { } start || !double.IsFinite(start) || start <= 0 || start >= TimeSpan.MaxValue.TotalSeconds) {
			return TimeSpan.Zero;
		}
		return durationSeconds is { } duration && duration > 0 && start >= duration
			? TimeSpan.Zero
			: TimeSpan.FromSeconds(start);
	}

	/// <summary>
	/// サムネイルの表示範囲の中で、縦横比を保った動画が占める範囲を求めます。
	/// </summary>
	/// <param name="areaWidth">表示範囲の幅。</param>
	/// <param name="areaHeight">表示範囲の高さ。</param>
	/// <param name="videoWidth">動画の幅。不明な場合は null。</param>
	/// <param name="videoHeight">動画の高さ。不明な場合は null。</param>
	/// <returns>表示範囲の左上を基準にした位置と大きさ。動画の大きさが不明な場合は表示範囲の全体。</returns>
	public static (double X, double Y, double Width, double Height) GetDisplayBounds(double areaWidth, double areaHeight, double? videoWidth, double? videoHeight) {
		if (videoWidth is not { } width || videoHeight is not { } height
			|| !double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0) {
			return (0, 0, areaWidth, areaHeight);
		}
		var scale = Math.Min(areaWidth / width, areaHeight / height);
		var displayWidth = width * scale;
		var displayHeight = height * scale;
		return ((areaWidth - displayWidth) / 2, (areaHeight - displayHeight) / 2, displayWidth, displayHeight);
	}
}