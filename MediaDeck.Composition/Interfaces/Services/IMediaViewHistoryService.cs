using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// ファイルを開いた履歴を記録するサービスです。設定でオフにしている間は記録しません。
/// </summary>
public interface IMediaViewHistoryService : IServiceBase {
	/// <summary>
	/// ファイルを開いたことを記録し、モデルの最終閲覧日時にも反映します。UI スレッドで呼び出します。
	/// </summary>
	/// <param name="file">開いたファイル。</param>
	/// <param name="source">どこで開いたか。</param>
	public void Record(IMediaItemModel file, MediaViewSource source);

	/// <summary>
	/// メディアアイテム ID を指定して、ファイルを開いたことを記録します。
	/// </summary>
	/// <param name="mediaItemId">開いたファイルのメディアアイテム ID。</param>
	/// <param name="source">どこで開いたか。</param>
	public void Record(long mediaItemId, MediaViewSource source);

	/// <summary>
	/// すべてのファイルの履歴と最終閲覧日時を消去します。
	/// </summary>
	/// <returns>消去が終わると完了するタスク。失敗した場合は例外になります。</returns>
	public Task ClearAsync();

	/// <summary>
	/// 進行中の保存が終わるのを待ちます。
	/// </summary>
	/// <returns>すべての保存が終わると完了するタスク。</returns>
	public Task FlushAsync();
}