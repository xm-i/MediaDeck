using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Base.ViewModels;

namespace MediaDeck.MediaItemTypes.Unknown.ViewModels;

/// <summary>
/// Unknown 用のダミー設定 ViewModel。
/// 不明な種別のサムネイルは別の画像ファイルを指定したものだけで、元の画像を持っていないため、作り直す処理はない。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class UnknownBulkThumbnailConfigViewModel() : BulkThumbnailConfigViewModelBase(MediaType.Unknown) {
	/// <inheritdoc />
	public override ThumbnailRegenerationSettings CreateSettings() {
		return new ThumbnailRegenerationSettings();
	}
}