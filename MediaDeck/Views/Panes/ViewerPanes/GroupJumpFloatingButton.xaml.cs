using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// 右側のグループ一覧パネルを閉じているときに、ビューアー右上へ浮かせて出すグループへのジャンプボタン。
/// 現在位置のグループ名を表示し、ドロップダウンの一覧から選んだグループへジャンプします。
/// </summary>
public sealed partial class GroupJumpFloatingButton {
	/// <summary>
	/// <see cref="GroupJumpFloatingButton"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public GroupJumpFloatingButton() {
		this.InitializeComponent();
	}

	/// <summary>
	/// ドロップダウンを開いたときに、現在位置のグループが一覧に見えるようにします。
	/// </summary>
	private void JumpFlyout_Opened(object? sender, object e) {
		this.DispatcherQueue.TryEnqueue(this.GroupList.BringActiveGroupIntoView);
	}

	/// <summary>
	/// 選んだグループへジャンプします。続けて選べるよう、ドロップダウンは開いたままにします。
	/// </summary>
	private void GroupList_GroupClicked(object? sender, MediaItemGroupViewModel group) {
		this.ViewModel?.RequestGroupJump(group);
	}

	/// <summary>
	/// ドロップダウンを閉じて、右側のグループ一覧パネルを開きます（このボタン自体は消える）。
	/// </summary>
	private void ShowPaneButton_Click(object sender, RoutedEventArgs e) {
		this.JumpFlyout.Hide();
		this.ViewModel?.IsGroupJumpPaneOpen.Value = true;
	}
}

/// <summary>
/// <see cref="GroupJumpFloatingButton"/> の基底クラス。<see cref="UserControlBase{T}"/> を介して <see cref="ViewerPaneViewModelBase"/> を提供します。
/// </summary>
public abstract class GroupJumpFloatingButtonUserControl : UserControlBase<ViewerPaneViewModelBase>;