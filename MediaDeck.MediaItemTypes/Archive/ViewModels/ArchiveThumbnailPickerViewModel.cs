using System.IO.Compression;
using System.Threading;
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

/// <summary>
/// アーカイブメディアアイテムのサムネイルピッカー ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ArchiveThumbnailPickerViewModel : BaseThumbnailPickerViewModel<BaseThumbnailPickerModel> {
	private readonly ArchiveMediaItemOperator _ArchiveMediaItemOperator;
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly ILogger<ArchiveThumbnailPickerViewModel> _logger;

	private readonly ObservableList<string> _entries = [];

	/// <summary>
	/// <see cref="ArchiveThumbnailPickerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="thumbnailPickerModel">サムネイルピッカーモデル。</param>
	/// <param name="PdfMediaItemOperator">アーカイブメディアアイテム操作クラス。</param>
	/// <param name="mediaItemTypeService">メディアアイテム種別サービス。</param>
	/// <param name="logger">ロガー。</param>
	/// <param name="filePickerService">ファイル選択サービス。</param>
	/// <param name="config">アプリケーション設定モデル。</param>
	public ArchiveThumbnailPickerViewModel(BaseThumbnailPickerModel thumbnailPickerModel, ArchiveMediaItemOperator PdfMediaItemOperator, IMediaItemTypeService mediaItemTypeService, ILogger<ArchiveThumbnailPickerViewModel> logger, IFilePickerService filePickerService, ConfigModel config) : base(thumbnailPickerModel, filePickerService, config) {
		this._ArchiveMediaItemOperator = PdfMediaItemOperator;
		this._mediaItemTypeService = mediaItemTypeService;
		this._logger = logger;
		this.FileName = new BindableReactiveProperty<string?>().AddTo(this.CompositeDisposable);
		this.SelectedEntry = new BindableReactiveProperty<string?>().AddTo(this.CompositeDisposable);
		this.EntryCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.HasEntries = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.Entries = this._entries.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		this.SelectedEntry.SubscribeAwait(async (x, ct) => {
			if (x is null) {
				this.FileName.Value = null;
			} else {
				this.FileName.Value = x;
				await this.RunBusyAsync(() => this.RecreateThumbnailCoreAsync(x, ct));
			}
		}, AwaitOperation.Switch).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 指定されたアーカイブ内のエントリ名を取得します。
	/// </summary>
	public BindableReactiveProperty<string?> FileName {
		get;
	}

	/// <summary>
	/// アーカイブ内の画像エントリ一覧を取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<string> Entries {
		get;
	}

	/// <summary>
	/// 一覧で選択されているエントリ名を取得します。
	/// </summary>
	public BindableReactiveProperty<string?> SelectedEntry {
		get;
	}

	/// <summary>
	/// アーカイブ内の画像エントリ件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> EntryCount {
		get;
	}

	/// <summary>
	/// 画像エントリが 1 件以上存在するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasEntries {
		get;
	}

	/// <inheritdoc />
	public override async Task RecreateThumbnailAsync() {
		if (this.targetFileViewModel is null) {
			return;
		}
		if (this.FileName.Value is not { } fileName) {
			this.SetCandidateThumbnails(null);
			return;
		}

		await this.RecreateThumbnailCoreAsync(fileName, CancellationToken.None);
	}

	/// <summary>
	/// 指定されたアーカイブ内エントリからサムネイル候補を生成します。
	/// 処理完了時にキャンセルまたは選択変更が発生していた場合は結果を破棄します。
	/// </summary>
	/// <param name="fileName">アーカイブ内の画像エントリ名。</param>
	/// <param name="cancellationToken">キャンセル用トークン。</param>
	private async Task RecreateThumbnailCoreAsync(string fileName, CancellationToken cancellationToken) {
		if (this.targetFileViewModel is null || cancellationToken.IsCancellationRequested) {
			return;
		}

		var filePath = this.targetFileViewModel.FileModel.FilePath;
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
			}, cancellationToken);
			if (cancellationToken.IsCancellationRequested || !string.Equals(this.FileName.Value, fileName, StringComparison.Ordinal)) {
				return;
			}
			this.SetCandidateThumbnails(result?.Small, result?.Large);
		} catch (OperationCanceledException) {
			return;
		} catch (Exception ex) {
			this._logger.LogError(ex, "Failed to recreate archive thumbnail for file {FilePath} at entry {EntryName}", this.targetFileViewModel.FilePath, fileName);
			if (!cancellationToken.IsCancellationRequested && string.Equals(this.FileName.Value, fileName, StringComparison.Ordinal)) {
				this.SetCandidateThumbnails(null);
				this.HasError.Value = true;
			}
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
		this.EntryCount.Value = entries.Count;
		this.HasEntries.Value = entries.Count > 0;
	}
}