namespace MediaDeck.Core.Services.ThumbnailRegeneration;

/// <summary>
/// サムネイルを作り直す処理の進み具合の通知です。
/// </summary>
/// <remarks>
/// 途中から表示できるよう対象ごとに最後の 1 つを残すため、画面の表示に使わない情報は持たせません。
/// </remarks>
/// <param name="Item">状態が変わった対象。</param>
/// <param name="Status">新しい状態。</param>
/// <param name="ThumbnailFilePath">作り直したサムネイルのファイルパス。<see cref="ThumbnailRegenerationStatus.Succeeded"/> のときだけ入ります。</param>
/// <param name="Exception">失敗の原因。<see cref="ThumbnailRegenerationStatus.Failed"/> のときだけ入ります。</param>
public sealed record ThumbnailRegenerationProgress(
	ThumbnailRegenerationItem Item,
	ThumbnailRegenerationStatus Status,
	string? ThumbnailFilePath = null,
	Exception? Exception = null);