using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.MediaItemTypes.UI.Video.Controls;

/// <summary>
/// 動画のシークバーと再生位置表示をまとめた共通コントロール。
/// </summary>
public sealed partial class VideoSeekBar : UserControl {
	/// <summary>
	/// 操作対象の <see cref="VideoPlayerControl"/> を指定する依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty PlayerControlProperty =
		DependencyProperty.Register(
			nameof(PlayerControl),
			typeof(VideoPlayerControl),
			typeof(VideoSeekBar),
			new PropertyMetadata(null));

	/// <summary>
	/// 操作対象の <see cref="VideoPlayerControl"/> を取得または設定します。
	/// </summary>
	public VideoPlayerControl? PlayerControl {
		get {
			return (VideoPlayerControl?)this.GetValue(PlayerControlProperty);
		}

		set {
			this.SetValue(PlayerControlProperty, value);
		}
	}

	/// <summary>
	/// <see cref="VideoSeekBar"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public VideoSeekBar() {
		this.InitializeComponent();
		this.sliderProgress.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(this.OnSliderPointerAction), handledEventsToo: true);
		this.sliderProgress.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(this.OnSliderPointerAction), handledEventsToo: true);
		this.sliderProgress.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(this.OnSliderKeyAction), handledEventsToo: true);
	}

	/// <summary>
	/// シークバーのポインター操作（クリック・ドラッグ・ホイール操作）時にプレイヤーへ通知します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">ポインターイベント引数。</param>
	private void OnSliderPointerAction(object sender, PointerRoutedEventArgs e) {
		this.PlayerControl?.NotifySeekInteraction();
	}

	/// <summary>
	/// シークバーのキー操作時にプレイヤーへ通知します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">キーイベント引数。</param>
	private void OnSliderKeyAction(object sender, KeyRoutedEventArgs e) {
		this.PlayerControl?.NotifySeekInteraction();
	}
}