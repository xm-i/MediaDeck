using System.Collections.Generic;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Foundation;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// 検索行が複数あるときに、左ペインなどから追加・適用先の行を選ぶメニューを表示するヘルパーです。
/// </summary>
internal static class SearchRowSelectionMenuHelper {
	/// <summary>
	/// 適用先の行を選択する <see cref="MenuFlyout"/> を表示します。
	/// </summary>
	/// <param name="anchor">メニューの表示基準となる UI 要素。</param>
	/// <param name="position">表示位置（指定しない場合は要素の下に配置します）。</param>
	/// <param name="options">表示する選択肢の一覧。</param>
	/// <param name="onSelected">選択肢が選ばれたときのコールバック。</param>
	public static void Show(
		FrameworkElement anchor,
		Point? position,
		IReadOnlyList<SearchConditionRowOption> options,
		Action<SearchConditionRowTarget> onSelected) {
		if (options.Count == 0) {
			return;
		}

		var flyout = new MenuFlyout();
		var hasAddedSeparator = false;
		foreach (var option in options) {
			if (!hasAddedSeparator && option.Target.Kind != SearchConditionRowTargetKind.Row && flyout.Items.Count > 0) {
				flyout.Items.Add(new MenuFlyoutSeparator());
				hasAddedSeparator = true;
			}

			var item = new MenuFlyoutItem {
				Text = option.Label,
			};
			if (option.Target.Kind == SearchConditionRowTargetKind.NewRow) {
				item.Icon = new FontIcon { Glyph = "\uE710" };
			} else if (option.Target.Kind == SearchConditionRowTargetKind.AllRows) {
				item.Icon = new FontIcon { Glyph = "\uE762" };
			}
			var target = option.Target;
			item.Click += (_, _) => onSelected(target);
			flyout.Items.Add(item);
		}

		var showOptions = position is { } pos
			? new FlyoutShowOptions { Position = pos }
			: new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };
		flyout.ShowAt(anchor, showOptions);
	}
}