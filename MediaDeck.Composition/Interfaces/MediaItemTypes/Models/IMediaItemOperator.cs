using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Composition.Interfaces.MediaItemTypes.Models;

public interface IMediaItemOperator {
	public MediaType TargetMediaType {
		get;
	}

	/// <summary>
	/// ファイルをメディアアイテムとして DB に登録します。
	/// </summary>
	/// <param name="filePath">対象ファイルパス</param>
	/// <param name="cancellationToken">キャンセルトークン。登録処理の停止時に、外部プロセスの解析なども中断するために使用します。</param>
	/// <returns>登録されたメディアアイテム。既に登録済みなどで登録しなかった場合は <c>null</c>。</returns>
	public Task<MediaItem?> RegisterMediaItemAsync(string filePath, CancellationToken cancellationToken = default);

	/// <summary>
	/// 読み込みに失敗したファイルをエラー状態として DB にフォールバック登録します。
	/// </summary>
	/// <param name="filePath">対象ファイルパス</param>
	/// <param name="error">発生した例外</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>登録されたメディアアイテム。既に登録済みなどで登録しなかった場合は <c>null</c>。</returns>
	public Task<MediaItem?> RegisterFallbackErrorItemAsync(string filePath, Exception error, CancellationToken cancellationToken = default);

	/// <summary>
	/// 指定されたメディアアイテムのファイルを再解析し、状態・メタデータ等を更新します。
	/// サムネイルおよびサムネイルに関する情報は変更しません。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムID</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>更新されたメディアアイテム。対象が存在しない場合は <c>null</c>。</returns>
	public Task<MediaItem?> ReanalyzeMediaItemAsync(long mediaItemId, CancellationToken cancellationToken = default);

	/// <summary>
	/// 再解析に失敗したメディアアイテムをエラー状態に更新します。
	/// </summary>
	/// <param name="mediaItemId">メディアアイテムID</param>
	/// <param name="filePath">対象パス</param>
	/// <param name="error">発生した例外</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>更新されたメディアアイテム。対象が存在しない場合は <c>null</c>。</returns>
	public Task<MediaItem?> MarkReadErrorAsync(long mediaItemId, string filePath, Exception error, CancellationToken cancellationToken = default);

	public Task<MediaItem?> UpdateRateAsync(long MediaItemId, int rate);

	public Task<MediaItem?> IncrementUsageCountAsync(long MediaItemId);

	public Task<MediaItem?> UpdateDescriptionAsync(long MediaItemId, string description);

	/// <summary>
	/// メディアアイテムのメタデータを最新のファイル内容で更新します（DB への保存は呼び出し側で行います）。
	/// </summary>
	/// <param name="mediaItem">更新対象のメディアアイテム</param>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>更新処理を表すタスク</returns>
	public Task UpdateMetadata(MediaItem mediaItem, CancellationToken cancellationToken = default);
}