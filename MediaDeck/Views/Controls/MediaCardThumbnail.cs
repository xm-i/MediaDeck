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
/// クラウドのみのファイルには、項目を重ねない設定でも、右上にその印を付ける。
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
	/// 右上に重ねる部品を縦に並べるパネル。並べるものがない間は null
	/// </summary>
	private StackPanel? _topRightPanel;

	/// <summary>
	/// クラウドのみの印。付けるファイルがあるとは限らないため、初めて必要になったときに作る
	/// </summary>
	private CloudOnlyBadge? _cloudOnlyBadge;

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
		this._topRightPanel = null;
		this._cloudOnlyBadge = null;
		while (this.Children.Count > 1) {
			this.Children.RemoveAt(this.Children.Count - 1);
		}
		if (!this.ShowOverlay) {
			return;
		}

		foreach (var corner in layout.OverlayItems.GroupBy(x => x.Corner)) {
			var panel = this.AddCornerPanel(corner.Key);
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
					IsHitTestVisible = false,
					Child = item.Element,
				};
				panel.Children.Add(badge);
				this._badges.Add((item, badge));
			}
		}
	}

	/// <summary>
	/// 重ねる部品を縦に並べるパネルを、指定した隅に足します。
	/// </summary>
	/// <param name="corner">置く隅。</param>
	/// <returns>足したパネル。</returns>
	private StackPanel AddCornerPanel(OverlayCorner corner) {
		var isLeft = corner is OverlayCorner.TopLeft or OverlayCorner.BottomLeft;
		var isTop = corner is OverlayCorner.TopLeft or OverlayCorner.TopRight;
		var panel = new StackPanel {
			HorizontalAlignment = isLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right,
			VerticalAlignment = isTop ? VerticalAlignment.Top : VerticalAlignment.Bottom,
			Margin = new Thickness(BadgeSpacing),
			Spacing = BadgeSpacing,
		};
		this.Children.Add(panel);
		if (corner == OverlayCorner.TopRight) {
			this._topRightPanel = panel;
		}
		return panel;
	}

	/// <summary>
	/// クラウドのみの印を、ファイルの状態に合わせて表示します。
	/// </summary>
	/// <param name="isVisible">印を表示するかどうか。</param>
	private void UpdateCloudOnlyBadge(bool isVisible) {
		if (isVisible && this._cloudOnlyBadge is null) {
			// 右上にほかの項目を重ねていても隠れないよう、その上に並べる
			this._cloudOnlyBadge = new CloudOnlyBadge { HorizontalAlignment = HorizontalAlignment.Right };
			(this._topRightPanel ?? this.AddCornerPanel(OverlayCorner.TopRight)).Children.Insert(0, this._cloudOnlyBadge);
		}
		this._cloudOnlyBadge?.Visibility = isVisible ? Visibility.Visible : Visibility.Collapsed;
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
		this.UpdateCloudOnlyBadge(item.FileModel is { Exists: true, IsCloudOnly: true });
	}
}