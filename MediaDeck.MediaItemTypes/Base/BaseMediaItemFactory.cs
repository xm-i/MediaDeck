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


	protected void SetModelProperties(TFileModel fileModel, MediaItem MediaItem) {
		fileModel.DirectoryPath = MediaItem.DirectoryPath;
		fileModel.ThumbnailSize = MediaItem.ThumbnailSize;
		if (MediaItem.ThumbnailFileName != null) {
			fileModel.ThumbnailFilePath = Path.Combine(this._config.PathConfig.ThumbnailFolderPath.Value, MediaItem.ThumbnailSize.ToString(), MediaItem.ThumbnailFileName);
		}
		fileModel.LargeThumbnailSize = MediaItem.LargeThumbnailSize;
		if (MediaItem.ThumbnailFileName != null && MediaItem.LargeThumbnailSize is { } largeSize) {
			fileModel.LargeThumbnailFilePath = Path.Combine(
				this._config.PathConfig.ThumbnailFolderPath.Value,
				FilePathConstants.LargeThumbnailFolderName,
				largeSize.ToString(),
				MediaItem.ThumbnailFileName);
		}
		fileModel.Rate = MediaItem.Rate;
		fileModel.Description = MediaItem.Description;
		fileModel.UsageCount = MediaItem.UsageCount;
		fileModel.Exists = MediaItem.IsExists;
		fileModel.FileSize = MediaItem.FileSize;
		fileModel.Resolution = new ComparableSize(MediaItem.Width, MediaItem.Height);
		fileModel.Duration = MediaItem.VideoFile?.Duration;
		fileModel.TakenTime = MediaItem.TakenTime;
		fileModel.CameraMake = MediaItem.CameraMake;
		fileModel.CameraModel = MediaItem.CameraModel;
		fileModel.LensModel = MediaItem.LensModel;
		fileModel.CreationTime = MediaItem.CreationTime;
		fileModel.ModifiedTime = MediaItem.ModifiedTime;
		fileModel.LastAccessTime = MediaItem.LastAccessTime;
		fileModel.RegisteredTime = MediaItem.RegisteredTime;
		if (MediaItem.Latitude is { } lat && MediaItem.Longitude is { } lon) {
			fileModel.Location = this._locationFactory.Create(lat, lon, MediaItem.Altitude);
		}
		fileModel.Tags = [.. MediaItem.MediaItemTags.Select(mft => this._tagsManager.Tags.FirstOrDefault(t => t.TagId == mft.TagId)).OfType<ITagModel>()];
		fileModel.Metadata = MediaItem.Metadata;
		fileModel.AdditionalInfo = MediaItem.AdditionalInfo;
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