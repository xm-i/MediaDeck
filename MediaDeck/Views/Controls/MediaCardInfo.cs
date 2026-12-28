using System.Collections.Generic;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Core.Models.DisplayItems;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using MediaDeck.Views.Helpers;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace MediaDeck.Views.Controls;

/// <summary>
/// グリッドのカードの、サムネイルの下に並べる項目。
/// </summary>
/// <remarks>
/// 一覧のカードの高さはすべて同じになるため、値がないファイルでも行の高さを保ちます。
/// </remarks>
public sealed partial class MediaCardInfo : MediaCardPart {
	/// <summary>
	/// お気に入りのボタンの大きさ (px)。このボタンを置く行の高さになる
	/// </summary>
	private const double FavoriteButtonSize = 24;

	private readonly List<InfoRow> _rows = [];

	/// <summary>
	/// お気に入りのボタンが押されたときに発生します。送信元は、押されたボタンです。
	/// </summary>
	public event RoutedEventHandler? FavoriteClick;

	/// <inheritdoc />
	protected override void BuildElements(MediaCardLayout layout) {
		this._rows.Clear();
		this.Children.Clear();
		this.RowDefinitions.Clear();
		foreach (var itemIds in layout.InfoRows) {
			var row = this.CreateRow(itemIds);
			// お気に入りのボタンは文字より大きいため、ボタンのある行の前後は間隔を空けない
			var hasSpacing = this._rows is [.., { Favorite: null }] && row.Favorite is null;
			row.Element.Margin = new Thickness(0, hasSpacing ? 2 : 0, row.Favorite is null ? 4 : 0, 0);
			Grid.SetRow(row.Element, this._rows.Count);
			this.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
			this.Children.Add(row.Element);
			this._rows.Add(row);
		}

		if (this._rows is [var first, ..] && this._rows is [.., var last]) {
			this.Padding = new Thickness(8, first.Favorite is null ? 8 : 4, 4, last.Favorite is null ? 8 : 4);
			this.BorderThickness = new Thickness(0, 1, 0, 0);
		} else {
			this.Padding = default;
			this.BorderThickness = default;
		}
	}

	/// <inheritdoc />
	protected override void UpdateElements(IMediaItemViewModel item, MediaCardLayout layout) {
		var file = item.FileModel;
		foreach (var row in this._rows) {
			foreach (var element in row.Items) {
				element.Update(layout.Formatter.Format(element.ItemId, file));
			}
			ToolTipService.SetToolTip(row.Panel, layout.Formatter.FormatToolTip(row.ItemIds, file));
			if (row.Favorite is { } favorite) {
				var actionText = FavoriteTextHelper.ActionText(file.IsFavorite);
				favorite.IsFavorite = file.IsFavorite;
				ToolTipService.SetToolTip(favorite, actionText);
				AutomationProperties.SetName(favorite, actionText);
			}
		}
	}

	/// <summary>
	/// 1 行分の部品を作ります。お気に入りは、並び順にかかわらず行の右端に置きます。
	/// </summary>
	/// <param name="itemIds">行の項目の ID（左から表示する順）。</param>
	/// <returns>1 行分の部品。</returns>
	private InfoRow CreateRow(IReadOnlyList<string> itemIds) {
		var textItemIds = itemIds.Where(x => x != DisplayItemIds.Favorite).ToArray();
		var hasFavorite = textItemIds.Length < itemIds.Count;
		// 文字の無いところでもツールチップが出るように、透明の背景を付けておく
		var panel = new TrailingPriorityPanel {
			Spacing = 8,
			VerticalAlignment = VerticalAlignment.Center,
			Background = new SolidColorBrush(Colors.Transparent),
		};
		if (!hasFavorite && !textItemIds.Any(MediaCardItemFormatter.AlwaysHasText)) {
			// 値のないファイルでも行の高さを保つための、幅のない文字
			panel.Children.Add(new TextBlock {
				Style = MediaCardItemElement.GetStyle("MediaCardInfoTextStyle"),
				Text = "0",
				Width = 0,
				Opacity = 0,
			});
		}

		var items = new List<MediaCardItemElement>();
		foreach (var itemId in textItemIds) {
			var item = new MediaCardItemElement(
				itemId,
				itemId == DisplayItemIds.FileName ? "MediaCardNameTextStyle" : items.Count == 0 ? "MediaCardInfoTextStyle" : "MediaCardSubInfoTextStyle",
				"MediaCardInfoIconStyle");
			panel.Children.Add(item.Element);
			items.Add(item);
		}
		if (!hasFavorite) {
			return new InfoRow(textItemIds, panel, panel, items, null);
		}

		// サムネイルに重ねると動画のプレビューに隠れるため、押せるボタンはサムネイルの下にだけ置く。
		// カードごとに Tab キーで止まらないようにする（キーボードでは、メニューか詳細ペインから操作できる）
		var favorite = new FavoriteButton {
			Width = FavoriteButtonSize,
			Height = FavoriteButtonSize,
			IsTabStop = false,
		};
		favorite.Click += (sender, e) => this.FavoriteClick?.Invoke(sender, e);
		Grid.SetColumn(favorite, 1);
		var grid = new Grid {
			ColumnDefinitions = {
				new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) },
				new ColumnDefinition { Width = GridLength.Auto },
			},
			Children = { panel, favorite },
		};
		return new InfoRow(textItemIds, grid, panel, items, favorite);
	}

	/// <summary>
	/// 1 行分の部品。
	/// </summary>
	/// <param name="ItemIds">お気に入りを除く、行の項目の ID。</param>
	/// <param name="Element">行全体の要素。</param>
	/// <param name="Panel">文字を並べるパネル。</param>
	/// <param name="Items">お気に入りを除く、行の項目。</param>
	/// <param name="Favorite">お気に入りのボタン（置かない行では <c>null</c>）。</param>
	private sealed record InfoRow(IReadOnlyList<string> ItemIds, FrameworkElement Element, TrailingPriorityPanel Panel, IReadOnlyList<MediaCardItemElement> Items, FavoriteButton? Favorite);
}