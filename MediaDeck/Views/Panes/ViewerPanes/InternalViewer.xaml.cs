using CommunityToolkit.WinUI;
using MediaDeck.Common.Utilities;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// 内部ビューア。一覧などの上に重ねて 1 件のファイルを大きく表示し、Esc で元の表示に戻ります。
/// </summary>
public sealed partial class InternalViewer {
	private readonly WheelStepCounter _wheelStepCounter = new();

	/// <summary>
	/// <see cref="InternalViewer"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public InternalViewer() {
		this.InitializeComponent();
		// 映像をクリックしたあとは動画プレイヤーがキーを処理済みにすることがあるため、Esc は処理済みでも受け取る
		this.AddHandler(KeyDownEvent, new KeyEventHandler(this.View_KeyDown), handledEventsToo: true);
	}

	/// <summary>
	/// この画面にフォーカスがあるときに内部ビューアを閉じたことを通知します。元の画面へフォーカスを戻すために使います。
	/// </summary>
	public event EventHandler? ClosedByUser;

	/// <summary>
	/// 表示されたら、キーですぐに操作できるよう、フォーカスを移します。
	/// </summary>
	private void View_Loaded(object sender, RoutedEventArgs e) {
		// 開くときに使ったメニューが閉じて、フォーカスを戻し終えるのを待つ
		this.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, this.FocusSelf);
	}

	/// <summary>
	/// 画面のどこをクリックしたあとも、続けてキーで操作できるよう、フォーカスを移します。
	/// 動画プレイヤーなど、画面の中の要素がクリックでフォーカスを取ったときは、そのままにします。
	/// </summary>
	private void View_PointerPressed(object sender, PointerRoutedEventArgs e) {
		if (!this.IsFocusWithin()) {
			this.FocusSelf();
		}
		// 処理済みにしないと、離したときにウィンドウ全体を囲む ScrollViewer がフォーカスを取る
		e.Handled = true;
	}

	/// <summary>
	/// 画像の拡大などに使われなかったホイールで、1 ノッチにつき 1 件ずつ前後のファイルへ移ります。
	/// </summary>
	private void View_PointerWheelChanged(object sender, PointerRoutedEventArgs e) {
		if (e.Handled || KeyboardInputHelper.IsModifierKeyDown()) {
			return;
		}
		e.Handled = true;
		var steps = this._wheelStepCounter.Add(e.GetCurrentPoint(this).Properties.MouseWheelDelta);
		if (steps != 0) {
			this.ViewModel?.Preview.MoveSelection(steps);
		}
	}

	/// <summary>
	/// Shift + ← / → での動画のスキップを、画面の中の要素より先に受け取ります。
	/// </summary>
	private void View_PreviewKeyDown(object sender, KeyRoutedEventArgs e) {
		this.PreviewView.HandlePreviewKeyDown(e);
	}

	/// <summary>
	/// Esc で元の表示に戻ります。ほかのキーは、表示中のファイルへの操作として扱います。
	/// </summary>
	private void View_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key != VirtualKey.Escape) {
			this.PreviewView.HandleKeyDown(e);
			return;
		}
		if (KeyboardInputHelper.IsTextInput(e.OriginalSource) || !this.CanCloseByEscape()) {
			return;
		}
		e.Handled = true;
		// 全画面表示や、最後のページで次の操作を選ぶ表示を Esc で終えたとき、押しっぱなしで続けて閉じないようにする
		if (!e.KeyStatus.WasKeyDown && !this.PreviewView.TryLeavePastEnd()) {
			this.CloseByUser();
		}
	}

	/// <summary>
	/// Esc のアクセラレータ。フォーカスがビューアの外（サイドバーなど）にあっても元の表示に戻ります。
	/// 文字の入力欄にフォーカスがあるときは、入力の操作を優先して何もしません。
	/// </summary>
	/// <param name="sender">イベント発生元のアクセラレータ。</param>
	/// <param name="args">イベント引数。</param>
	private void EscapeAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args) {
		// 中にフォーカスがあるときは、KeyDown に任せる。両方で扱うと、1 回の Esc で、最後のページで次の操作を選ぶ表示と内部ビューアを続けて閉じてしまう
		if (!this.CanCloseByEscape() || this.IsFocusWithin() || KeyboardInputHelper.IsTextInput(FocusManager.GetFocusedElement(this.XamlRoot))) {
			return;
		}
		args.Handled = true;
		if (!this.PreviewView.TryLeavePastEnd()) {
			this.CloseByUser();
		}
	}

	/// <summary>
	/// Esc で閉じてよいかどうかを判定します。全画面表示中と、ダイアログやメニューの表示中は、そちらを先に閉じます。
	/// </summary>
	/// <returns>閉じてよい場合は <c>true</c>。</returns>
	private bool CanCloseByEscape() {
		return this.IsLoaded
			&& this.ViewModel is { IsOpen.Value: true }
			&& !this.PreviewView.IsFullScreen
			&& !KeyboardInputHelper.IsModifierKeyDown()
			&& !KeyboardInputHelper.HasOpenPopup(this.XamlRoot);
	}

	private void CloseButton_Click(object sender, RoutedEventArgs e) {
		this.CloseByUser();
	}

	/// <summary>
	/// 全画面表示などを終えたら、続けてキーで操作できるよう、フォーカスを戻します。
	/// </summary>
	private void PreviewView_FocusReturnRequested(object? sender, EventArgs e) {
		this.FocusSelf();
	}

	/// <summary>
	/// 動画の再生が終わって設定に従うときと、PDF・アーカイブの最後のページで閉じることを選んだときに閉じます。
	/// 利用者がサイドバーなどを操作している間は、その操作を妨げないよう、一覧へフォーカスを移さずに閉じます。
	/// </summary>
	private void PreviewView_CloseRequested(object? sender, EventArgs e) {
		if (FocusManager.GetFocusedElement(this.XamlRoot) is null || this.IsFocusWithin()) {
			this.CloseByUser();
		} else {
			this.ViewModel?.CloseViewer();
		}
	}

	/// <summary>
	/// 内部ビューアを閉じ、元の画面へフォーカスを戻します。
	/// </summary>
	private void CloseByUser() {
		this.ViewModel?.CloseViewer();
		this.ClosedByUser?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// この画面にフォーカスを移します。
	/// </summary>
	private void FocusSelf() {
		if (this.IsLoaded) {
			this.Focus(FocusState.Programmatic);
		}
	}

	/// <summary>
	/// この画面か、その中の要素にフォーカスがあるかどうかを判定します。
	/// </summary>
	/// <returns>フォーカスがある場合は <c>true</c>。</returns>
	private bool IsFocusWithin() {
		return FocusManager.GetFocusedElement(this.XamlRoot) is DependencyObject focused
			&& (ReferenceEquals(focused, this) || focused.FindAscendant<InternalViewer>() is not null);
	}
}

/// <summary>
/// InternalViewer の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class InternalViewerUserControl : UserControlBase<InternalViewerViewModel>;