using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// 詳細ペインの編集 Flyout が閉じたときに通知する情報。
/// </summary>
/// <param name="FlyoutRoot">閉じた Flyout のルート要素。</param>
/// <param name="TriggerButton">Flyout を開いたトリガーボタン。</param>
public sealed record EditFlyoutClosedEventArgs(DependencyObject FlyoutRoot, Control TriggerButton);

/// <summary>
/// <see cref="Flyout"/> を開閉する際のフォーカス移動・復帰判定を補助するヘルパー。
/// </summary>
internal static class FlyoutFocusHelper {
	/// <summary>
	/// 指定したコントロールへフォーカスを移します。初回テンプレート展開前などで失敗した場合は、次の UI 処理で 1 回だけ再試行します。
	/// </summary>
	/// <param name="target">フォーカス先コントロール。</param>
	/// <param name="shouldFocus">フォーカスを当てるべき状態かどうかを返す判定（Flyout がまだ開いているかなど）。</param>
	public static void FocusElement(Control? target, Func<bool> shouldFocus) {
		if (target is null || !shouldFocus()) {
			return;
		}
		if (target.Focus(FocusState.Programmatic)) {
			return;
		}
		target.DispatcherQueue?.TryEnqueue(() => {
			if (shouldFocus()) {
				target.Focus(FocusState.Programmatic);
			}
		});
	}

	/// <summary>
	/// 編集 Flyout を閉じたあとに、ビューア（ファイル一覧など）へフォーカスを戻すべきかどうかを判定します。
	/// 別のポップアップが開いている場合や、外クリックで別の操作対象へ既にフォーカスが移っている場合は戻しません。
	/// </summary>
	/// <param name="flyoutRoot">閉じた Flyout のルート要素。</param>
	/// <param name="triggerButton">Flyout を開いたトリガーボタン。</param>
	/// <returns>ビューアへフォーカスを戻すべき場合は <c>true</c>。</returns>
	public static bool ShouldReturnFocusToViewer(DependencyObject? flyoutRoot, Control? triggerButton) {
		if (triggerButton?.XamlRoot is not { } xamlRoot) {
			return false;
		}
		if (KeyboardInputHelper.HasOpenPopup(xamlRoot)) {
			return false;
		}
		var focused = FocusManager.GetFocusedElement(xamlRoot);
		if (focused is null || ReferenceEquals(focused, triggerButton)) {
			return true;
		}
		return flyoutRoot is not null && focused is DependencyObject dep && IsDescendantOf(dep, flyoutRoot);
	}

	/// <summary>
	/// 指定した要素が親要素自身またはその子孫かどうかを判定します。
	/// </summary>
	/// <param name="element">調べる要素。</param>
	/// <param name="ancestor">親要素。</param>
	/// <returns>自身または子孫である場合は <c>true</c>。</returns>
	private static bool IsDescendantOf(DependencyObject? element, DependencyObject ancestor) {
		var current = element;
		while (current is not null) {
			if (ReferenceEquals(current, ancestor)) {
				return true;
			}
			current = VisualTreeHelper.GetParent(current);
		}
		return false;
	}
}