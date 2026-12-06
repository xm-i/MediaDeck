using System.IO.Compression;
using System.Threading.Tasks;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using Microsoft.Extensions.Logging;

namespace MediaDeck.MediaItemTypes.Archive.ViewModels;

[Inject(InjectServiceLifetime.Transient)]
public class ArchiveThumbnailPickerViewModel : BaseThumbnailPickerViewModel<BaseThumbnailPickerModel> {
	private readonly ArchiveMediaItemOperator _ArchiveMediaItemOperator;
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly ILogger<ArchiveThumbnailPickerViewModel> _logger;

	private readonly ObservableList<string> _entries = [];

	public ArchiveThumbnailPickerViewModel(BaseThumbnailPickerModel thumbnailPickerModel, ArchiveMediaItemOperator PdfMediaItemOperator, IMediaItemTypeService mediaItemTypeService, ILogger<ArchiveThumbnailPickerViewModel> logger, IFilePickerService filePickerService, ConfigModel config) : base(thumbnailPickerModel, filePickerService, config) {
		this._ArchiveMediaItemOperator = PdfMediaItemOperator;
		this._mediaItemTypeService = mediaItemTypeService;
		this._logger = logger;
		this.Entries = this._entries.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		this.SelectedEntry.SubscribeAwait(async (x, ct) => {
			if (x is null) {
				this.FileName.Value = null;
			} else {
				this.FileName.Value = x;
				await this.RecreateThumbnailAsync();
			}
		}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);
	}

	public BindableReactiveProperty<string?> FileName {
		get;
	} = new();

	public INotifyCollectionChangedSynchronizedViewList<string> Entries {
		get;
	}

	public BindableReactiveProperty<string?> SelectedEntry {
		get;
	} = new();

	public override async Task RecreateThumbnailAsync() {
		if (this.targetFileViewModel is null) {
			return;
		}
		if (this.FileName.Value is null) {
			this.CandidateThumbnail.Value = null;
			this.candidateLargeThumbnail = null;
			return;
		}

		var filePath = this.targetFileViewModel.FileModel.FilePath;
		var fileName = this.FileName.Value;
		var thumbSize = (uint)this._config.ThumbnailConfig.ThumbnailSize.Value;
		uint? largeMaxSize = this._config.ThumbnailConfig.CreateLargeThumbnail.Value
			? (uint)this._config.ThumbnailConfig.LargeThumbnailSize.Value
			: null;

		try {
			var result = await Task.Run(() => {
				using var archive = ZipFile.OpenRead(filePath);
				if (!archive.Entries.Any(x => x.FullName == fileName)) {
					return (ThumbnailGenerationResult?)null;
				}
				return this._ArchiveMediaItemOperator.CreateThumbnails(archive, thumbSize, largeMaxSize, fileName);
			});
			this.CandidateThumbnail.Value = result?.Small;
			this.candidateLargeThumbnail = result?.Large;
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to recreate archive thumbnail for file {FilePath} at entry {EntryName}", this.targetFileViewModel.FilePath, fileName);
			this.CandidateThumbnail.Value = null;
			this.candidateLargeThumbnail = null;
		}
	}

	public override async Task LoadAsync(IMediaItemViewModel fileViewModel) {
		await base.LoadAsync(fileViewModel);
		var filePath = fileViewModel.FileModel.FilePath;
		var entries = await Task.Run(() => {
			using var archive = ZipFile.OpenRead(filePath);
			return archive.Entries
				.Where(x => this._mediaItemTypeService.IsTargetPath(x.Name, MediaType.Image))
				.Select(x => x.FullName)
				.ToList();
		});
		this._entries.Clear();
		this._entries.AddRange(entries);
	}
}