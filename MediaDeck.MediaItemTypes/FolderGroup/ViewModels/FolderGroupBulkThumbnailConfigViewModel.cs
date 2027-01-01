using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.FolderGroup.Models;

namespace MediaDeck.MediaItemTypes.FolderGroup.ViewModels;

/// <summary>
/// フォルダグループ用の一括サムネイル再生成設定ViewModel。
/// フォルダ内の N 番目か、ランダムに選んだアイテムのサムネイルを代表として複製する。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class FolderGroupBulkThumbnailConfigViewModel : BulkThumbnailConfigViewModelBase {
	/// <summary>
	/// <see cref="FolderGroupBulkThumbnailConfigViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FolderGroupBulkThumbnailConfigViewModel() : base(MediaType.FolderGroup) {
		this.ItemIndex.AddTo(this.CompositeDisposable);
		this.IsRandom.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// フォルダ内アイテムの何番目 (1 始まり) のサムネイルを使うか。
	/// </summary>
	public BindableReactiveProperty<int> ItemIndex {
		get;
	} = new(1);

	/// <summary>
	/// 番号を使わず、フォルダグループごとにランダムに選んだアイテムのサムネイルを使うかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsRandom {
		get;
	} = new(false);

	/// <inheritdoc />
	public override ThumbnailRegenerationSettings CreateSettings() {
		return new FolderGroupThumbnailRegenerationSettings(this.ItemIndex.Value, this.IsRandom.Value);
	}

	/// <inheritdoc />
	public override void ApplySettings(ThumbnailRegenerationSettings settings) {
		if (settings is FolderGroupThumbnailRegenerationSettings folderGroup) {
			this.ItemIndex.Value = folderGroup.ItemIndex;
			this.IsRandom.Value = folderGroup.IsRandom;
		}
	}
}