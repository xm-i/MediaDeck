using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Base.ViewModels;

/// <summary>
/// 一括サムネイル再生成用の設定ViewModel基底クラス。
/// 派生クラスは <see cref="GenerateThumbnailAsync"/> でメディアタイプ固有の生成処理を実装する。
/// </summary>
public abstract class BulkThumbnailConfigViewModelBase : ViewModelBase, IBulkThumbnailConfigViewModel {
	private readonly BaseThumbnailPickerModel _thumbnailPickerModel;
	protected readonly ConfigModel _config;

	protected BulkThumbnailConfigViewModelBase(MediaType mediaType, BaseThumbnailPickerModel thumbnailPickerModel, ConfigModel config) {
		this.MediaType = mediaType;
		this._thumbnailPickerModel = thumbnailPickerModel;
		this._config = config;
	}

	public MediaType MediaType {
		get;
	}

	public async Task ApplyToAsync(IMediaItemViewModel target, CancellationToken cancellationToken) {
		cancellationToken.ThrowIfCancellationRequested();
		var result = await this.GenerateThumbnailsAsync(target);
		cancellationToken.ThrowIfCancellationRequested();
		if (result is null) {
			return;
		}
		int? largeSize = result.Value.Large != null
			? this._config.ThumbnailConfig.LargeThumbnailSize.Value
			: null;
		await this._thumbnailPickerModel.UpdateThumbnailAsync(
			target.FileModel,
			result.Value.Small,
			this._config.ThumbnailConfig.ThumbnailSize.Value,
			result.Value.Large,
			largeSize,
			result.Value.ThumbnailTime,
			result.Value.ThumbnailPage,
			result.Value.ThumbnailEntry);
		target.RefreshThumbnail();
	}

	/// <summary>
	/// 派生クラスでサムネイルバイナリを生成する。
	/// </summary>
	protected abstract Task<ThumbnailGenerationResult?> GenerateThumbnailsAsync(IMediaItemViewModel target);
}