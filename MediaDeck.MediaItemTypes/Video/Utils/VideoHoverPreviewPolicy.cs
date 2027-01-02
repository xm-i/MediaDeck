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
	/// カーソルに合わせて再生位置を移す最短の間隔。動かしている間にシークが増えすぎないようにします。
	/// </summary>
	public static readonly TimeSpan ScrubInterval = TimeSpan.FromMilliseconds(150);

	/// <summary>
	/// 再生位置を移すのに必要な、カーソルの左右の移動量（DIP）。手のぶれや上下の動きでは移さないようにします。
	/// </summary>
	public const double ScrubThreshold = 4;

	/// <summary>
	/// 末尾の手前に残す長さの上限。右端に合わせたときに、すぐ再生が終わって先頭へ戻らないようにします。
	/// </summary>
	private static readonly TimeSpan MaxEndMargin = TimeSpan.FromSeconds(1);

	/// <summary>
	/// プレビューできるファイルかどうかを判定します。クラウドのみのファイルは、カーソルを載せるだけでダウンロードが始まらないように対象にしません。
	/// </summary>
	/// <param name="file">対象のファイル。</param>
	/// <returns>PC に実在し、読み取りエラーのない動画の場合は <c>true</c>。</returns>
	public static bool CanPreview(IMediaItemModel file) {
		ArgumentNullException.ThrowIfNull(file);
		return file.MediaType == MediaType.Video
			&& file.Exists
			&& !file.IsCloudOnly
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
	/// カーソルの左右の位置に対応する再生位置を求めます。左端が先頭、右端が末尾の少し手前です。
	/// </summary>
	/// <param name="pointerX">映像の左端を基準にしたカーソルの位置。映像の外の場合は近い方の端とみなします。</param>
	/// <param name="width">映像の幅。</param>
	/// <param name="duration">動画の長さ。</param>
	/// <returns>再生位置。動画の長さや映像の幅が分からない場合は null。</returns>
	public static TimeSpan? GetScrubPosition(double pointerX, double width, TimeSpan duration) {
		if (duration <= TimeSpan.Zero || !double.IsFinite(pointerX) || !double.IsFinite(width) || width <= 0) {
			return null;
		}
		var endMargin = duration / 10;
		var last = duration - (endMargin < MaxEndMargin ? endMargin : MaxEndMargin);
		var position = duration * Math.Clamp(pointerX / width, 0, 1);
		return position < last ? position : last;
	}

	/// <summary>
	/// サムネイルの表示範囲に合わせて、動画を置く範囲を求めます。サムネイルと同じ合わせ方にして、ぴったり重なるようにします。
	/// </summary>
	/// <param name="areaWidth">表示範囲の幅。</param>
	/// <param name="areaHeight">表示範囲の高さ。</param>
	/// <param name="videoWidth">動画の幅。不明な場合は null。</param>
	/// <param name="videoHeight">動画の高さ。不明な場合は null。</param>
	/// <param name="fitMode">サムネイルの枠への合わせ方。</param>
	/// <param name="maxScale">動画の 1 ピクセルを表示する大きさ（DIP）の上限。上限がない場合は <see cref="double.PositiveInfinity"/>。</param>
	/// <returns>
	/// 表示範囲の左上を基準にした位置と大きさ。<see cref="ThumbnailFitMode.Cover"/> では表示範囲からはみ出すことがある。
	/// 動画の大きさが不明な場合は表示範囲の全体。
	/// </returns>
	public static (double X, double Y, double Width, double Height) GetDisplayBounds(double areaWidth, double areaHeight, double? videoWidth, double? videoHeight, ThumbnailFitMode fitMode, double maxScale = double.PositiveInfinity) {
		if (videoWidth is not { } width || videoHeight is not { } height
			|| !double.IsFinite(width) || !double.IsFinite(height) || width <= 0 || height <= 0) {
			return (0, 0, areaWidth, areaHeight);
		}
		var (scaleX, scaleY) = (areaWidth / width, areaHeight / height);
		(scaleX, scaleY) = fitMode switch {
			ThumbnailFitMode.Fill => (scaleX, scaleY),
			ThumbnailFitMode.Cover => (Math.Max(scaleX, scaleY), Math.Max(scaleX, scaleY)),
			_ => (Math.Min(scaleX, scaleY), Math.Min(scaleX, scaleY))
		};
		var displayWidth = width * Math.Min(scaleX, maxScale);
		var displayHeight = height * Math.Min(scaleY, maxScale);
		return ((areaWidth - displayWidth) / 2, (areaHeight - displayHeight) / 2, displayWidth, displayHeight);
	}
}