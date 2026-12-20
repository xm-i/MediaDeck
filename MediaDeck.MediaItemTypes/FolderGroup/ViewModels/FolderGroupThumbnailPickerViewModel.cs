using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.FolderGroup.Models;

namespace MediaDeck.MediaItemTypes.FolderGroup.ViewModels;

/// <summary>
/// フォルダグループのサムネイルピッカーViewModel
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class FolderGroupThumbnailPickerViewModel : BaseThumbnailPickerViewModel<FolderGroupThumbnailPickerModel> {
	/// <summary>
	/// <see cref="FolderGroupThumbnailPickerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="thumbnailPickerModel">フォルダグループサムネイルピッカーモデル。</param>
	/// <param name="filePickerService">ファイル選択サービス。</param>
	/// <param name="config">アプリケーション設定モデル。</param>
	public FolderGroupThumbnailPickerViewModel(FolderGroupThumbnailPickerModel thumbnailPickerModel, IFilePickerService filePickerService, ConfigModel config) : base(thumbnailPickerModel, filePickerService, config) {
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

	/// <inheritdoc />
	public override async Task LoadAsync(IMediaItemViewModel fileViewModel) {
		await base.LoadAsync(fileViewModel);
		await this.thumbnailPickerModel.LoadItemsInFolderAsync(fileViewModel.FilePath);
		this.ItemCount.Value = this.thumbnailPickerModel.Items.Count;
		this.HasItems.Value = this.thumbnailPickerModel.Items.Count > 0;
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
		var createLarge = this._config.ThumbnailConfig.CreateLargeThumbnail.Value;
		var largeMaxSize = (uint)this._config.ThumbnailConfig.LargeThumbnailSize.Value;
		try {
			var (smallBytes, largeBytes) = await Task.Run(() => (
				this.thumbnailPickerModel.GetThumbnailBinary(fileModel),
				createLarge ? this.thumbnailPickerModel.GetLargeThumbnailBinary(fileModel, largeMaxSize) : null), cancellationToken);
			if (cancellationToken.IsCancellationRequested || !ReferenceEquals(this.SelectedItem.Value, selectedItem)) {
				return;
			}
			// サイズ変更などで同じアイテムから作り直せるよう、選んだアイテムを記録する
			var thumbnailItemPath = this.targetFileViewModel is { } target
				? FolderGroupThumbnailPickerModel.GetThumbnailItemPath(target.FilePath, selectedItem.FilePath)
				: null;
			this.SetCandidateThumbnails(smallBytes, largeBytes, thumbnailItemPath: thumbnailItemPath);
		} catch (OperationCanceledException) {
			return;
		}
	}
}