namespace MediaDeck.Core.Services.MetadataKeys;

/// <summary>
/// データベースに保存されているメタデータ（JSON 列）のキー一覧を提供するサービス。
/// </summary>
public interface IMetadataKeyProvider {
	/// <summary>
	/// メタデータキー一覧を件数の多い順で取得します。
	/// </summary>
	/// <param name="cancellationToken">キャンセル・トークン。</param>
	/// <returns>キーと件数の一覧。</returns>
	public Task<IReadOnlyList<MetadataKeyCount>> GetKeysAsync(CancellationToken cancellationToken = default);

	/// <summary>
	/// キャッシュされているキー一覧を無効化します。
	/// </summary>
	public void Invalidate();
}