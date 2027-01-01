using MediaDeck.Composition.Constants;
using MediaDeck.MediaItemTypes.UI.Base.Views;
using MediaDeck.MediaItemTypes.UI.Video.Controls;
using MediaDeck.MediaItemTypes.UI.Video.Services;
using MediaDeck.MediaItemTypes.Video.ViewModels;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace MediaDeck.MediaItemTypes.UI.Video.Views;

/// <summary>
/// ビデオサムネイル選択ビュー。
/// </summary>
public sealed partial class VideoThumbnailPickerView : VideoThumbnailPickerViewUserControl {
	/// <summary>
	/// Shift + ← / → で動かす再生位置の幅。サムネイルの位置合わせ用に短めにする。
	/// </summary>
	private static readonly TimeSpan KeySkipStep = TimeSpan.FromSeconds(1);

	private readonly SerialDisposable _viewModelDisposable = new();

	/// <summary>
	/// <see cref="VideoThumbnailPickerView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public VideoThumbnailPickerView() {
		this.InitializeComponent();
		// 入力欄の時刻やランダムに選んだ位置と、プレイヤーに表示するフレームを合わせる
		this.PlayerControl.IsSeekAccurate = true;
		this.PlayerControl.AudioState = VideoPlayerAudioStateResolver.TryResolve(VideoPlayerContextIds.ThumbnailPicker);
		this.Unloaded += this.VideoThumbnailPickerView_Unloaded;
		this.AddKeyboardAccelerators();
	}

	/// <summary>
	/// ウィンドウ内のどこにフォーカスがあっても効くキー操作を登録します。
	/// 「,」「.」で 1 コマ戻す・進める、Shift + ← / → で 1 秒戻す・進めます。
	/// </summary>
	private void AddKeyboardAccelerators() {
		// VirtualKey には「,」「.」の名前付きの値がないため、仮想キーコード（VK_OEM_COMMA / VK_OEM_PERIOD）で指定する
		this.AddAccelerator((VirtualKey)188, VirtualKeyModifiers.None, () => this.PlayerControl.StepFrame(false));
		this.AddAccelerator((VirtualKey)190, VirtualKeyModifiers.None, () => this.PlayerControl.StepFrame(true));
		this.AddAccelerator(VirtualKey.Left, VirtualKeyModifiers.Shift, () => this.PlayerControl.SkipBy(-KeySkipStep));
		this.AddAccelerator(VirtualKey.Right, VirtualKeyModifiers.Shift, () => this.PlayerControl.SkipBy(KeySkipStep));
	}

	/// <summary>
	/// キーボードアクセラレータを 1 つ登録します。
	/// </summary>
	/// <param name="key">キー。</param>
	/// <param name="modifiers">修飾キー。</param>
	/// <param name="action">実行する操作。受け付けた場合は <c>true</c> を返します。</param>
	private void AddAccelerator(VirtualKey key, VirtualKeyModifiers modifiers, Func<bool> action) {
		var accelerator = new KeyboardAccelerator { Key = key, Modifiers = modifiers };
		accelerator.Invoked += (_, args) => {
			if (!this.CanHandleShortcut()) {
				return;
			}
			args.Handled = action();
		};
		this.RootGrid.KeyboardAccelerators.Add(accelerator);
	}

	/// <summary>
	/// キー操作を今受け付けてよいかどうかを判定します。
	/// 時刻の入力欄など文字を入力する要素にフォーカスがあるとき、ダイアログやメニューを開いているときは受け付けません。
	/// </summary>
	/// <returns>受け付けてよい場合は <c>true</c>。</returns>
	private bool CanHandleShortcut() {
		if (!this.IsLoaded || this.XamlRoot is not { } xamlRoot) {
			return false;
		}
		if (FocusManager.GetFocusedElement(xamlRoot) is TextBox or PasswordBox or RichEditBox or AutoSuggestBox) {
			return false;
		}
		foreach (var popup in VisualTreeHelper.GetOpenPopupsForXamlRoot(xamlRoot)) {
			if (popup.Child is not ToolTip) {
				return false;
			}
		}
		return true;
	}

	/// <summary>
	/// ViewModelが変更された際の処理。古い購読を解除し新しいViewModelとの同期を設定します。
	/// </summary>
	/// <param name="oldViewModel">古いViewModel。</param>
	/// <param name="newViewModel">新しいViewModel。</param>
	protected override void OnViewModelChanged(VideoThumbnailPickerViewModel? oldViewModel, VideoThumbnailPickerViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);

		if (newViewModel == null) {
			this._viewModelDisposable.Disposable = null;
			this.PlayerControl.Stop();
			return;
		}

		var disposables = new CompositeDisposable();
		this._viewModelDisposable.Disposable = disposables;

		// ビデオファイルパスの変更を監視して再生
		newViewModel.VideoFilePath.Subscribe(filePath => {
			if (!string.IsNullOrEmpty(filePath)) {
				_ = this.PlayerControl.OpenAsync(filePath);
			} else {
				this.PlayerControl.Stop();
			}
		}).AddTo(disposables);

		// Player の位置変更を ViewModel に同期
		Observable.FromEvent<EventHandler<TimeSpan>, TimeSpan>(
			h => (s, e) => h(e),
			h => this.PlayerControl.CurTimeChanged += h,
			h => this.PlayerControl.CurTimeChanged -= h
		)
		.Subscribe(time => {
			newViewModel.UpdateTime(time);
		})
		.AddTo(disposables);

		// ViewModel の Time 変更（プレイヤー自身の通知を除く）を Player に同期（シーク）
		newViewModel.SeekRequested.Subscribe(time => {
			this.PlayerControl.Seek(time);
		}).AddTo(disposables);
	}

	/// <summary>
	/// 再生/一時停止ボタンがクリックされたときに再生状態を切り替えます。
	/// </summary>
	private void PlaybackButton_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.TogglePlayPause();
	}

	/// <summary>
	/// 10 秒戻すボタンがクリックされたときに再生位置を戻します。
	/// </summary>
	private void SkipBackButton_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.SkipBy(-VideoPlayerControl.SkipButtonStep);
	}

	/// <summary>
	/// 1 コマ戻すボタンがクリックされたときに 1 コマ戻します。
	/// </summary>
	private void FramePrevButton_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.StepFrame(false);
	}

	/// <summary>
	/// 1 コマ進めるボタンがクリックされたときに 1 コマ進めます。
	/// </summary>
	private void FrameNextButton_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.StepFrame(true);
	}

	/// <summary>
	/// 10 秒進めるボタンがクリックされたときに再生位置を進めます。
	/// </summary>
	private void SkipForwardButton_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.SkipBy(VideoPlayerControl.SkipButtonStep);
	}

	/// <summary>
	/// ミュートボタンがクリックされたときにミュート状態を切り替えます。
	/// </summary>
	private void MuteButton_Click(object sender, RoutedEventArgs e) {
		this.PlayerControl.ToggleMute();
	}

	/// <summary>
	/// ビューがアンロードされた際に呼び出され、購読解除と再生停止を行います。
	/// </summary>
	/// <param name="sender">イベントの発生元。</param>
	/// <param name="e">イベントデータ。</param>
	private void VideoThumbnailPickerView_Unloaded(object sender, RoutedEventArgs e) {
		this._viewModelDisposable.Disposable = null;
		this.PlayerControl.Stop();
	}
}

/// <summary>
/// <see cref="VideoThumbnailPickerView"/> のジェネリック基底クラス。
/// </summary>
public class VideoThumbnailPickerViewUserControl : UserControlBase<VideoThumbnailPickerViewModel>;