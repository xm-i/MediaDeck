using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MediaDeck.Views.Controls;

/// <summary>
/// PDF・アーカイブの最後のページからさらに進もうとしたときに、ビューア全体を覆って、次のファイルを開くか閉じるかを選んでもらう表示。
/// </summary>
public sealed partial class PagedEndOverlay : UserControl {
	/// <summary>
	/// <see cref="PagedEndOverlay"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public PagedEndOverlay() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 次のファイルを開くことを選んだときに発生します。
	/// </summary>
	public event EventHandler? NextRequested;

	/// <summary>
	/// 閉じること、または全画面表示を終えることを選んだときに発生します。
	/// </summary>
	public event EventHandler? CloseRequested;

	/// <summary>
	/// 最後のページに戻ることを選んだときと、選択肢の外側を押したときに発生します。
	/// </summary>
	public event EventHandler? BackRequested;

	/// <summary>
	/// この表示の中にフォーカスがあるかどうかを取得します。
	/// </summary>
	public bool ContainsFocus {
		get {
			return this.XamlRoot is { } xamlRoot
				&& FocusManager.GetFocusedElement(xamlRoot) is DependencyObject focused
				&& (ReferenceEquals(focused, this) || ReferenceEquals(focused.FindAscendant<PagedEndOverlay>(), this));
		}
	}

	/// <summary>
	/// 選べるものだけを出して表示します。
	/// </summary>
	/// <param name="nextFileName">次に開くファイルの名前。次がない場合は <c>null</c>。</param>
	/// <param name="canClose">ビューアを閉じられるかどうか。</param>
	/// <param name="canExitFullScreen">全画面表示だけを終えられるかどうか。</param>
	public void Show(string? nextFileName, bool canClose, bool canExitFullScreen) {
		this.NextFileNameText.Text = nextFileName ?? string.Empty;
		AutomationProperties.SetName(this.NextButton, this.NextText.Text);
		AutomationProperties.SetHelpText(this.NextButton, this.NextFileNameText.Text);
		this.NextButton.Visibility = ToVisibility(nextFileName is not null);
		this.NoNextText.Visibility = ToVisibility(nextFileName is null);
		this.CloseButton.Visibility = ToVisibility(canClose);
		this.ExitFullScreenButton.Visibility = ToVisibility(canExitFullScreen);
		this.Visibility = Visibility.Visible;
	}

	/// <summary>
	/// 表示を消します。
	/// </summary>
	public void Hide() {
		this.Visibility = Visibility.Collapsed;
	}

	/// <summary>
	/// キーですぐに選べるよう、いちばん上の選択肢にフォーカスを移します。
	/// </summary>
	public void FocusFirstChoice() {
		// 表示した直後は、配置が済むまでフォーカスを受け取れないことがある
		this.UpdateLayout();
		this.ChoicePanel.Children
			.OfType<Button>()
			.FirstOrDefault(x => x.Visibility == Visibility.Visible)?
			.Focus(FocusState.Programmatic);
	}

	/// <summary>
	/// ↑ ↓ で選択肢の間を移ります。← → は、前後のファイルへ移る操作としてビューアに任せます。
	/// </summary>
	private void Overlay_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key is not (VirtualKey.Up or VirtualKey.Down)) {
			return;
		}
		e.Handled = true;
		var direction = e.Key == VirtualKey.Up ? FocusNavigationDirection.Up : FocusNavigationDirection.Down;
		FocusManager.TryMoveFocus(direction, new FindNextElementOptions { SearchRoot = this.ChoicePanel });
	}

	private void Background_Tapped(object sender, TappedRoutedEventArgs e) {
		e.Handled = true;
		this.BackRequested?.Invoke(this, EventArgs.Empty);
	}

	/// <summary>
	/// 選択肢を並べた面を押したときは、外側を押したとみなさないようにします。
	/// </summary>
	private void Card_Tapped(object sender, TappedRoutedEventArgs e) {
		e.Handled = true;
	}

	private void NextButton_Click(object sender, RoutedEventArgs e) {
		this.NextRequested?.Invoke(this, EventArgs.Empty);
	}

	private void CloseButton_Click(object sender, RoutedEventArgs e) {
		this.CloseRequested?.Invoke(this, EventArgs.Empty);
	}

	private void BackButton_Click(object sender, RoutedEventArgs e) {
		this.BackRequested?.Invoke(this, EventArgs.Empty);
	}

	private static Visibility ToVisibility(bool isVisible) {
		return isVisible ? Visibility.Visible : Visibility.Collapsed;
	}
}