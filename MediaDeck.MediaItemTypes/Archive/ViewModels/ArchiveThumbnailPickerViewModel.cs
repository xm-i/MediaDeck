using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Common.Extensions;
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
	private readonly Random _random;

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
	/// <param name="random">画像をランダムに選ぶときの乱数（省略時は共有の乱数）。</param>
	public ArchiveThumbnailPickerViewModel(BaseThumbnailPickerModel thumbnailPickerModel, ArchiveMediaItemOperator PdfMediaItemOperator, IMediaItemTypeService mediaItemTypeService, ILogger<ArchiveThumbnailPickerViewModel> logger, IFilePickerService filePickerService, ConfigModel config, Random? random = null) : base(thumbnailPickerModel, filePickerService, config) {
		this._ArchiveMediaItemOperator = PdfMediaItemOperator;
		this._mediaItemTypeService = mediaItemTypeService;
		this._logger = logger;
		this._random = random ?? Random.Shared;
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
		this.RandomThumbnailCommand = this.IsBusy
			.CombineLatest(this.HasEntries, (isBusy, hasEntries) => !isBusy && hasEntries)
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.RandomThumbnailCommand.SubscribeAwait(async (_, _) => await this.RunBusyAsync(this.SelectRandomEntryAsync), AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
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

	/// <summary>
	/// アーカイブ内の画像をランダムに選び、候補サムネイルを作るコマンドを取得します。画像がない場合は実行できません。
	/// </summary>
	public ReactiveCommand RandomThumbnailCommand {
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
	/// 一覧の画像をランダムに選びます。候補サムネイルは、選択の変化を受けて作られます。ほかに画像があれば、今選ばれているものは選びません。
	/// </summary>
	private async Task SelectRandomEntryAsync() {
		var selected = this.SelectedEntry.Value;
		if (this._random.NextOther(this._entries, x => string.Equals(x, selected, StringComparison.Ordinal)) is not { } entry) {
			return;
		}
		if (!string.Equals(entry, selected, StringComparison.Ordinal)) {
			this.SelectedEntry.Value = entry;
			return;
		}
		// 画像が 1 件だけで選択が変わらないときも候補を作る。入力欄で名前を書き換えていた場合は元に戻す
		this.FileName.Value = entry;
		await this.RecreateThumbnailAsync();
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
				using var archive = ArchiveFileReader.Open(filePath);
				if (!archive.Contains(fileName)) {
					return (ThumbnailGenerationResult?)null;
				}
				return this._ArchiveMediaItemOperator.CreateThumbnails(archive, thumbSize, largeMaxSize, fileName);
			}, cancellationToken);
			if (cancellationToken.IsCancellationRequested || !string.Equals(this.FileName.Value, fileName, StringComparison.Ordinal)) {
				return;
			}
			this.SetCandidateThumbnails(result?.Small, result?.Large, thumbnailEntry: fileName);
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

	/// <summary>
	/// 対象のアーカイブの画像エントリを読み込み、記録済みのサムネイルのエントリがあればそれを選んだ状態にします。
	/// </summary>
	/// <param name="fileViewModel">対象メディアアイテムの ViewModel。</param>
	public override async Task LoadAsync(IMediaItemViewModel fileViewModel) {
		await base.LoadAsync(fileViewModel);
		var filePath = fileViewModel.FileModel.FilePath;
		var entries = await Task.Run(() => {
			using var archive = ArchiveFileReader.Open(filePath);
			return archive.GetEntryNames(x => this._mediaItemTypeService.IsTargetPath(x, MediaType.Image));
		});
		this._entries.Clear();
		this._entries.AddRange(entries);
		this.EntryCount.Value = entries.Count;
		this.HasEntries.Value = entries.Count > 0;
		this.SelectedEntry.Value = FindInitialEntry(entries, fileViewModel.FileModel.ThumbnailEntry);
	}

	/// <summary>
	/// ピッカーを開いたときに選ぶエントリを求めます。記録済みのエントリが一覧にあればそれを返し、
	/// 記録がない場合や、アーカイブの中身が変わって見つからない場合は何も選びません。
	/// </summary>
	/// <param name="entries">画像エントリの一覧。</param>
	/// <param name="thumbnailEntry">記録済みのサムネイルのエントリ名。ない場合は null。</param>
	/// <returns>選ぶエントリ名。選ばない場合は null。</returns>
	public static string? FindInitialEntry(IReadOnlyList<string> entries, string? thumbnailEntry) {
		ArgumentNullException.ThrowIfNull(entries);
		if (thumbnailEntry is null) {
			return null;
		}
		return entries.FirstOrDefault(x => string.Equals(x, thumbnailEntry, StringComparison.Ordinal));
	}
}