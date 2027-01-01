using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Archive.Models;
using MediaDeck.MediaItemTypes.Base.ViewModels;

namespace MediaDeck.MediaItemTypes.Archive.ViewModels;

/// <summary>
/// アーカイブ用の一括サムネイル再生成設定ViewModel。
/// 各アーカイブの "対象画像 N 番目" か、ランダムに選んだ画像を代表画像として用いる。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class ArchiveBulkThumbnailConfigViewModel : BulkThumbnailConfigViewModelBase {
	/// <summary>
	/// <see cref="ArchiveBulkThumbnailConfigViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ArchiveBulkThumbnailConfigViewModel() : base(MediaType.Archive) {
		this.EntryIndex.AddTo(this.CompositeDisposable);
		this.IsRandom.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// アーカイブ内の画像エントリのうち、何番目 (1始まり) を代表画像とするか。
	/// </summary>
	public BindableReactiveProperty<int> EntryIndex {
		get;
	} = new(1);

	/// <summary>
	/// 番号を使わず、アーカイブごとにランダムに選んだ画像を代表画像とするかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsRandom {
		get;
	} = new(false);

	/// <inheritdoc />
	public override ThumbnailRegenerationSettings CreateSettings() {
		return new ArchiveThumbnailRegenerationSettings(this.EntryIndex.Value, this.IsRandom.Value);
	}

	/// <inheritdoc />
	public override void ApplySettings(ThumbnailRegenerationSettings settings) {
		if (settings is ArchiveThumbnailRegenerationSettings archive) {
			this.EntryIndex.Value = archive.EntryIndex;
			this.IsRandom.Value = archive.IsRandom;
		}
	}
}