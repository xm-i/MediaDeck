using CommunityToolkit.WinUI;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.State.Model;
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
	/// <param name="isInternalViewerOpen">内部ビューアを重ねているかどうか。</param>
	/// <returns>どちらも重ねていない場合は <c>true</c>。</returns>
	public static bool IsViewerEnabled(bool isComparing, bool isInternalViewerOpen) {
		return !isComparing && !isInternalViewerOpen;
	}

	/// <summary>
	/// 比較画面を閉じたら、続けてキーで操作できるよう、一覧にフォーカスを戻します。
	/// </summary>
	private void ComparisonView_ClosedByUser(object? sender, EventArgs e) {
		this.FocusViewerList();
	}

	/// <summary>
	/// 内部ビューアを閉じたら、続けてキーで操作できるよう、一覧にフォーカスを戻します。
	/// 開いている間に別のファイルへ移っていることがあるため、選択中のファイルが見える位置までスクロールします。
	/// </summary>
	private void InternalViewerView_ClosedByUser(object? sender, EventArgs e) {
		// 詳細ビューアのサムネイル列は、選択中のファイルを自分で中央に表示する
		if (this.ViewModel?.SelectedViewerPane.Value.ViewerType != ViewerType.Detail
			&& this.ViewerHost.FindDescendant("List") is ListViewBase { SelectedItem: IMediaItemViewModel selected } list) {
			list.ScrollIntoView(selected);
		}
		this.FocusViewerList();
	}

	/// <summary>
	/// 表示中のビューアの一覧にフォーカスを移します。
	/// </summary>
	private void FocusViewerList() {
		if (this.ViewerHost.FindDescendant("List") is Control list) {
			list.Focus(FocusState.Programmatic);
		}
	}
}

/// <summary>
/// ViewerSelector の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class ViewerSelectorUserControl : UserControlBase<ViewerSelectorViewModel>;