using System.Threading.Tasks;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.Image.Models;

namespace MediaDeck.MediaItemTypes.Image.ViewModels;

/// <summary>
/// 画像メディアアイテムのサムネイルピッカー ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ImageThumbnailPickerViewModel : BaseThumbnailPickerViewModel<BaseThumbnailPickerModel> {
	private readonly ImageMediaItemOperator _imageMediaItemOperator;

	/// <summary>
	/// <see cref="ImageThumbnailPickerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="thumbnailPickerModel">サムネイルピッカーモデル。</param>
	/// <param name="imageMediaItemOperator">画像メディアアイテム操作クラス。</param>
	/// <param name="config">アプリケーション設定モデル。</param>
	public ImageThumbnailPickerViewModel(BaseThumbnailPickerModel thumbnailPickerModel, ImageMediaItemOperator imageMediaItemOperator, ConfigModel config)
		: base(thumbnailPickerModel, null, config) {
		this._imageMediaItemOperator = imageMediaItemOperator;
	}

	/// <inheritdoc />
	public override async Task RecreateThumbnailAsync() {
		if (this.targetFileViewModel is null) {
			return;
		}
		this.candidateLargeThumbnail = null;
		this.CandidateThumbnail.Value = await Task.Run(() => this._imageMediaItemOperator.CreateThumbnail(this.targetFileViewModel.FileModel, (uint)this._config.ThumbnailConfig.ThumbnailSize.Value, (uint)this._config.ThumbnailConfig.ThumbnailSize.Value));
	}

	/// <summary>
	/// 画像メディアアイテムでは別画像からのサムネイル選択をサポートしないため、常に <see cref="NotSupportedException"/> をスローします。
	/// </summary>
	protected override Task PickThumbnailFromFileAsync() {
		throw new NotSupportedException("Image file type does not support picking a thumbnail from another file.");
	}
}