using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.MediaItemTypes.Base.ViewModels;
using MediaDeck.MediaItemTypes.Pdf.Models;

namespace MediaDeck.MediaItemTypes.Pdf.ViewModels;

/// <summary>
/// PDF 用の一括サムネイル再生成設定ViewModel。抽出するページ番号を指定可能。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class PdfBulkThumbnailConfigViewModel : BulkThumbnailConfigViewModelBase {
	/// <summary>
	/// <see cref="PdfBulkThumbnailConfigViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public PdfBulkThumbnailConfigViewModel() : base(MediaType.Pdf) {
		this.PageNumber.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 対象ページ番号 (1 始まり)。
	/// </summary>
	public BindableReactiveProperty<int> PageNumber {
		get;
	} = new(1);

	/// <inheritdoc />
	public override ThumbnailRegenerationSettings CreateSettings() {
		return new PdfThumbnailRegenerationSettings(this.PageNumber.Value);
	}

	/// <inheritdoc />
	public override void ApplySettings(ThumbnailRegenerationSettings settings) {
		if (settings is PdfThumbnailRegenerationSettings pdf) {
			this.PageNumber.Value = pdf.PageNumber;
		}
	}
}