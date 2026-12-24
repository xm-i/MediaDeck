namespace MediaDeck.Core.Services.MetadataKeys;

/// <summary>
/// メタデータのキーと、そのキーを持つメディアアイテムの件数を表します。
/// </summary>
public sealed class MetadataKeyCount {
	/// <summary>
	/// メタデータのキー名。
	/// </summary>
	public string Key {
		get;
		set;
	} = string.Empty;

	/// <summary>
	/// このキーが存在するエントリの件数。
	/// </summary>
	public long Count {
		get;
		set;
	}
}