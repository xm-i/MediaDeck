using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Interfaces.Primitives;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Services;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.Services;

/// <summary>
/// <see cref="MediaItemTypeService" /> のテストクラス。
/// </summary>
public class MediaItemTypeServiceTest {
	/// <summary>
	/// Unknown用のテストファクトリ。
	/// </summary>
	private static readonly TestMediaItemFactory UnknownMediaItemFactory = new(MediaType.Unknown, "unknown");

	/// <summary>
	/// Image用のテストファクトリ。
	/// </summary>
	private static readonly TestMediaItemFactory ImageMediaItemFactory = new(MediaType.Image, "image");

	/// <summary>
	/// Video用のテストファクトリ。
	/// </summary>
	private static readonly TestMediaItemFactory VideoMediaItemFactory = new(MediaType.Video, "video");

	/// <summary>
	/// Unknown用のテストプロバイダー。
	/// </summary>
	private static readonly TestMediaItemTypeProvider UnknownMediaItemProvider = new(MediaType.Unknown, "unknown");

	/// <summary>
	/// Image用のテストプロバイダー。
	/// </summary>
	private static readonly TestMediaItemTypeProvider ImageMediaItemProvider = new(MediaType.Image, "image");

	/// <summary>
	/// Video用のテストプロバイダー。
	/// </summary>
	private static readonly TestMediaItemTypeProvider VideoMediaItemProvider = new(MediaType.Video, "video");

	private readonly MediaItemTypeService _service;

	public MediaItemTypeServiceTest() {
		var factories = new[] { UnknownMediaItemFactory, ImageMediaItemFactory, VideoMediaItemFactory };
		var providers = new[] { UnknownMediaItemProvider, ImageMediaItemProvider, VideoMediaItemProvider };
		this._service = new MediaItemTypeService(factories, providers);
	}

	/// <summary>
	/// 画像ファイルのレコードから画像用モデルが生成されることを確認する。
	/// </summary>
	[Fact]
	public void CreateMediaItemModelFromRecord_UsesMatchingMediaItemType() {
		var MediaItem = CreateMediaItem(@"C:\media\sample.jpg");

		var result = this._service.CreateMediaItemModelFromRecord(MediaItem);

		var testFileModel = result.ShouldBeOfType<TestFileModel>();
		testFileModel.CreatedBy.ShouldBe("image");
	}

	/// <summary>
	/// 未登録の拡張子はUnknown用モデルにフォールバックすることを確認する。
	/// </summary>
	[Fact]
	public void CreateMediaItemModelFromRecord_FallsBackToUnknownWhenMediaTypeIsNotRegistered() {
		var MediaItem = CreateMediaItem(@"C:\media\sample.txt");

		var result = this._service.CreateMediaItemModelFromRecord(MediaItem);

		var testFileModel = result.ShouldBeOfType<TestFileModel>();
		testFileModel.CreatedBy.ShouldBe("unknown");
	}

	/// <summary>
	/// 既存モデルのインプレース更新が対応するメディアタイプのファクトリへ委譲されることを確認する。
	/// </summary>
	[Fact]
	public void UpdateMediaItemModelFromRecord_UsesMatchingMediaItemType() {
		var fileModel = new TestFileModel(MediaType.Image, @"C:\media\sample.jpg", "initial");
		var record = CreateMediaItem(@"C:\media\sample.jpg");

		this._service.UpdateMediaItemModelFromRecord(fileModel, record);

		fileModel.UpdatedBy.ShouldBe("image");
	}

	/// <summary>
	/// ファイルモデルのメディアタイプに対応するビューモデルが生成されることを確認する。
	/// </summary>
	[Fact]
	public void CreateMediaItemViewModel_UsesMatchingMediaItemType() {
		var fileModel = new TestFileModel(MediaType.Video, @"C:\media\sample.mp4", "input");

		var result = this._service.CreateMediaItemViewModel(fileModel);

		var testFileViewModel = result.ShouldBeOfType<TestFileViewModel>();
		testFileViewModel.CreatedBy.ShouldBe("video");
	}

	/// <summary>
	/// サムネイル関連のファクトリが対応するファイルタイプを使用することを確認する。
	/// </summary>
	[Fact]
	public void ThumbnailFactories_UseMatchingMediaItemType() {
		var fileViewModel = new TestFileViewModel(new TestFileModel(MediaType.Video, @"C:\media\sample.mp4", "input"), "input");

		var thumbnailPickerViewModel = this._service.CreateThumbnailPickerViewModel(fileViewModel);

		var testPickerVm = thumbnailPickerViewModel.ShouldBeOfType<TestThumbnailPickerViewModel>();
		testPickerVm.CreatedBy.ShouldBe("video");
	}

	/// <summary>
	/// 登録済みのすべてのファイルタイプからファイルオペレーターが生成されることを確認する。
	/// </summary>
	[Fact]
	public void CreateMediaItemOperators_ReturnsOperatorsForAllRegisteredMediaItemTypes() {
		var result = this._service.CreateMediaItemOperators();

		result.Length.ShouldBe(3);
		result.ShouldAllBe(x => x is TestFileOperator);
		result.Cast<TestFileOperator>().Select(x => x.CreatedBy).ToArray().ShouldBe(["unknown", "image", "video"]);
	}

	/// <summary>
	/// IncludeTablesが登録済みのすべてのファイルタイプに順番に委譲されることを確認する。
	/// </summary>
	[Fact]
	public void IncludeTables_AppliesAllRegisteredMediaItemTypes() {
		var MediaItems = new[] { CreateMediaItem(@"C:\media\base.dat") }.AsQueryable();

		var result = this._service.IncludeTables(MediaItems).ToList();

		result.Select(x => x.FilePath).ToArray()
			.ShouldBe([@"C:\media\base.dat",
				@"C:\included\unknown.dat",
				@"C:\included\image.dat",
				@"C:\included\video.dat"]);
	}

	[Fact]
	public void GetMediaItemType_ByPath_UsesMatchingType() {
		var result = this._service.GetMediaItemFactory(@"C:\media\sample.jpg");

		result.ShouldBeSameAs(ImageMediaItemFactory);
	}

	/// <summary>
	/// 対象の拡張子が付いた名前でも、フォルダーならフォルダーグループとして扱うことを確認する。
	/// </summary>
	[Fact]
	public void GetMediaItemType_ByPath_DirectoryWithTargetExtension_ReturnsFolderGroup() {
		var folderGroupFactory = new TestMediaItemFactory(MediaType.FolderGroup, "folderGroup");
		// 登録の順番に左右されないことを確かめるため、フォルダーグループを後ろに置く
		var service = new MediaItemTypeService(
			[UnknownMediaItemFactory, ImageMediaItemFactory, folderGroupFactory],
			[UnknownMediaItemProvider, ImageMediaItemProvider, new TestMediaItemTypeProvider(MediaType.FolderGroup, "folderGroup")]);
		var directory = Directory.CreateTempSubdirectory();
		try {
			var folderPath = directory.CreateSubdirectory("Backup.jpg").FullName;

			service.GetMediaItemFactory(folderPath).ShouldBeSameAs(folderGroupFactory);
			service.GetMediaItemFactory(Path.Combine(directory.FullName, "photo.jpg")).ShouldBeSameAs(ImageMediaItemFactory);
		} finally {
			directory.Delete(true);
		}
	}

	[Fact]
	public void GetMediaItemType_ByMediaItem_UsesItemTypeMapping() {
		var mediaItem = CreateMediaItem(@"C:\media\sample.mp4");

		var result = this._service.GetMediaItemFactory(mediaItem);

		result.ShouldBeSameAs(VideoMediaItemFactory);
	}

	[Theory]
	[InlineData(@"C:\media\sample.jpg", true)]
	[InlineData(@"C:\media\sample.mp4", true)]
	[InlineData(@"C:\media\sample.pdf", false)]
	public void IsTargetPath_ShouldReturnExpectedResult(string path, bool expected) {
		var result = this._service.IsTargetPath(path);

		result.ShouldBe(expected);
	}

	[Theory]
	[InlineData(@"C:\media\sample.jpg", MediaType.Image, true)]
	[InlineData(@"C:\media\sample.jpg", MediaType.Video, false)]
	[InlineData(@"C:\media\sample.mp4", MediaType.Video, true)]
	public void IsTargetPath_WithMediaType_ShouldReturnExpectedResult(string path, MediaType mediaType, bool expected) {
		var result = this._service.IsTargetPath(path, mediaType);

		result.ShouldBe(expected);
	}

	/// <summary>
	/// テスト用の <see cref="MediaItem" /> を生成する。
	/// </summary>
	/// <param name="filePath">ファイルパス。</param>
	/// <returns>生成した <see cref="MediaItem" />。</returns>
	private static MediaItem CreateMediaItem(string filePath) {
		var mediaType = Path.GetExtension(filePath).ToLowerInvariant() switch {
			".jpg" => MediaType.Image,
			".mp4" => MediaType.Video,
			_ => MediaType.Unknown
		};
		return new MediaItem { DirectoryPath = Path.GetDirectoryName(filePath) ?? string.Empty, FilePath = filePath, Description = string.Empty, MediaItemTags = new List<MediaItemTag>(), MediaType = mediaType, IsUnderFolderGroup = false };
	}

	private sealed class TestMediaItemFactory : IMediaItemFactory {
		public TestMediaItemFactory(MediaType mediaType, string createdBy) {
			this.MediaType = mediaType;
			this.CreatedBy = createdBy;
		}

		public MediaType MediaType {
			get;
		}

		public string CreatedBy {
			get;
		}

		public string? UpdatedBy {
			get;
			set;
		}

		public IMediaItemOperator CreateMediaItemOperator() {
			return new TestFileOperator(this.MediaType, this.CreatedBy);
		}

		public IMediaItemModel CreateMediaItemModelFromRecord(MediaItem MediaItem) {
			return new TestFileModel(this.MediaType, MediaItem.FilePath, this.CreatedBy);
		}

		public void UpdateMediaItemModelFromRecord(IMediaItemModel fileModel, MediaItem mediaItem) {
			if (fileModel is TestFileModel testFileModel) {
				testFileModel.UpdatedBy = this.CreatedBy;
			}
		}

		public IMediaItemViewModel CreateMediaItemViewModel(IMediaItemModel fileModel) {
			return new TestFileViewModel(fileModel, this.CreatedBy);
		}

		public IThumbnailPickerViewModel CreateThumbnailPickerViewModel() {
			return new TestThumbnailPickerViewModel(this.CreatedBy);
		}

		public IExecutionProgramObjectModel CreateExecutionProgramObjectModel() {
			return null!;
		}

		public IExecutionProgramConfigViewModel CreateExecutionProgramConfigViewModel(IExecutionProgramObjectModel model) {
			return null!;
		}

		public IBulkThumbnailConfigViewModel CreateBulkThumbnailConfigViewModel() {
			return new TestBulkThumbnailConfigViewModel(this.MediaType);
		}
	}

	private sealed class TestBulkThumbnailConfigViewModel : IBulkThumbnailConfigViewModel {
		public TestBulkThumbnailConfigViewModel(MediaType mediaType) {
			this.MediaType = mediaType;
		}

		public MediaType MediaType {
			get;
		}

		public MediaDeck.Composition.Objects.ThumbnailRegenerationSettings CreateSettings() {
			return new();
		}

		public void ApplySettings(MediaDeck.Composition.Objects.ThumbnailRegenerationSettings settings) {
		}
	}

	private sealed class TestMediaItemTypeProvider : IMediaItemTypeProvider {
		public TestMediaItemTypeProvider(MediaType mediaType, string createdBy) {
			this.MediaType = mediaType;
			this.CreatedBy = createdBy;
		}

		public MediaType MediaType {
			get;
		}

		public string CreatedBy {
			get;
		}

		public string? UpdatedBy {
			get;
			set;
		}

		public IQueryable<MediaItem> IncludeTables(IQueryable<MediaItem> MediaItems) {
			return MediaItems.Concat(new[] { CreateMediaItem($@"C:\included\{this.CreatedBy}.dat") }).AsQueryable();
		}

		public bool IsTargetPath(string path) {
			return this.MediaType switch {
				MediaType.Image => Path.GetExtension(path).Equals(".jpg", StringComparison.OrdinalIgnoreCase),
				MediaType.Video => Path.GetExtension(path).Equals(".mp4", StringComparison.OrdinalIgnoreCase),
				MediaType.FolderGroup => Directory.Exists(path),
				_ => false
			};
		}

		public MediaItemPathStatus GetPathStatus(string path) {
			return new(true, 0, DateTime.MinValue, DateTime.MinValue, DateTime.MinValue);
		}

		public Task ExecuteAsync(string filePath, IServiceProvider scopedServiceProvider, IExecutionProgramObjectModel? program = null, StartPosition? startPosition = null) {
			return Task.CompletedTask;
		}
	}

	private sealed class TestFileModel : ModelBase, IMediaItemModel {
		private readonly Subject<Unit> _changed = new();
		private readonly Subject<Unit> _thumbnailChanged = new();

		public TestFileModel(MediaType mediaType, string filePath, string createdBy) {
			this.MediaType = mediaType;
			this.FilePath = filePath;
			this.DirectoryPath = Path.GetDirectoryName(filePath) ?? string.Empty;
			this.CreatedBy = createdBy;
			this._changed.AddTo(this.CompositeDisposable);
			this._thumbnailChanged.AddTo(this.CompositeDisposable);
		}

		public Observable<Unit> Changed {
			get {
				return this._changed.AsObservable();
			}
		}

		public Observable<Unit> ThumbnailChanged {
			get {
				return this._thumbnailChanged.AsObservable();
			}
		}

		public MediaType MediaType {
			get;
		}

		public long Id {
			get;
		}

		public string FilePath {
			get;
		}

		public string DirectoryPath {
			get;
			set;
		}

		public string CreatedBy {
			get;
		}

		public string? UpdatedBy {
			get;
			set;
		}

		public string? ThumbnailFilePath {
			get;
			set;
		}

		public int ThumbnailSize {
			get;
			set;
		}

		public string? LargeThumbnailFilePath {
			get;
			set;
		}

		/// <summary>サムネイルを作り直した回数。</summary>
		public int ThumbnailRevision {
			get;
			set;
		}

		public int? LargeThumbnailSize {
			get;
			set;
		}

		public bool Exists {
			get;
			set;
		} = true;

		public FileHealthStatus HealthStatus {
			get;
			set;
		} = FileHealthStatus.Normal;

		public string? ErrorMessage {
			get;
			set;
		}

		public bool IsCloudOnly {
			get;
			set;
		}

		public ILocation? Location {
			get;
			set;
		}

		public List<ITagModel> Tags {
			get;
			set;
		} = [];

		public ComparableSize? Resolution {
			get;
			set;
		}

		public double? Duration {
			get;
			set;
		}

		public double? ThumbnailTime {
			get;
			set;
		}

		public double? ResumeTime {
			get;
			set;
		}

		public int? ThumbnailPage {
			get;
			set;
		}

		public string? ThumbnailEntry {
			get;
			set;
		}

		public bool IsAutoGeneratedThumbnail {
			get;
			set;
		}

		public string? ThumbnailItemPath {
			get;
			set;
		}

		public DateTime? TakenTime {
			get;
			set;
		}

		public string? CameraMake {
			get;
			set;
		}

		public string? CameraModel {
			get;
			set;
		}

		public string? LensModel {
			get;
			set;
		}

		public int Rate {
			get;
			set;
		}

		public bool IsFavorite {
			get;
			set;
		}

		public CustomPropertyValueSet? CustomPropertyValues {
			get;
			set;
		}

		public int UsageCount {
			get;
			set;
		}

		public string Description {
			get;
			set;
		} = string.Empty;

		public DateTime CreationTime {
			get;
			set;
		}

		public DateTime ModifiedTime {
			get;
			set;
		}

		public DateTime LastAccessTime {
			get;
			set;
		}

		public DateTime? LastViewedTime {
			get;
			set;
		}

		public DateTime RegisteredTime {
			get;
			set;
		}

		public long FileSize {
			get;
			set;
		}

		public int? FileCount {
			get;
			set;
		}

		public Task IncrementUsageCountAsync() {
			this.UsageCount++;
			return Task.CompletedTask;
		}

		public Task UpdateDescriptionAsync(string description) {
			this.Description = description;
			return Task.CompletedTask;
		}

		public Task ExecuteFileAsync() {
			return Task.CompletedTask;
		}

		public Task ExecuteFileAsync(IExecutionProgramObjectModel program) {
			return Task.CompletedTask;
		}

		public Task ExecuteFileAsync(IExecutionProgramObjectModel program, StartPosition startPosition) {
			return Task.CompletedTask;
		}

		public void NotifyChanged() {
			this._changed.OnNext(Unit.Default);
		}

		public void NotifyThumbnailChanged() {
			this._thumbnailChanged.OnNext(Unit.Default);
		}

	}

	private sealed class TestFileViewModel : ViewModelBase, IMediaItemViewModel {
		public TestFileViewModel(IMediaItemModel fileModel, string createdBy) {
			this.FileModel = fileModel;
			this.FilePath = fileModel.FilePath;
			this.ThumbnailFilePath = new BindableReactiveProperty<string>(fileModel.ThumbnailFilePath ?? string.Empty).AddTo(this.CompositeDisposable);
			this.LargeThumbnailFilePath = new BindableReactiveProperty<string?>(fileModel.LargeThumbnailFilePath).AddTo(this.CompositeDisposable);
			this.BestThumbnailFilePath = new BindableReactiveProperty<string>(fileModel.LargeThumbnailFilePath ?? fileModel.ThumbnailFilePath ?? string.Empty).AddTo(this.CompositeDisposable);
			this.IsMissingOverlayVisible = new BindableReactiveProperty<bool>(!fileModel.Exists).AddTo(this.CompositeDisposable);
			this.IsReadErrorOverlayVisible = new BindableReactiveProperty<bool>(fileModel.Exists && fileModel.HealthStatus == FileHealthStatus.ReadError).AddTo(this.CompositeDisposable);
			this.IsCloudOnlyMarkVisible = new BindableReactiveProperty<bool>(fileModel.IsCloudOnly).AddTo(this.CompositeDisposable);
			this.IsCloudOnlyPlaceholderVisible = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
			this.Resolution = new BindableReactiveProperty<MediaDeck.Composition.Objects.ComparableSize?>(fileModel.Resolution).AddTo(this.CompositeDisposable);
			this.FileSize = new BindableReactiveProperty<long>(fileModel.FileSize).AddTo(this.CompositeDisposable);
			this.CreationTime = new BindableReactiveProperty<DateTime>(fileModel.CreationTime).AddTo(this.CompositeDisposable);
			this.Rate = new BindableReactiveProperty<int>(fileModel.Rate).AddTo(this.CompositeDisposable);
			this.IsFavorite = new BindableReactiveProperty<bool>(fileModel.IsFavorite).AddTo(this.CompositeDisposable);
			this.Exists = fileModel.Exists;
			this.HealthStatus = fileModel.HealthStatus;
			this.ErrorMessage = fileModel.ErrorMessage;
			this.MediaType = fileModel.MediaType;
			this.Location = fileModel.Location;
			this.CreatedBy = createdBy;
		}

		public IMediaItemModel FileModel {
			get;
		}

		public string FilePath {
			get;
		}

		public BindableReactiveProperty<string> ThumbnailFilePath {
			get;
		}

		public BindableReactiveProperty<string?> LargeThumbnailFilePath {
			get;
		}

		public BindableReactiveProperty<string> BestThumbnailFilePath {
			get;
		}

		public bool Exists {
			get;
		}

		public FileHealthStatus HealthStatus {
			get;
		}

		public string? ErrorMessage {
			get;
		}

		public bool HasReadError {
			get {
				return this.HealthStatus == FileHealthStatus.ReadError;
			}
		}

		public bool ShowReadErrorOverlay {
			get {
				return this.Exists && this.HasReadError;
			}
		}

		public BindableReactiveProperty<bool> IsMissingOverlayVisible {
			get;
		}

		public BindableReactiveProperty<bool> IsReadErrorOverlayVisible {
			get;
		}

		public BindableReactiveProperty<bool> IsCloudOnlyMarkVisible {
			get;
		}

		public BindableReactiveProperty<bool> IsCloudOnlyPlaceholderVisible {
			get;
		}

		public BindableReactiveProperty<MediaDeck.Composition.Objects.ComparableSize?> Resolution {
			get;
		}

		public BindableReactiveProperty<long> FileSize {
			get;
		}

		public BindableReactiveProperty<DateTime> CreationTime {
			get;
		}

		public BindableReactiveProperty<int> Rate {
			get;
		}

		public BindableReactiveProperty<bool> IsFavorite {
			get;
		}

		public MediaType MediaType {
			get;
		}

		public ILocation? Location {
			get;
		}

		public string CreatedBy {
			get;
		}

		public string? UpdatedBy {
			get;
			set;
		}

		public Task ExecuteFileAsync() {
			return Task.CompletedTask;
		}

		public Task ExecuteFileAsync(IExecutionProgramObjectModel program) {
			return Task.CompletedTask;
		}

		public Task ExecuteFileAsync(IExecutionProgramObjectModel program, StartPosition startPosition) {
			return Task.CompletedTask;
		}

		public void RefreshThumbnail() {
		}
	}

	private sealed class TestThumbnailPickerViewModel : ViewModelBase, IThumbnailPickerViewModel {
		public TestThumbnailPickerViewModel(string createdBy) {
			this.CreatedBy = createdBy;
		}

		public ThumbnailDisplayArea? DisplayArea {
			get;
			set;
		}

		public BindableReactiveProperty<byte[]?> OriginalThumbnail {
			get;
		} = new((byte[]?)null);

		public BindableReactiveProperty<byte[]?> CandidateThumbnail {
			get;
		} = new((byte[]?)null);

		public BindableReactiveProperty<bool> IsBusy {
			get;
		} = new(false);

		public BindableReactiveProperty<bool> HasError {
			get;
		} = new(false);

		public BindableReactiveProperty<bool> IsSaved {
			get;
		} = new(false);

		public ReactiveCommand RecreateThumbnailCommand {
			get;
		} = new();

		public ReactiveCommand PickThumbnailFromFileCommand {
			get;
		} = new();

		public ReactiveCommand SaveCommand {
			get;
		} = new();

		public string CreatedBy {
			get;
		}

		public string? UpdatedBy {
			get;
			set;
		}

		public MediaType MediaType {
			get;
		} = MediaType.Unknown;

		public Task RecreateThumbnailAsync() {
			return Task.CompletedTask;
		}

		public Task SaveAsync() {
			return Task.CompletedTask;
		}

		public Task LoadAsync(IMediaItemViewModel fileViewModel) {
			return Task.CompletedTask;
		}
	}

	private sealed class TestFileOperator : IMediaItemOperator {
		public TestFileOperator(MediaType targetMediaType, string createdBy) {
			this.TargetMediaType = targetMediaType;
			this.CreatedBy = createdBy;
		}

		public MediaType TargetMediaType {
			get;
		}

		public string CreatedBy {
			get;
		}

		public string? UpdatedBy {
			get;
			set;
		}

		public Task<MediaItem?> RegisterMediaItemAsync(string filePath, CancellationToken cancellationToken = default) {
			return Task.FromResult<MediaItem?>(null);
		}

		public Task<MediaItem?> RegisterFallbackErrorItemAsync(string filePath, Exception error, CancellationToken cancellationToken = default) {
			return Task.FromResult<MediaItem?>(null);
		}

		public Task<MediaItem?> RegisterUnreadItemAsync(string filePath, CancellationToken cancellationToken = default) {
			return Task.FromResult<MediaItem?>(null);
		}

		public Task<MediaItem?> MarkDownloadFailedAsync(long mediaItemId, Exception error, CancellationToken cancellationToken = default) {
			return Task.FromResult<MediaItem?>(null);
		}

		public Task<MediaItem?> ReanalyzeMediaItemAsync(long mediaItemId, CancellationToken cancellationToken = default) {
			return Task.FromResult<MediaItem?>(null);
		}

		public Task<MediaItem?> MarkReadErrorAsync(long mediaItemId, string filePath, Exception error, CancellationToken cancellationToken = default) {
			return Task.FromResult<MediaItem?>(null);
		}

		public Task<MediaItem?> IncrementUsageCountAsync(long MediaItemId) {
			return Task.FromResult<MediaItem?>(null);
		}

		public Task<MediaItem?> UpdateDescriptionAsync(long MediaItemId, string description) {
			return Task.FromResult<MediaItem?>(null);
		}

		public Task UpdateMetadata(MediaItem mediaItem, CancellationToken cancellationToken = default) {
			return Task.CompletedTask;
		}
	}
}