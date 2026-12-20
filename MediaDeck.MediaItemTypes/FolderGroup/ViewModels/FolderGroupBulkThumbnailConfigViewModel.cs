using System.Threading;
using System.Threading.Tasks;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.FolderGroup.Models;

namespace MediaDeck.MediaItemTypes.FolderGroup.ViewModels;

/// <summary>
/// フォルダグループ用の一括サムネイル再生成設定ViewModel。
/// フォルダ内の N 番目のアイテムのサムネイルを代表として複製する。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class FolderGroupBulkThumbnailConfigViewModel : ViewModelBase, IBulkThumbnailConfigViewModel {
	private readonly FolderGroupThumbnailPickerModel _model;
	private readonly BaseThumbnailPickerModel _baseThumbnailPickerModel;
	private readonly IFilePathService _filePathService;
	private readonly ConfigModel _config;

	public FolderGroupBulkThumbnailConfigViewModel(FolderGroupThumbnailPickerModel model, BaseThumbnailPickerModel baseThumbnailPickerModel, IFilePathService filePathService, ConfigModel config) {
		this._model = model;
		this._baseThumbnailPickerModel = baseThumbnailPickerModel;
		this._filePathService = filePathService;
		this._config = config;
	}

	public MediaType MediaType {
		get;
	} = MediaType.FolderGroup;

	/// <summary>
	/// フォルダ内アイテムの何番目 (1 始まり) のサムネイルを使うか。
	/// </summary>
	public BindableReactiveProperty<int> ItemIndex {
		get;
	} = new(1);

	/// <summary>
	/// フォルダーグループはどのアイテムのサムネイルを使ったかを記録していないため、同じ方法では作り直しません。
	/// </summary>
	/// <param name="target">対象メディアアイテム ViewModel。</param>
	/// <param name="cancellationToken">処理中断トークン。</param>
	/// <returns>常に false。</returns>
	public Task<bool> ApplyCurrentMethodAsync(IMediaItemViewModel target, CancellationToken cancellationToken) {
		return Task.FromResult(false);
	}

	public async Task ApplyToAsync(IMediaItemViewModel target, CancellationToken cancellationToken) {
		cancellationToken.ThrowIfCancellationRequested();
		await this._model.LoadItemsInFolderAsync(target.FilePath);
		cancellationToken.ThrowIfCancellationRequested();
		if (this._model.Items.Count == 0) {
			return;
		}
		var index = Math.Clamp(this.ItemIndex.Value - 1, 0, this._model.Items.Count - 1);
		var representative = this._model.Items[index];
		var createLarge = this._config.ThumbnailConfig.CreateLargeThumbnail.Value;
		var largeMaxSize = (uint)this._config.ThumbnailConfig.LargeThumbnailSize.Value;
		// サムネイルの読み込みと大きいサムネイルの生成（ImageMagick）は重いため、UI スレッドを止めないようバックグラウンドで行う
		var (bytes, largeBytes) = await Task.Run(() => {
			var small = this._model.GetThumbnailBinary(representative.FileModel);
			var large = small != null && createLarge
				? this._model.GetLargeThumbnailBinary(representative.FileModel, largeMaxSize)
				: null;
			return (small, large);
		}, cancellationToken);
		if (bytes is null) {
			return;
		}
		int? largeSize = largeBytes != null ? (int)largeMaxSize : null;
		cancellationToken.ThrowIfCancellationRequested();
		await this._baseThumbnailPickerModel.UpdateThumbnailAsync(
			target.FileModel,
			bytes,
			this._config.ThumbnailConfig.ThumbnailSize.Value,
			largeBytes,
			largeSize);
		target.RefreshThumbnail();
	}
}