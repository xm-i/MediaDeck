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

	public Task<MediaItem?> UpdateRateAsync(long MediaItemId, int rate);

	public Task<MediaItem?> IncrementUsageCountAsync(long MediaItemId);

	public Task<MediaItem?> UpdateDescriptionAsync(long MediaItemId, string description);

	public Task UpdateMetadata(MediaItem mediaItem);
}