using System.Collections.Generic;
using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.Help;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Windows.Foundation;
using Windows.System;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// フォルダやタグなど、値を選んで検索する操作を、どの画面でも同じ動きにするためのヘルパーです。
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>そのまま選んだとき: 今の条件をすべて外して、その値だけで検索します。</item>
/// <item>Ctrl を押しながら選んだとき: 今の条件に足します。検索行が複数あるときは、足す行をメニューで選びます。</item>
/// </list>
/// 値を反映する処理には追加先を渡します。<c>null</c> は、今の条件をすべて外すことを表します（<see cref="SearchConditionRows.ApplyValue"/>）。
/// </remarks>
public static class ValueSearchHelper {
	/// <summary>
	/// <see cref="SetMenuItems"/> がメニューに入れた項目の目印。
	/// </summary>
	private static readonly object _menuItemMarker = new();

	/// <summary>
	/// クリックや Enter キーで選んだ値を、Ctrl キーの状態に合わせて検索条件に反映します。
	/// </summary>
	/// <param name="anchor">行を選ぶメニューの表示基準となる UI 要素。</param>
	/// <param name="getPosition">行を選ぶメニューの位置を取得する処理。<c>null</c> の場合は要素の下に出します。</param>
	/// <param name="searchConditions">検索するタブの検索条件の ViewModel。</param>
	/// <param name="apply">選んだ値を、指定した追加先に反映する処理。</param>
	public static void Apply(
		FrameworkElement anchor,
		Func<UIElement, Point>? getPosition,
		SearchConditionManagerViewModel? searchConditions,
		Action<SearchConditionRowTarget?> apply) {
		if (!KeyboardInputHelper.GetModifiers().HasFlag(VirtualKeyModifiers.Control)) {
			SearchOnly(searchConditions, apply);
			return;
		}
		if (searchConditions is not { HasMultipleRows: true }) {
			apply(SearchConditionRowTarget.FirstRow);
			return;
		}

		var flyout = new MenuFlyout();
		AddRowItems(flyout.Items, searchConditions, apply);
		var showOptions = getPosition?.Invoke(anchor) is { } position
			? new FlyoutShowOptions { Position = position }
			: new FlyoutShowOptions { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };
		// クリックの処理の途中で開くと、続く選択やフォーカスの移動で閉じてしまうため、終わってから開く
		anchor.DispatcherQueue.TryEnqueue(() => {
			if (anchor.IsLoaded) {
				flyout.ShowAt(anchor, showOptions);
			}
		});
	}

	/// <summary>
	/// 右クリックメニューの先頭に、「この値で検索」と「検索条件に追加」を入れます。メニューを開くたびに呼び出します。
	/// </summary>
	/// <param name="flyout">項目を入れるメニュー。前に入れた項目は取り除きます。</param>
	/// <param name="searchConditions">検索するタブの検索条件の ViewModel。</param>
	/// <param name="apply">選んだ値を、指定した追加先に反映する処理。<c>null</c> の場合は項目を入れません。</param>
	/// <param name="canAdd">今の条件に足せる値かどうか。足せない場合は「検索条件に追加」を入れません。</param>
	public static void SetMenuItems(
		MenuFlyout flyout,
		SearchConditionManagerViewModel? searchConditions,
		Action<SearchConditionRowTarget?>? apply,
		bool canAdd = true) {
		foreach (var item in flyout.Items.Where(x => ReferenceEquals(x.Tag, _menuItemMarker)).ToArray()) {
			flyout.Items.Remove(item);
		}
		if (apply is null) {
			return;
		}

		var stringProvider = Ioc.Default.GetRequiredService<IStringProvider>();
		var searchItem = new MenuFlyoutItem {
			Text = stringProvider.GetString("ValueSearch_Search"),
			Icon = new FontIcon { Glyph = "\uE721" },
			KeyboardAcceleratorTextOverride = ShortcutKeyText.Format(stringProvider, "Enter"),
		};
		searchItem.Click += (_, _) => SearchOnly(searchConditions, apply);
		var items = new List<MenuFlyoutItemBase> { searchItem };
		if (canAdd) {
			items.Add(CreateAddMenuItem(stringProvider, searchConditions, apply));
		}
		if (flyout.Items.Count > 0) {
			items.Add(new MenuFlyoutSeparator());
		}
		for (var i = 0; i < items.Count; i++) {
			items[i].Tag = _menuItemMarker;
			flyout.Items.Insert(i, items[i]);
		}
	}

	/// <summary>
	/// 名前やパスに、検索の操作の説明を添えたツールチップの文字列を作ります（x:Bind の関数バインディング用）。
	/// </summary>
	/// <param name="text">名前やパス。</param>
	/// <param name="canAdd">今の条件に足せる値かどうか。足せない場合は説明を添えません。</param>
	/// <returns>ツールチップの文字列。</returns>
	public static string FormatToolTip(string text, bool canAdd) {
		return canAdd
			? $"{text}{Environment.NewLine}{Ioc.Default.GetRequiredService<IStringProvider>().GetString("ValueSearch_ToolTipHint")}"
			: text;
	}

	/// <summary>
	/// 今の条件をすべて外して、選んだ値だけで検索します。
	/// </summary>
	/// <param name="searchConditions">検索するタブの検索条件の ViewModel。</param>
	/// <param name="apply">選んだ値を、指定した追加先に反映する処理。</param>
	public static void SearchOnly(SearchConditionManagerViewModel? searchConditions, Action<SearchConditionRowTarget?> apply) {
		searchConditions?.RemovePendingRow();
		apply(null);
	}

	/// <summary>
	/// 「検索条件に追加」の項目を作ります。検索行が複数あるときは、足す行をサブメニューで選べるようにします。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="searchConditions">検索するタブの検索条件の ViewModel。</param>
	/// <param name="apply">選んだ値を、指定した追加先に反映する処理。</param>
	/// <returns>作った項目。</returns>
	private static MenuFlyoutItemBase CreateAddMenuItem(
		IStringProvider stringProvider,
		SearchConditionManagerViewModel? searchConditions,
		Action<SearchConditionRowTarget?> apply) {
		var text = stringProvider.GetString("ValueSearch_Add");
		var icon = new FontIcon { Glyph = "\uE710" };
		if (searchConditions is { HasMultipleRows: true }) {
			var subItem = new MenuFlyoutSubItem { Text = text, Icon = icon };
			AddRowItems(subItem.Items, searchConditions, apply);
			return subItem;
		}
		var item = new MenuFlyoutItem {
			Text = text,
			Icon = icon,
			KeyboardAcceleratorTextOverride = ShortcutKeyText.Format(stringProvider, "Ctrl Enter"),
		};
		item.Click += (_, _) => apply(SearchConditionRowTarget.FirstRow);
		return item;
	}

	/// <summary>
	/// 足す行を選ぶ項目を、メニューに入れます。
	/// </summary>
	/// <param name="items">項目を入れる先。</param>
	/// <param name="searchConditions">検索するタブの検索条件の ViewModel。</param>
	/// <param name="apply">選んだ値を、指定した追加先に反映する処理。</param>
	private static void AddRowItems(
		IList<MenuFlyoutItemBase> items,
		SearchConditionManagerViewModel searchConditions,
		Action<SearchConditionRowTarget?> apply) {
		var hasAddedSeparator = false;
		foreach (var (target, label) in searchConditions.GetRowTargetOptions()) {
			if (!hasAddedSeparator && target.Kind != SearchConditionRowTargetKind.Row && items.Count > 0) {
				items.Add(new MenuFlyoutSeparator());
				hasAddedSeparator = true;
			}

			var item = new MenuFlyoutItem {
				Text = label,
			};
			if (target.Kind == SearchConditionRowTargetKind.NewRow) {
				item.Icon = new FontIcon { Glyph = "\uE710" };
			} else if (target.Kind == SearchConditionRowTargetKind.AllRows) {
				item.Icon = new FontIcon { Glyph = "\uE762" };
			}
			item.Click += (_, _) => apply(target);
			items.Add(item);
		}
	}
}