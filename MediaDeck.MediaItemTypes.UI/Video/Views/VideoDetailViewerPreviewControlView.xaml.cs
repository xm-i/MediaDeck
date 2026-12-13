using FlyleafLib.MediaPlayer;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using MediaDeck.MediaItemTypes.UI.Video.Services;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media.Imaging;

namespace MediaDeck.MediaItemTypes.UI.Video.Views;

/// <summary>
/// ビデオプレビュー詳細ビューのコントロール。
/// </summary>
public sealed partial class VideoDetailViewerPreviewControlView : VideoDetailViewerPreviewControlViewUserControl {
	/// <summary>
	/// プレイヤーインスタンスを取得します。未初期化の場合は null を返します。
	/// </summary>
	public Player? Player {
		get {
			return this.PlayerControl.Player;
		}
	}

	/// <summary>
	/// <see cref="VideoDetailViewerPreviewControlView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public VideoDetailViewerPreviewControlView() {
		this.InitializeComponent();
		this.PlayerControl.AudioState = VideoPlayerAudioStateResolver.TryResolve(VideoPlayerContextIds.DetailViewer);
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// ViewModelが変更された際の処理。ビデオを停止または新規オープンします。
	/// </summary>
	/// <param name="oldViewModel">古いViewModel。</param>
	/// <param name="newViewModel">新しいViewModel。</param>
	protected override void OnViewModelChanged(IMediaItemViewModel? oldViewModel, IMediaItemViewModel? newViewModel) {
		if (newViewModel is null) {
			this.PlayerControl.Stop();
			base.OnViewModelChanged(oldViewModel, newViewModel);
			return;
		}

		if (!string.IsNullOrEmpty(newViewModel.BestThumbnailFilePath.Value)) {
			this.PlayerControl.ThumbnailSource = new BitmapImage(new Uri(newViewModel.BestThumbnailFilePath.Value));
		} else {
			this.PlayerControl.ThumbnailSource = null;
		}

		_ = this.PlayerControl.OpenAsync(newViewModel.FilePath);
		base.OnViewModelChanged(oldViewModel, newViewModel);
	}

	/// <summary>
	/// コントロールがアンロードされた際の処理。再生を停止します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		this.PlayerControl.Stop();
	}
}

/// <summary>
/// <see cref="VideoDetailViewerPreviewControlView"/> のジェネリック基底クラス。
/// </summary>
public class VideoDetailViewerPreviewControlViewUserControl : UserControlBase<IMediaItemViewModel>;