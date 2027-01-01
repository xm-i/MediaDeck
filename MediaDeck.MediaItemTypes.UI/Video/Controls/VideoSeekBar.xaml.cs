using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.MediaItemTypes.UI.Video.Controls;

/// <summary>
/// 動画のシークバーと再生位置表示をまとめた共通コントロール。
/// </summary>
public sealed partial class VideoSeekBar : UserControl {
	/// <summary>
	/// コンパクト表示で再生時間テキストを表示し続ける最小幅。
	/// </summary>
	private const double CompactTimeTextMinWidth = 180;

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
	/// 狭い領域向けのコンパクト表示を使うかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsCompactProperty =
		DependencyProperty.Register(
			nameof(IsCompact),
			typeof(bool),
			typeof(VideoSeekBar),
			new PropertyMetadata(false, (d, _) => ((VideoSeekBar)d).UpdateLayoutState()));

	/// <summary>
	/// 狭い領域向けのコンパクト表示を使うかどうかを取得または設定します。
	/// </summary>
	public bool IsCompact {
		get {
			return (bool)this.GetValue(IsCompactProperty);
		}

		set {
			this.SetValue(IsCompactProperty, value);
		}
	}

	/// <summary>
	/// シークバーを押したまま（ドラッグ中を含む）かどうかを取得します。
	/// </summary>
	public bool IsPressed {
		get;
		private set;
	}

	/// <summary>
	/// 押していたシークバーを離したときに発生します。
	/// </summary>
	public event EventHandler? Released;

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
		this.sliderProgress.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler(this.OnSliderPointerPressed), handledEventsToo: true);
		this.sliderProgress.AddHandler(UIElement.PointerReleasedEvent, new PointerEventHandler(this.OnSliderPointerReleased), handledEventsToo: true);
		this.sliderProgress.AddHandler(UIElement.PointerCanceledEvent, new PointerEventHandler(this.OnSliderPointerReleased), handledEventsToo: true);
		this.sliderProgress.AddHandler(UIElement.PointerCaptureLostEvent, new PointerEventHandler(this.OnSliderPointerReleased), handledEventsToo: true);
		this.sliderProgress.AddHandler(UIElement.PointerWheelChangedEvent, new PointerEventHandler(this.OnSliderPointerAction), handledEventsToo: true);
		this.sliderProgress.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(this.OnSliderKeyAction), handledEventsToo: true);
	}

	/// <summary>
	/// シークバーを押したことを覚え、プレイヤーへ通知します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">ポインターイベント引数。</param>
	private void OnSliderPointerPressed(object sender, PointerRoutedEventArgs e) {
		this.IsPressed = true;
		this.PlayerControl?.NotifySeekInteraction();
	}

	/// <summary>
	/// シークバーを離したことを知らせます。離したときと、ポインターのキャプチャが外れたときの両方で届くため、先に届いたほうだけを扱います。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">ポインターイベント引数。</param>
	private void OnSliderPointerReleased(object sender, PointerRoutedEventArgs e) {
		if (!this.IsPressed) {
			return;
		}
		this.IsPressed = false;
		this.Released?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// シークバーのポインター操作（ホイール操作）時にプレイヤーへ通知します。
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

	/// <summary>
	/// 表示幅が変わったときに、コンパクト表示での再生時間テキストの表示を更新します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">サイズ変更イベント引数。</param>
	private void LayoutGrid_SizeChanged(object sender, SizeChangedEventArgs e) {
		this.UpdateLayoutState();
	}

	/// <summary>
	/// <see cref="IsCompact"/> と表示幅に合わせて、間隔・文字サイズ・再生時間テキストの表示を更新します。
	/// </summary>
	private void UpdateLayoutState() {
		this.LayoutGrid.ColumnSpacing = this.IsCompact ? 8 : 12;
		if (this.IsCompact) {
			this.TimeText.FontSize = Application.Current.Resources.TryGetValue("CaptionFontSize", out var value) && value is double fontSize
				? fontSize
				: 12;
		} else {
			this.TimeText.ClearValue(TextBlock.FontSizeProperty);
		}
		var hideTime = this.IsCompact && this.LayoutGrid.ActualWidth > 0 && this.LayoutGrid.ActualWidth < CompactTimeTextMinWidth;
		this.TimeText.Visibility = hideTime ? Visibility.Collapsed : Visibility.Visible;
	}
}