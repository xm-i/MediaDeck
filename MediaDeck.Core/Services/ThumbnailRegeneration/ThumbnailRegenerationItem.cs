using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Core.Services.ThumbnailRegeneration;

/// <summary>
/// サムネイルを作り直す対象の 1 件です。画面を閉じても処理を続けられるよう、画面のオブジェクトは持ちません。
/// </summary>
/// <param name="mediaItemId">メディアアイテム ID。</param>
/// <param name="mediaType">メディアタイプ。</param>
/// <param name="settings">作り直しに使う設定値。今のサムネイルと同じ方法で作り直す場合は <see langword="null"/>。</param>
public sealed class ThumbnailRegenerationItem(long mediaItemId, MediaType mediaType, ThumbnailRegenerationSettings? settings) {
	/// <summary>
	/// メディアアイテム ID。
	/// </summary>
	public long MediaItemId {
		get;
	} = mediaItemId;

	/// <summary>
	/// メディアタイプ。
	/// </summary>
	public MediaType MediaType {
		get;
	} = mediaType;

	/// <summary>
	/// 作り直しに使う設定値。今のサムネイルと同じ方法で作り直す場合は <see langword="null"/>。
	/// </summary>
	public ThumbnailRegenerationSettings? Settings {
		get;
	} = settings;
}