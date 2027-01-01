using CommunityToolkit.WinUI;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.System;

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
		for (var i = 1; i <= Enum.GetValues<ViewerType>().Length; i++) {
			var number = i;
			KeyboardInputHelper.AddAccelerator(this.RootGrid, VirtualKeyModifiers.Control | VirtualKeyModifiers.Shift, VirtualKey.Number0 + number, () => this.SwitchViewer(number));
		}
	}

	/// <summary>
	/// 切り替えボタンの並びで数えた番号のビューに切り替え、続けてキーで操作できるよう、一覧にフォーカスを移します。
	/// </summary>
	/// <param name="number">ビューの番号（1 始まり）。</param>
	private void SwitchViewer(int number) {
		if (this.ViewModel?.SelectViewerByNumber(number) == true) {
			// 切り替えた先の一覧が画面に出るのを待つ
			this.DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, this.FocusViewerList);
		}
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
	/// 現在アクティブなビューア（内部ビューア・比較画面・一覧の選択中アイテム）へフォーカスを移します。
	/// 一覧のショートカットはアイテム（<see cref="Microsoft.UI.Xaml.Controls.Primitives.SelectorItem"/>）にフォーカスがあるときだけ動くため、
	/// 選択中アイテムのコンテナーを優先します。
	/// </summary>
	/// <returns>フォーカスを移せた場合は <c>true</c>。</returns>
	public bool FocusActiveContent() {
		if (this.ViewModel?.InternalViewer.IsOpen.Value == true && this.InternalViewerView is { } internalViewer) {
			return internalViewer.Focus(FocusState.Programmatic);
		}
		if (this.ViewModel?.Comparison.IsComparing.Value == true && this.ComparisonView is { } comparisonView) {
			return comparisonView.Focus(FocusState.Programmatic);
		}
		if (this.ViewerHost.FindDescendant("List") is ListViewBase list) {
			if (list.SelectedItem is { } selected
				&& list.ContainerFromItem(selected) is Control container
				&& container.Focus(FocusState.Programmatic)) {
				return true;
			}
			return list.Focus(FocusState.Programmatic);
		}
		return false;
	}

	/// <summary>
	/// 表示中のビューアの一覧にフォーカスを移します。
	/// </summary>
	private void FocusViewerList() {
		this.FocusActiveContent();
	}
}

/// <summary>
/// ViewerSelector の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class ViewerSelectorUserControl : UserControlBase<ViewerSelectorViewModel>;