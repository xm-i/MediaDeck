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
				await this.RunBusyAsync(this.RecreateThumbnailAsync);
			} else {
				this.SetCandidateThumbnails(null);
			}
		}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);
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

	public override async Task RecreateThumbnailAsync() {
		if (this.SelectedItem.Value == null) {
			this.SetCandidateThumbnails(null);
			return;
		}

		var fileModel = this.SelectedItem.Value.FileModel;
		var createLarge = this._config.ThumbnailConfig.CreateLargeThumbnail.Value;
		var largeMaxSize = (uint)this._config.ThumbnailConfig.LargeThumbnailSize.Value;
		var (smallBytes, largeBytes) = await Task.Run(() => (
			this.thumbnailPickerModel.GetThumbnailBinary(fileModel),
			createLarge ? this.thumbnailPickerModel.GetLargeThumbnailBinary(fileModel, largeMaxSize) : null));
		this.SetCandidateThumbnails(smallBytes, largeBytes);
	}
}