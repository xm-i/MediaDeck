using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// 内蔵プレイヤーで再生をやめた位置を覚え、次に開いたときに続きから再生できるようにするサービスです。
/// </summary>
public interface IVideoResumePositionService : IServiceBase {
	/// <summary>
	/// 続きから再生する位置を取得します。
	/// </summary>
	/// <param name="file">対象の動画。</param>
	/// <returns>続きから再生する位置。最初から再生する場合（記録がない、短い動画、ほぼ最後まで見た、設定でオフ）は <c>null</c>。</returns>
	public TimeSpan? GetResumePosition(IMediaItemModel file);

	/// <summary>
	/// メディアアイテム ID を指定して、続きから再生する位置を取得します。
	/// </summary>
	/// <param name="mediaItemId">対象の動画のメディアアイテム ID。</param>
	/// <param name="storedSeconds">データベースから読み込んだ、保存済みの位置（秒）。まだ再生していない動画に使います。</param>
	/// <param name="durationSeconds">動画の長さ（秒）。不明な場合は <c>null</c>。</param>
	/// <returns>続きから再生する位置。最初から再生する場合は <c>null</c>。</returns>
	public TimeSpan? GetResumePosition(long mediaItemId, double? storedSeconds, double? durationSeconds);

	/// <summary>
	/// 今の再生位置を伝えます。位置はすぐにメモリー上へ反映し、データベースへの保存は一時停止などの区切りか、一定の間隔でだけ行います。
	/// </summary>
	/// <param name="file">再生中の動画。</param>
	/// <param name="position">今の再生位置。</param>
	/// <param name="duration">動画の長さ。</param>
	/// <param name="isSuspended">一時停止・再生終了・別のファイルへの切り替えなど、再生の区切りかどうか。区切りではすぐに保存します。</param>
	public void Report(IMediaItemModel file, TimeSpan position, TimeSpan duration, bool isSuspended);

	/// <summary>
	/// メディアアイテム ID を指定して、今の再生位置を伝えます。
	/// </summary>
	/// <param name="mediaItemId">再生中の動画のメディアアイテム ID。</param>
	/// <param name="storedSeconds">データベースから読み込んだ、保存済みの位置（秒）。</param>
	/// <param name="position">今の再生位置。</param>
	/// <param name="duration">動画の長さ。</param>
	/// <param name="isSuspended">再生の区切りかどうか。区切りではすぐに保存します。</param>
	public void Report(long mediaItemId, double? storedSeconds, TimeSpan position, TimeSpan duration, bool isSuspended);

	/// <summary>
	/// まだ保存していない位置をデータベースへ保存し、進行中の保存も終わるのを待ちます。
	/// </summary>
	/// <returns>すべての保存が終わると完了するタスク。</returns>
	public Task FlushAsync();
}