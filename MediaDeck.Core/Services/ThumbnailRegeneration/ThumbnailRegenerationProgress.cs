using MediaDeck.Composition.Objects;

namespace MediaDeck.Core.Services.ThumbnailRegeneration;

/// <summary>
/// サムネイルを作り直す処理の進み具合の通知です。
/// </summary>
/// <param name="Item">状態が変わった対象。</param>
/// <param name="Status">新しい状態。</param>
/// <param name="Thumbnail">作り直したサムネイルの情報。<see cref="ThumbnailRegenerationStatus.Succeeded"/> のときだけ入ります。</param>
/// <param name="Exception">失敗の原因。<see cref="ThumbnailRegenerationStatus.Failed"/> のときだけ入ります。</param>
public sealed record ThumbnailRegenerationProgress(
	ThumbnailRegenerationItem Item,
	ThumbnailRegenerationStatus Status,
	MediaItemThumbnail? Thumbnail = null,
	Exception? Exception = null);