using System.IO;
using MediaDeck.Composition.Utils;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;

namespace MediaDeck.MediaItemTypes.UI.Base.Controls;

/// <summary>
/// サムネイル画像をヘッダー・空状態プレースホルダー・処理中オーバーレイ付きで表示するカードコントロール。
/// </summary>
public sealed partial class ThumbnailPreviewCard : UserControl {
	private bool _hasImage;

	/// <summary>
	/// ヘッダーコンテンツの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty HeaderContentProperty =
		DependencyProperty.Register(
			nameof(HeaderContent),
			typeof(object),
			typeof(ThumbnailPreviewCard),
			new PropertyMetadata(null));

	/// <summary>
	/// 空状態時に表示するコンテンツの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty EmptyContentProperty =
		DependencyProperty.Register(
			nameof(EmptyContent),
			typeof(object),
			typeof(ThumbnailPreviewCard),
			new PropertyMetadata(null));

	/// <summary>
	/// 空状態時に表示するアイコンのグリフ文字列の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty EmptyIconGlyphProperty =
		DependencyProperty.Register(
			nameof(EmptyIconGlyph),
			typeof(string),
			typeof(ThumbnailPreviewCard),
			new PropertyMetadata("\uE91B"));

	/// <summary>
	/// 表示する画像バイト配列の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ImageBytesProperty =
		DependencyProperty.Register(
			nameof(ImageBytes),
			typeof(byte[]),
			typeof(ThumbnailPreviewCard),
			new PropertyMetadata(null, OnImageBytesChanged));

	/// <summary>
	/// 処理中かどうかを示すフラグの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsBusyProperty =
		DependencyProperty.Register(
			nameof(IsBusy),
			typeof(bool),
			typeof(ThumbnailPreviewCard),
			new PropertyMetadata(false, OnVisualPropertyChanged));

	/// <summary>
	/// 画像がある場合にアクセントカラーの枠線で強調表示するかどうかを示すフラグの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty HighlightWhenHasImageProperty =
		DependencyProperty.Register(
			nameof(HighlightWhenHasImage),
			typeof(bool),
			typeof(ThumbnailPreviewCard),
			new PropertyMetadata(false, OnVisualPropertyChanged));

	/// <summary>
	/// 画像の右下に重ねて表示するバッジ文字列の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty OverlayBadgeTextProperty =
		DependencyProperty.Register(
			nameof(OverlayBadgeText),
			typeof(string),
			typeof(ThumbnailPreviewCard),
			new PropertyMetadata(null, OnVisualPropertyChanged));

	/// <summary>
	/// 一覧で見える範囲の縦横比の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty VisibleAspectRatioProperty =
		DependencyProperty.Register(
			nameof(VisibleAspectRatio),
			typeof(double),
			typeof(ThumbnailPreviewCard),
			new PropertyMetadata(double.NaN));

	/// <summary>
	/// ヘッダーコンテンツを取得または設定します。
	/// </summary>
	public object? HeaderContent {
		get {
			return this.GetValue(HeaderContentProperty);
		}
		set {
			this.SetValue(HeaderContentProperty, value);
		}
	}

	/// <summary>
	/// 空状態時に表示するコンテンツを取得または設定します。
	/// </summary>
	public object? EmptyContent {
		get {
			return this.GetValue(EmptyContentProperty);
		}
		set {
			this.SetValue(EmptyContentProperty, value);
		}
	}

	/// <summary>
	/// 空状態時に表示するアイコンのグリフ文字列を取得または設定します。
	/// </summary>
	public string EmptyIconGlyph {
		get {
			return (string)this.GetValue(EmptyIconGlyphProperty);
		}
		set {
			this.SetValue(EmptyIconGlyphProperty, value);
		}
	}

	/// <summary>
	/// 表示する画像バイト配列を取得または設定します。
	/// </summary>
	public byte[]? ImageBytes {
		get {
			return (byte[]?)this.GetValue(ImageBytesProperty);
		}
		set {
			this.SetValue(ImageBytesProperty, value);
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
	/// 画像がある場合にアクセントカラーの枠線で強調表示するかどうかを取得または設定します。
	/// </summary>
	public bool HighlightWhenHasImage {
		get {
			return (bool)this.GetValue(HighlightWhenHasImageProperty);
		}
		set {
			this.SetValue(HighlightWhenHasImageProperty, value);
		}
	}

	/// <summary>
	/// 画像の右下に重ねて表示するバッジ文字列を取得または設定します。
	/// </summary>
	public string? OverlayBadgeText {
		get {
			return (string?)this.GetValue(OverlayBadgeTextProperty);
		}
		set {
			this.SetValue(OverlayBadgeTextProperty, value);
		}
	}

	/// <summary>
	/// 画像のうち、一覧で見える範囲の縦横比（幅 ÷ 高さ）を取得または設定します。範囲の枠を出さない場合は <see cref="double.NaN"/> です。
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
	/// <see cref="ThumbnailPreviewCard"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ThumbnailPreviewCard() {
		this.InitializeComponent();
		this.UpdateVisualState();
	}

	private static void OnImageBytesChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is ThumbnailPreviewCard card) {
			card.ApplyImageBytes(e.NewValue as byte[]);
		}
	}

	private static void OnVisualPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is ThumbnailPreviewCard card) {
			card.UpdateVisualState();
		}
	}

	/// <summary>
	/// 画像か表示領域の大きさが変わったときに、一覧で見える範囲の枠を、表示している画像に合わせます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void Preview_SizeChanged(object sender, SizeChangedEventArgs e) {
		if (this.PreviewArea.ActualWidth <= 0 || this.PreviewArea.ActualHeight <= 0) {
			return;
		}
		var width = this.PreviewBackdrop.ActualWidth / this.PreviewArea.ActualWidth;
		var height = this.PreviewBackdrop.ActualHeight / this.PreviewArea.ActualHeight;
		this.VisibleAreaOverlay.ImageBounds = new Rect((1 - width) / 2, (1 - height) / 2, width, height);
	}

	private void ApplyImageBytes(byte[]? bytes) {
		if (bytes is not { Length: > 0 }) {
			this.PreviewImage.Source = null;
			this._hasImage = false;
			this.UpdateVisualState();
			return;
		}

		try {
			var bitmap = new BitmapImage();
			using var stream = new MemoryStream(bytes);
			using var randomAccessStream = stream.AsRandomAccessStream();
			bitmap.SetSource(randomAccessStream);
			this.PreviewImage.Source = bitmap;
			TransparencyBackground.SetIsTransparent(this.PreviewBackdrop, ThumbnailFileName.IsTransparent(ThumbnailFileName.GetSuffix(bytes)));
			this._hasImage = true;
		} catch {
			this.PreviewImage.Source = null;
			this._hasImage = false;
		}
		this.UpdateVisualState();
	}

	private void UpdateVisualState() {
		this.PreviewImage.Visibility = this._hasImage ? Visibility.Visible : Visibility.Collapsed;
		this.EmptyPlaceholder.Visibility = this._hasImage ? Visibility.Collapsed : Visibility.Visible;
		this.BusyOverlay.Visibility = this.IsBusy ? Visibility.Visible : Visibility.Collapsed;
		this.BusyRing.IsActive = this.IsBusy;
		this.AccentHighlightBorder.Visibility = this.HighlightWhenHasImage && this._hasImage
			? Visibility.Visible
			: Visibility.Collapsed;
		this.OverlayBadge.Visibility = this._hasImage && !string.IsNullOrEmpty(this.OverlayBadgeText)
			? Visibility.Visible
			: Visibility.Collapsed;
	}
}