using CommunityToolkit.WinUI;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// ビューアセレクターペインのビュー。
/// </summary>
public sealed partial class ViewerSelector {
	/// <summary>
	/// <see cref="ViewerSelector"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ViewerSelector() {
		this.InitializeComponent();
	}

	/// <summary>
	/// 一覧などのビューアを操作できるかどうかを返します。
	/// </summary>
	/// <param name="isComparing">比較画面を重ねているかどうか。</param>
	/// <returns>比較画面を重ねていない場合は <c>true</c>。</returns>
	public static bool IsViewerEnabled(bool isComparing) {
		return !isComparing;
	}

	/// <summary>
	/// 比較画面を閉じたら、続けてキーで操作できるよう、一覧にフォーカスを戻します。
	/// </summary>
	private void ComparisonView_ClosedByUser(object? sender, EventArgs e) {
		if (this.ViewerHost.FindDescendant("List") is Control list) {
			list.Focus(FocusState.Programmatic);
		}
	}
}

/// <summary>
/// ViewerSelector の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class ViewerSelectorUserControl : UserControlBase<ViewerSelectorViewModel>;