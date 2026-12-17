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
	/// 指定したメタデータキーに登録されている値の一覧を件数の多い順で取得します。
	/// </summary>
	/// <param name="key">メタデータキー名。</param>
	/// <param name="cancellationToken">キャンセル・トークン。</param>
	/// <returns>値と件数の一覧。</returns>
	public Task<IReadOnlyList<MetadataValueCount>> GetValuesAsync(string key, CancellationToken cancellationToken = default);

	/// <summary>
	/// キャッシュされているキー一覧および値一覧を無効化します。
	/// </summary>
	public void Invalidate();
}