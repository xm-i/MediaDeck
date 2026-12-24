using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Base.ViewModels;

namespace MediaDeck.MediaItemTypes.Image.ViewModels;

/// <summary>
/// 画像用の一括サムネイル再生成設定ViewModel。固有の設定項目はない。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ImageBulkThumbnailConfigViewModel() : BulkThumbnailConfigViewModelBase(MediaType.Image) {
	/// <inheritdoc />
	public override ThumbnailRegenerationSettings CreateSettings() {
		return new ThumbnailRegenerationSettings();
	}
}