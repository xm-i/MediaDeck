using System.IO;

using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Tables;

namespace MediaDeck.MediaItemTypes.Base;

public abstract class BaseMediaItemFactory<TFileOperator, TFileModel, TExecutionProgramObjectModel, TFileViewModel, TExecutionProgramConfigViewModel, TThumbnailPickerViewModel>
	: IMediaItemFactory<TFileOperator, TFileModel, TExecutionProgramObjectModel, TFileViewModel, TExecutionProgramConfigViewModel, TThumbnailPickerViewModel>
	where TFileOperator : IMediaItemOperator
	where TFileModel : IMediaItemModel
	where TExecutionProgramObjectModel : IExecutionProgramObjectModel
	where TFileViewModel : IMediaItemViewModel
	where TExecutionProgramConfigViewModel : IExecutionProgramConfigViewModel
	where TThumbnailPickerViewModel : IThumbnailPickerViewModel {
	protected readonly ConfigModel _config;
	protected readonly ILocationFactory _locationFactory;
	protected readonly ITagsManager _tagsManager;

	public BaseMediaItemFactory(ConfigModel config, ILocationFactory locationFactory, ITagsManager tagsManager, MediaType mediaType) {
		this._config = config;
		this._locationFactory = locationFactory;
		this._tagsManager = tagsManager;
		this.MediaType = mediaType;
	}

	public MediaType MediaType {
		get;
	}

	public abstract TFileOperator CreateMediaItemOperator();
	public abstract TFileModel CreateMediaItemModelFromRecord(MediaItem MediaItem);
	public abstract TFileViewModel CreateMediaItemViewModel(TFileModel fileModel);
	public abstract TThumbnailPickerViewModel CreateThumbnailPickerViewModel();

	/// <inheritdoc />
	public abstract TExecutionProgramObjectModel CreateExecutionProgramObjectModel();

	/// <inheritdoc />
	public abstract TExecutionProgramConfigViewModel CreateExecutionProgramConfigViewModel(TExecutionProgramObjectModel model);

	/// <inheritdoc />
	public abstract IBulkThumbnailConfigViewModel CreateBulkThumbnailConfigViewModel();


	/// <summary>
	/// データベースレコードからモデルへ基本プロパティを反映します（新規生成時用、タグ含む）。
	/// </summary>
	protected void SetModelProperties(TFileModel fileModel, MediaItem MediaItem) {
		this.ApplyRecordProperties(fileModel, MediaItem, includeTags: true);
	}

	/// <summary>
	/// 既存のメディアアイテムモデルをデータベースレコードの内容でインプレース更新し、変更通知を発行します。
	/// </summary>
	/// <param name="fileModel">更新対象のメディアアイテムモデル。</param>
	/// <param name="mediaItem">反映元のデータベースレコード。</param>
	public void UpdateMediaItemModelFromRecord(IMediaItemModel fileModel, MediaItem mediaItem) {
		if (fileModel is TFileModel typedModel) {
			this.ApplyRecordProperties(typedModel, mediaItem, includeTags: false);
			typedModel.NotifyChanged();
		}
	}

	/// <summary>
	/// メディア種別固有のプロパティをモデルへ反映します。
	/// </summary>
	/// <param name="fileModel">反映先のモデル。</param>
	/// <param name="mediaItem">反映元のデータベースレコード。</param>
	protected virtual void ApplyMediaTypeSpecificProperties(TFileModel fileModel, MediaItem mediaItem) {
	}

	/// <summary>
	/// データベースレコードからモデルへプロパティを反映します。
	/// </summary>
	private void ApplyRecordProperties(TFileModel fileModel, MediaItem mediaItem, bool includeTags) {
		fileModel.DirectoryPath = mediaItem.DirectoryPath;
		fileModel.ThumbnailSize = mediaItem.ThumbnailSize;
		fileModel.ThumbnailFilePath = mediaItem.ThumbnailFileName != null
			? Path.Combine(this._config.PathConfig.ThumbnailFolderPath.Value, mediaItem.ThumbnailSize.ToString(), mediaItem.ThumbnailFileName)
			: null;
		fileModel.LargeThumbnailSize = mediaItem.LargeThumbnailSize;
		fileModel.LargeThumbnailFilePath = mediaItem.ThumbnailFileName != null && mediaItem.LargeThumbnailSize is { } largeSize
			? Path.Combine(
				this._config.PathConfig.ThumbnailFolderPath.Value,
				FilePathConstants.LargeThumbnailFolderName,
				largeSize.ToString(),
				mediaItem.ThumbnailFileName)
			: null;
		fileModel.Rate = mediaItem.Rate;
		fileModel.Description = mediaItem.Description;
		fileModel.UsageCount = mediaItem.UsageCount;
		fileModel.Exists = mediaItem.IsExists;
		fileModel.HealthStatus = mediaItem.HealthStatus;
		fileModel.ErrorMessage = mediaItem.ErrorMessage;
		fileModel.FileSize = mediaItem.FileSize;
		fileModel.Resolution = new ComparableSize(mediaItem.Width, mediaItem.Height);
		fileModel.Duration = mediaItem.VideoFile?.Duration;
		fileModel.ThumbnailTime = mediaItem.VideoFile?.ThumbnailTime;
		fileModel.ThumbnailPage = mediaItem.PdfFile?.ThumbnailPage;
		fileModel.ThumbnailEntry = mediaItem.ArchiveFile?.ThumbnailEntry;
		fileModel.TakenTime = mediaItem.TakenTime;
		fileModel.CameraMake = mediaItem.CameraMake;
		fileModel.CameraModel = mediaItem.CameraModel;
		fileModel.LensModel = mediaItem.LensModel;
		fileModel.CreationTime = mediaItem.CreationTime;
		fileModel.ModifiedTime = mediaItem.ModifiedTime;
		fileModel.LastAccessTime = mediaItem.LastAccessTime;
		fileModel.RegisteredTime = mediaItem.RegisteredTime;
		fileModel.Location = mediaItem.Latitude is { } lat && mediaItem.Longitude is { } lon
			? this._locationFactory.Create(lat, lon, mediaItem.Altitude)
			: null;
		if (includeTags) {
			fileModel.Tags = [.. mediaItem.MediaItemTags.Select(mft => this._tagsManager.Tags.FirstOrDefault(t => t.TagId == mft.TagId)).OfType<ITagModel>()];
		}
		fileModel.Metadata = mediaItem.Metadata;
		fileModel.AdditionalInfo = mediaItem.AdditionalInfo;
		this.ApplyMediaTypeSpecificProperties(fileModel, mediaItem);
	}

	IMediaItemOperator IMediaItemFactory.CreateMediaItemOperator() {
		return this.CreateMediaItemOperator();
	}

	IMediaItemModel IMediaItemFactory.CreateMediaItemModelFromRecord(MediaItem MediaItem) {
		return this.CreateMediaItemModelFromRecord(MediaItem);
	}

	IMediaItemViewModel IMediaItemFactory.CreateMediaItemViewModel(IMediaItemModel fileModel) {
		return this.CreateMediaItemViewModel((TFileModel)fileModel);
	}

	IThumbnailPickerViewModel IMediaItemFactory.CreateThumbnailPickerViewModel() {
		return this.CreateThumbnailPickerViewModel();
	}

	IExecutionProgramObjectModel IMediaItemFactory.CreateExecutionProgramObjectModel() {
		return this.CreateExecutionProgramObjectModel();
	}

	public IExecutionProgramConfigViewModel CreateExecutionProgramConfigViewModel(IExecutionProgramObjectModel model) {
		return this.CreateExecutionProgramConfigViewModel((TExecutionProgramObjectModel)model);
	}
}