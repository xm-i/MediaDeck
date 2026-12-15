using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.UI.Base.Views;

namespace MediaDeck.MediaItemTypes.UI.Pdf.Views;

/// <summary>
/// 詳細ビューアでの PDF プレビュー。300px サムネイルを即表示し、停止後に表示サイズへ合わせた大きいサムネイルへ差し替えます。
/// </summary>
public sealed partial class PdfDetailViewerPreviewControlView : PdfDetailViewerPreviewControlViewUserControl, IDeferredDetailPreview {
	private bool _deferStage2OnNextViewModelChange;

	/// <summary>
	/// <see cref="PdfDetailViewerPreviewControlView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public PdfDetailViewerPreviewControlView() {
		this.InitializeComponent();
	}

	/// <inheritdoc/>
	public void ShowStagedPreview(IMediaItemViewModel item) {
		this._deferStage2OnNextViewModelChange = true;
		try {
			if (ReferenceEquals(this.ViewModel, item)) {
				this.ThumbnailPreview.SetItem(item, startStage2Immediately: false);
			} else {
				this.ViewModel = item;
			}
		} finally {
			this._deferStage2OnNextViewModelChange = false;
		}
	}

	/// <inheritdoc/>
	public void PromotePreview() {
		this.ThumbnailPreview.Promote();
	}

	/// <inheritdoc/>
	protected override void OnViewModelChanged(IMediaItemViewModel? oldViewModel, IMediaItemViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		if (newViewModel is null) {
			this.ThumbnailPreview.Clear();
			return;
		}

		this.ThumbnailPreview.SetItem(newViewModel, startStage2Immediately: !this._deferStage2OnNextViewModelChange);
	}
}

/// <summary>
/// <see cref="PdfDetailViewerPreviewControlView"/> のジェネリック基底クラス。
/// </summary>
public class PdfDetailViewerPreviewControlViewUserControl : UserControlBase<IMediaItemViewModel>;