using System.Collections.Generic;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.MediaItemTypes.UI.Base.Controls;
using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.Views.Controls;

/// <summary>
/// グリッドのカードのサムネイルと、その四隅に重ねる項目。
/// </summary>
public sealed partial class MediaCardThumbnail : MediaCardPart {
	/// <summary>
	/// 項目を重ねるかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ShowOverlayProperty =
		DependencyProperty.Register(
			nameof(ShowOverlay),
			typeof(bool),
			typeof(MediaCardThumbnail),
			new PropertyMetadata(false, (d, _) => ((MediaCardThumbnail)d).Rebuild()));

	/// <summary>
	/// 重ねる項目の、サムネイルの端からの距離と、項目どうしの間隔 (px)
	/// </summary>
	private const double BadgeSpacing = 4;

	private readonly Border _frame = new();
	private readonly ThumbnailImage _image = new();
	private readonly List<(MediaCardItemElement Item, Border Badge)> _badges = [];

	/// <summary>
	/// <see cref="MediaCardThumbnail"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MediaCardThumbnail() {
		// 余白が出る合わせ方でも、画像そのものの角を丸める
		this._image.ImageCornerRadius = (CornerRadius)Application.Current.Resources["OverlayCornerRadius"];
		this._image.OutlineStyle = MediaCardItemElement.GetStyle("MediaCardOutlineStyle");
		this._frame.Child = this._image;
		this.Children.Add(this._frame);
	}

	/// <summary>
	/// 項目を重ねるかどうかを取得または設定します。
	/// </summary>
	public bool ShowOverlay {
		get {
			return (bool)this.GetValue(ShowOverlayProperty);
		}

		set {
			this.SetValue(ShowOverlayProperty, value);
		}
	}

	/// <inheritdoc />
	protected override void BuildElements(MediaCardLayout layout) {
		this._badges.Clear();
		while (this.Children.Count > 1) {
			this.Children.RemoveAt(this.Children.Count - 1);
		}
		if (!this.ShowOverlay) {
			return;
		}

		foreach (var corner in layout.OverlayItems.GroupBy(x => x.Corner)) {
			var isLeft = corner.Key is OverlayCorner.TopLeft or OverlayCorner.BottomLeft;
			var isTop = corner.Key is OverlayCorner.TopLeft or OverlayCorner.TopRight;
			var panel = new StackPanel {
				HorizontalAlignment = isLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right,
				VerticalAlignment = isTop ? VerticalAlignment.Top : VerticalAlignment.Bottom,
				Margin = new Thickness(BadgeSpacing),
				Spacing = BadgeSpacing,
				IsHitTestVisible = false,
			};
			foreach (var placement in corner) {
				var item = new MediaCardItemElement(
					placement.Item,
					"MediaCardBadgeTextStyle",
					"MediaCardBadgeIconStyle",
					"MediaCardBadgeIconStyle",
					"MediaCardBadgeFavoriteIconStyle");
				var badge = new Border {
					Style = MediaCardItemElement.GetStyle("MediaCardBadgeStyle"),
					HorizontalAlignment = panel.HorizontalAlignment,
					Child = item.Element,
				};
				panel.Children.Add(badge);
				this._badges.Add((item, badge));
			}
			this.Children.Add(panel);
		}
	}

	/// <inheritdoc />
	protected override void UpdateElements(IMediaItemViewModel item, MediaCardLayout layout) {
		this._image.MediaItem = item;
		// フォルダは、中身をまとめた 1 件だと分かるように枠で囲む
		var hasFrame = this.ShowOverlay && item.MediaType == MediaType.FolderGroup;
		this._frame.Style = hasFrame ? MediaCardItemElement.GetStyle("MediaCardFolderFrameStyle") : null;
		this._image.IsOutlineHidden = hasFrame;
		foreach (var (element, badge) in this._badges) {
			var hasContent = element.Update(layout.Formatter.Format(element.ItemId, item.FileModel));
			badge.Visibility = hasContent ? Visibility.Visible : Visibility.Collapsed;
		}
	}
}