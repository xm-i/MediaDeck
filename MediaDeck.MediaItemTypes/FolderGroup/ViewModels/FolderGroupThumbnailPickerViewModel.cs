using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.FolderGroup.Models;

namespace MediaDeck.MediaItemTypes.FolderGroup.ViewModels;

/// <summary>
/// フォルダグループのサムネイルピッカーViewModel
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class FolderGroupThumbnailPickerViewModel : BaseThumbnailPickerViewModel<FolderGroupThumbnailPickerModel> {
	private readonly Random _random;

	/// <summary>
	/// フォルダ内に、サムネイルのあるアイテムが 1 件以上あるかどうか。
	/// </summary>
	private readonly ReactiveProperty<bool> _hasItemsWithThumbnail;

	/// <summary>
	/// <see cref="FolderGroupThumbnailPickerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="thumbnailPickerModel">フォルダグループサムネイルピッカーモデル。</param>
	/// <param name="filePickerService">ファイル選択サービス。</param>
	/// <param name="config">アプリケーション設定モデル。</param>
	/// <param name="random">アイテムをランダムに選ぶときの乱数（省略時は共有の乱数）。</param>
	public FolderGroupThumbnailPickerViewModel(FolderGroupThumbnailPickerModel thumbnailPickerModel, IFilePickerService filePickerService, ConfigModel config, Random? random = null) : base(thumbnailPickerModel, filePickerService, config) {
		this._random = random ?? Random.Shared;
		this._hasItemsWithThumbnail = new ReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.SelectedItem = new BindableReactiveProperty<IMediaItemViewModel?>().AddTo(this.CompositeDisposable);
		this.ItemCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.HasItems = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		// UIスレッドへの同期を伴うビューリストを作成
		this.Items = this.thumbnailPickerModel.Items.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);

		this.SelectedItem.SubscribeAwait(async (x, ct) => {
			if (x != null) {
				await this.RunBusyAsync(() => this.RecreateThumbnailCoreAsync(x, ct));
			} else {
				this.SetCandidateThumbnails(null);
			}
		}, AwaitOperation.Switch).AddTo(this.CompositeDisposable);
		this.RandomThumbnailCommand = this.IsBusy
			.CombineLatest(this._hasItemsWithThumbnail, (isBusy, hasItems) => !isBusy && hasItems)
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.RandomThumbnailCommand.SubscribeAwait(async (_, _) => await this.RunBusyAsync(this.SelectRandomItemAsync), AwaitOperation.Sequential).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// WinUIバインディング用のアイテムリスト
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<IMediaItemViewModel> Items {
		get;
	}

	/// <summary>
	/// 選択されたアイテム
	/// </summary>
	public BindableReactiveProperty<IMediaItemViewModel?> SelectedItem {
		get;
	}

	/// <summary>
	/// フォルダ内のアイテム件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> ItemCount {
		get;
	}

	/// <summary>
	/// フォルダ内にアイテムが 1 件以上存在するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasItems {
		get;
	}

	/// <summary>
	/// フォルダ内のアイテムをランダムに選び、候補サムネイルを作るコマンドを取得します。サムネイルのあるアイテムがない場合は実行できません。
	/// </summary>
	public ReactiveCommand RandomThumbnailCommand {
		get;
	}

	/// <inheritdoc />
	public override async Task LoadAsync(IMediaItemViewModel fileViewModel) {
		await base.LoadAsync(fileViewModel);
		await this.thumbnailPickerModel.LoadItemsInFolderAsync(fileViewModel.FilePath);
		this.ItemCount.Value = this.thumbnailPickerModel.Items.Count;
		this.HasItems.Value = this.thumbnailPickerModel.Items.Count > 0;
		this._hasItemsWithThumbnail.Value = this.thumbnailPickerModel.Items.Any(x => x.FileModel.ThumbnailFilePath != null);
	}

	/// <inheritdoc />
	public override async Task RecreateThumbnailAsync() {
		if (this.SelectedItem.Value is not { } selectedItem) {
			this.SetCandidateThumbnails(null);
			return;
		}

		await this.RecreateThumbnailCoreAsync(selectedItem, CancellationToken.None);
	}

	/// <summary>
	/// 一覧のアイテムをランダムに選びます。候補サムネイルは、選択の変化を受けて作られます。
	/// サムネイルのないアイテムは使えないため選ばず、ほかにアイテムがあれば、今選ばれているもの（まだ選んでいなければ、今のサムネイルのもの）も選びません。
	/// </summary>
	private async Task SelectRandomItemAsync() {
		var selected = this.SelectedItem.Value;
		IMediaItemViewModel[] candidates = [.. this.thumbnailPickerModel.Items.Where(x => x.FileModel.ThumbnailFilePath != null)];
		var current = selected ?? this.FindRecordedItem(candidates);
		if (this._random.NextOther(candidates, x => ReferenceEquals(x, current)) is not { } item) {
			return;
		}
		if (!ReferenceEquals(item, selected)) {
			this.SelectedItem.Value = item;
			return;
		}
		// アイテムが 1 件だけで選択が変わらないときも候補を作る
		await this.RecreateThumbnailAsync();
	}

	/// <summary>
	/// 今のサムネイルに使っているアイテムを探します。
	/// </summary>
	/// <param name="items">フォルダ内のアイテムの一覧。</param>
	/// <returns>見つかったアイテム。記録がない場合や見つからない場合は null。</returns>
	private IMediaItemViewModel? FindRecordedItem(IEnumerable<IMediaItemViewModel> items) {
		return this.targetFileViewModel is { FileModel.ThumbnailItemPath: { Length: > 0 } recorded } target
			? FolderGroupThumbnailPickerModel.FindItemByThumbnailItemPath(items, target.FilePath, recorded)
			: null;
	}

	/// <summary>
	/// 指定された選択アイテムからサムネイル候補を生成します。
	/// 処理完了時にキャンセルまたは選択変更が発生していた場合は結果を破棄します。
	/// </summary>
	/// <param name="selectedItem">選択されたアイテム。</param>
	/// <param name="cancellationToken">キャンセル用トークン。</param>
	private async Task RecreateThumbnailCoreAsync(IMediaItemViewModel selectedItem, CancellationToken cancellationToken) {
		if (cancellationToken.IsCancellationRequested) {
			return;
		}

		var fileModel = selectedItem.FileModel;
		var size = new ThumbnailGenerationSize(
			this._config.ThumbnailConfig.ThumbnailSize.Value,
			this._config.ThumbnailConfig.CreateLargeThumbnail.Value ? this._config.ThumbnailConfig.LargeThumbnailSize.Value : null);
		try {
			var thumbnails = await Task.Run(() => this.thumbnailPickerModel.CreateThumbnails(fileModel, size), cancellationToken);
			if (cancellationToken.IsCancellationRequested || !ReferenceEquals(this.SelectedItem.Value, selectedItem)) {
				return;
			}
			// サイズ変更などで同じアイテムから作り直せるよう、選んだアイテムを記録する
			var thumbnailItemPath = this.targetFileViewModel is { } target
				? FolderGroupThumbnailPickerModel.GetThumbnailItemPath(target.FilePath, selectedItem.FilePath)
				: null;
			this.SetCandidateThumbnails(thumbnails?.Small, thumbnails?.Large, thumbnailItemPath: thumbnailItemPath);
		} catch (OperationCanceledException) {
			return;
		}
	}
}