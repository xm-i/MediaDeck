namespace MediaDeck.Core.Services.MetadataKeys;

/// <summary>
/// メタデータの値と、その値を持つメディアアイテムの件数を表します。
/// </summary>
public sealed class MetadataValueCount {
	/// <summary>
	/// メタデータの値。
	/// </summary>
	public string Value {
		get;
		set;
	} = string.Empty;

	/// <summary>
	/// この値が存在するエントリの件数。
	/// </summary>
	public long Count {
		get;
		set;
	}
}