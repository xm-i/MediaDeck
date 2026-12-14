using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;

namespace MediaDeck.Views.Controls;

/// <summary>
/// スライドショーの操作バー。一時停止・表示間隔・ランダム再生・終了を操作します。
/// しばらく操作しないと消え、<see cref="Reveal"/> でまた表示します。
/// </summary>
public sealed partial class SlideshowControlBar {
	private static readonly TimeSpan HideDelay = TimeSpan.FromSeconds(3);
	private readonly DispatcherTimer _hideTimer = new() { Interval = HideDelay };
	private bool _isPointerOver;
	private bool _isEditing;

	/// <summary>
	/// <see cref="SlideshowControlBar"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public SlideshowControlBar() {
		this.InitializeComponent();
		this._hideTimer.Tick += this.HideTimer_Tick;
		this.Unloaded += (_, _) => this._hideTimer.Stop();
	}

	/// <summary>
	/// 終了ボタンが押されたときに発生します。
	/// </summary>
	public event EventHandler? CloseRequested;

	/// <summary>
	/// 操作バーを表示し、しばらく操作がなければまた隠します。
	/// </summary>
	public void Reveal() {
		this.Opacity = 1;
		this.IsHitTestVisible = true;
		this._hideTimer.Stop();
		this._hideTimer.Start();
	}

	private void HideTimer_Tick(object? sender, object e) {
		this._hideTimer.Stop();
		if (this._isPointerOver || this._isEditing) {
			// 操作中は隠さない
			this._hideTimer.Start();
			return;
		}
		this.Opacity = 0;
		this.IsHitTestVisible = false;
	}

	private void Bar_PointerEntered(object sender, PointerRoutedEventArgs e) {
		this._isPointerOver = true;
		this.Reveal();
	}

	private void Bar_PointerExited(object sender, PointerRoutedEventArgs e) {
		this._isPointerOver = false;
	}

	private void IntervalBox_GotFocus(object sender, RoutedEventArgs e) {
		this._isEditing = true;
	}

	private void IntervalBox_LostFocus(object sender, RoutedEventArgs e) {
		this._isEditing = false;
	}

	private void PauseButton_Click(object sender, RoutedEventArgs e) {
		this.ViewModel?.TogglePause();
	}

	private void CloseButton_Click(object sender, RoutedEventArgs e) {
		this.CloseRequested?.Invoke(this, EventArgs.Empty);
	}
}

/// <summary>
/// SlideshowControlBar の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class SlideshowControlBarUserControl : UserControlBase<SlideshowViewModel>;