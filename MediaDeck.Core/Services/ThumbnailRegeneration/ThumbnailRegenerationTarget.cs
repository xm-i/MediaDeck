using MediaDeck.Composition.Enum;

namespace MediaDeck.Core.Services.ThumbnailRegeneration;

/// <summary>
/// サムネイルを作り直す対象の、画面表示に必要な情報です。
/// 画面を閉じたあとでも進み具合の画面を開き直せるよう、画面のオブジェクトではなく値で持ちます。
/// </summary>
/// <param name="MediaItemId">メディアアイテム ID。</param>
/// <param name="MediaType">メディアタイプ。</param>
/// <param name="FilePath">対象のファイルまたはフォルダーのパス。</param>
public sealed record ThumbnailRegenerationTarget(long MediaItemId, MediaType MediaType, string FilePath) {
	/// <summary>
	/// 作り直す前のサムネイルの、表示用の URI。画像そのものは持ちません。
	/// </summary>
	public string ThumbnailUri {
		get;
		init;
	} = string.Empty;

	/// <summary>
	/// 読み込みエラー状態のアイテムかどうか。
	/// </summary>
	public bool HasReadError {
		get;
		init;
	}
}