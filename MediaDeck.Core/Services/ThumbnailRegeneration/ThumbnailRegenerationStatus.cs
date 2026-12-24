namespace MediaDeck.Core.Services.ThumbnailRegeneration;

/// <summary>
/// サムネイルを作り直す処理の、アイテムごとの状態です。
/// </summary>
public enum ThumbnailRegenerationStatus {
	/// <summary>処理中</summary>
	Processing,
	/// <summary>作り直した</summary>
	Succeeded,
	/// <summary>作り直せない、または対象外のため、作り直さなかった</summary>
	Skipped,
	/// <summary>失敗した</summary>
	Failed
}