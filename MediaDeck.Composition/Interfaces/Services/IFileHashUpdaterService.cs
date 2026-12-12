using MediaDeck.Common.Base;

namespace MediaDeck.Composition.Interfaces.Services;

/// <summary>
/// メディアアイテムのハッシュ値（PreHash / FullHash）を更新するサービスのインターフェースです。
/// </summary>
public interface IFileHashUpdaterService : IServiceBase {
	/// <summary>
	/// PreHash（部分ハッシュ）計算ワーカー。件数表示とキャンセルに使用します。
	/// </summary>
	public IBackgroundWorker PreHashWorker {
		get;
	}

	/// <summary>
	/// FullHash（完全ハッシュ）計算ワーカー。件数表示とキャンセルに使用します。
	/// </summary>
	public IBackgroundWorker FullHashWorker {
		get;
	}

	/// <summary>
	/// PreHash が重複しているメディアアイテムを検出し、FullHash の計算をキューに追加します。
	/// </summary>
	/// <param name="ct">キャンセルトークン</param>
	public Task CheckAndEnqueueFullHashUpdatesAsync(CancellationToken ct = default);

	/// <summary>
	/// PreHash が未計算のすべてのメディアアイテムをキューに追加します。
	/// </summary>
	/// <param name="ct">キャンセルトークン</param>
	public Task EnqueueAllHashUpdatesAsync(CancellationToken ct = default);

	/// <summary>
	/// 指定したメディアアイテムの PreHash 計算をキューに追加します。
	/// </summary>
	/// <param name="MediaItemId">メディアアイテムID</param>
	public void EnqueueHashUpdate(long MediaItemId);

	/// <summary>
	/// 指定した複数のメディアアイテムの PreHash 計算をキューに追加します。
	/// </summary>
	/// <param name="MediaItemIds">メディアアイテムID一覧</param>
	public void EnqueueHashUpdateRange(IEnumerable<long> MediaItemIds);

	/// <summary>
	/// PreHash の計算をキャンセルします。
	/// </summary>
	public void CancelUpdate();

	/// <summary>
	/// FullHash の計算をキャンセルします。
	/// </summary>
	public void CancelFullHashUpdate();
}