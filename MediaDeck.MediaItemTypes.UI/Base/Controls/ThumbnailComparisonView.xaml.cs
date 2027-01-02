using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace MediaDeck.MediaItemTypes.UI.Base.Controls;

/// <summary>
/// 「現在のサムネイル」と「新しいサムネイル」を並べて比較表示するコントロール。
/// </summary>
public sealed partial class ThumbnailComparisonView : UserControl {
	/// <summary>
	/// 現在のサムネイル画像バイト配列の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty OriginalThumbnailProperty =
		DependencyProperty.Register(
			nameof(OriginalThumbnail),
			typeof(byte[]),
			typeof(ThumbnailComparisonView),
			new PropertyMetadata(null));

	/// <summary>
	/// 更新候補のサムネイル画像バイト配列の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty CandidateThumbnailProperty =
		DependencyProperty.Register(
			nameof(CandidateThumbnail),
			typeof(byte[]),
			typeof(ThumbnailComparisonView),
			new PropertyMetadata(null));

	/// <summary>
	/// 処理中かどうかを示すフラグの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsBusyProperty =
		DependencyProperty.Register(
			nameof(IsBusy),
			typeof(bool),
			typeof(ThumbnailComparisonView),
			new PropertyMetadata(false));

	/// <summary>
	/// 比較カードの配置方向の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty OrientationProperty =
		DependencyProperty.Register(
			nameof(Orientation),
			typeof(Orientation),
			typeof(ThumbnailComparisonView),
			new PropertyMetadata(Orientation.Horizontal, OnOrientationChanged));

	/// <summary>
	/// 更新候補のサムネイル右下に表示するバッジ文字列の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty CandidateBadgeTextProperty =
		DependencyProperty.Register(
			nameof(CandidateBadgeText),
			typeof(string),
			typeof(ThumbnailComparisonView),
			new PropertyMetadata(null));

	/// <summary>
	/// 一覧で見える範囲の縦横比の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty VisibleAspectRatioProperty =
		DependencyProperty.Register(
			nameof(VisibleAspectRatio),
			typeof(double),
			typeof(ThumbnailComparisonView),
			new PropertyMetadata(double.NaN));

	/// <summary>
	/// 現在のサムネイル画像バイト配列を取得または設定します。
	/// </summary>
	public byte[]? OriginalThumbnail {
		get {
			return (byte[]?)this.GetValue(OriginalThumbnailProperty);
		}
		set {
			this.SetValue(OriginalThumbnailProperty, value);
		}
	}

	/// <summary>
	/// 更新候補のサムネイル画像バイト配列を取得または設定します。
	/// </summary>
	public byte[]? CandidateThumbnail {
		get {
			return (byte[]?)this.GetValue(CandidateThumbnailProperty);
		}
		set {
			this.SetValue(CandidateThumbnailProperty, value);
		}
	}

	/// <summary>
	/// 処理中かどうかを取得または設定します。
	/// </summary>
	public bool IsBusy {
		get {
			return (bool)this.GetValue(IsBusyProperty);
		}
		set {
			this.SetValue(IsBusyProperty, value);
		}
	}

	/// <summary>
	/// 比較カードの配置方向を取得または設定します。
	/// </summary>
	public Orientation Orientation {
		get {
			return (Orientation)this.GetValue(OrientationProperty);
		}
		set {
			this.SetValue(OrientationProperty, value);
		}
	}

	/// <summary>
	/// 更新候補のサムネイル右下に表示するバッジ文字列を取得または設定します。
	/// </summary>
	public string? CandidateBadgeText {
		get {
			return (string?)this.GetValue(CandidateBadgeTextProperty);
		}
		set {
			this.SetValue(CandidateBadgeTextProperty, value);
		}
	}

	/// <summary>
	/// サムネイルのうち、一覧で見える範囲の縦横比（幅 ÷ 高さ）を取得または設定します。範囲の枠を出さない場合は <see cref="double.NaN"/> です。
	/// </summary>
	public double VisibleAspectRatio {
		get {
			return (double)this.GetValue(VisibleAspectRatioProperty);
		}
		set {
			this.SetValue(VisibleAspectRatioProperty, value);
		}
	}

	/// <summary>
	/// <see cref="ThumbnailComparisonView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ThumbnailComparisonView() {
		this.InitializeComponent();
		this.ApplyOrientation(this.Orientation);
	}

	private static void OnOrientationChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is ThumbnailComparisonView view && e.NewValue is Orientation orientation) {
			view.ApplyOrientation(orientation);
		}
	}

	private void ApplyOrientation(Orientation orientation) {
		if (orientation == Orientation.Vertical) {
			this.LayoutGrid.ColumnSpacing = 0;
			this.LayoutGrid.RowSpacing = 8;

			this.Col0.Width = new GridLength(1, GridUnitType.Star);
			this.Col1.Width = new GridLength(0);
			this.Col2.Width = new GridLength(0);

			this.Row0.Height = new GridLength(1, GridUnitType.Star);
			this.Row1.Height = GridLength.Auto;
			this.Row2.Height = new GridLength(1, GridUnitType.Star);

			Grid.SetRow(this.CurrentCard, 0);
			Grid.SetColumn(this.CurrentCard, 0);

			Grid.SetRow(this.DirectionIcon, 1);
			Grid.SetColumn(this.DirectionIcon, 0);
			this.DirectionIcon.Glyph = "\uE74B";

			Grid.SetRow(this.CandidateCard, 2);
			Grid.SetColumn(this.CandidateCard, 0);
		} else {
			this.LayoutGrid.ColumnSpacing = 12;
			this.LayoutGrid.RowSpacing = 0;

			this.Col0.Width = new GridLength(1, GridUnitType.Star);
			this.Col1.Width = GridLength.Auto;
			this.Col2.Width = new GridLength(1, GridUnitType.Star);

			this.Row0.Height = new GridLength(1, GridUnitType.Star);
			this.Row1.Height = new GridLength(0);
			this.Row2.Height = new GridLength(0);

			Grid.SetRow(this.CurrentCard, 0);
			Grid.SetColumn(this.CurrentCard, 0);

			Grid.SetRow(this.DirectionIcon, 0);
			Grid.SetColumn(this.DirectionIcon, 1);
			this.DirectionIcon.Glyph = "\uE72A";

			Grid.SetRow(this.CandidateCard, 0);
			Grid.SetColumn(this.CandidateCard, 2);
		}
	}
}