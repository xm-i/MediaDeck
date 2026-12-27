using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using MediaDeck.MediaItemTypes.UI.Base.Controls;
using MediaDeck.ViewModels.Panes.ViewerPanes.Calendar;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;

namespace MediaDeck.Views.Panes.ViewerPanes;

/// <summary>
/// カレンダーのマスに、その日のサムネイルを表示するコントロール。
/// マスへの合わせ方は、一覧のサムネイルと同じく <see cref="ThumbnailConfigModel.FitMode"/> と <see cref="ThumbnailConfigModel.DisableEnlargement"/> に従い、設定の変更にも追従します。
/// </summary>
public sealed partial class CalendarThumbnailImage : UserControl {
	private readonly ThumbnailConfigModel? _thumbnailConfig = Ioc.Default.GetService<ThumbnailConfigModel>();
	private readonly SerialDisposable _configDisposable = new();
	private readonly Image _image = new() {
		HorizontalAlignment = HorizontalAlignment.Center,
		VerticalAlignment = VerticalAlignment.Center,
	};
	private readonly Border _backdrop = new() {
		HorizontalAlignment = HorizontalAlignment.Center,
		VerticalAlignment = VerticalAlignment.Center,
	};
	private XamlRoot? _attachedXamlRoot;

	/// <summary>
	/// 表示するサムネイルの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty ThumbnailProperty =
		DependencyProperty.Register(
			nameof(Thumbnail),
			typeof(CalendarDayThumbnail),
			typeof(CalendarThumbnailImage),
			new PropertyMetadata(null, (d, _) => ((CalendarThumbnailImage)d).UpdateImage()));

	/// <summary>
	/// 表示するサムネイル。ない場合は <c>null</c>。
	/// </summary>
	public CalendarDayThumbnail? Thumbnail {
		get {
			return (CalendarDayThumbnail?)this.GetValue(ThumbnailProperty);
		}
		set {
			this.SetValue(ThumbnailProperty, value);
		}
	}

	/// <summary>
	/// <see cref="CalendarThumbnailImage"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CalendarThumbnailImage() {
		this._backdrop.Child = this._image;
		this.Content = this._backdrop;
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
	}

	/// <summary>
	/// 必要な大きさを、与えられた範囲までに抑えて返します。
	/// マスいっぱいに表示する画像はマスより大きな範囲を求めるため、そのまま伝えると、画像がマスの中央からずれます。
	/// </summary>
	/// <param name="availableSize">与えられた範囲。</param>
	/// <returns>必要な大きさ。</returns>
	protected override Size MeasureOverride(Size availableSize) {
		var desiredSize = base.MeasureOverride(availableSize);
		return new Size(
			Math.Min(desiredSize.Width, availableSize.Width),
			Math.Min(desiredSize.Height, availableSize.Height));
	}

	/// <summary>
	/// 設定とディスプレイの拡大率の変更に追従し始めます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnLoaded(object sender, RoutedEventArgs e) {
		this.DetachXamlRoot();
		this._attachedXamlRoot = this.XamlRoot;
		this._attachedXamlRoot?.Changed += this.OnXamlRootChanged;
		this.SubscribeConfig();
	}

	/// <summary>
	/// 設定とディスプレイの拡大率の変更に追従するのをやめます。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		// Unloaded は遅れて届くため、すでに表示へ戻っている場合は解除しない（表示中なのに更新されなくなるため）
		if (this.IsLoaded) {
			return;
		}
		this._configDisposable.Disposable = null;
		this.DetachXamlRoot();
	}

	/// <summary>
	/// マスへの合わせ方と、拡大するかどうかの設定を画像に反映し、以降の変更にも追従します。
	/// </summary>
	private void SubscribeConfig() {
		if (this._thumbnailConfig is not { } config) {
			return;
		}
		var cd = new CompositeDisposable();
		config.FitMode
			.Subscribe(fitMode => this._image.Stretch = ThumbnailImage.ToStretch(fitMode))
			.AddTo(cd);
		// 購読した時点の値でも通知されるため、画面に置かれて分かった拡大率もここで反映される
		config.DisableEnlargement
			.Subscribe(_ => this.UpdateMaxImageSize())
			.AddTo(cd);
		this._configDisposable.Disposable = cd;
	}

	/// <summary>
	/// ディスプレイの拡大率の変更の通知を受け取るのをやめます。
	/// </summary>
	private void DetachXamlRoot() {
		this._attachedXamlRoot?.Changed -= this.OnXamlRootChanged;
		this._attachedXamlRoot = null;
	}

	/// <summary>
	/// ディスプレイの拡大率が変わったら、画像の大きさの上限を求め直します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="args">イベント引数。</param>
	private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) {
		this.UpdateMaxImageSize();
	}

	/// <summary>
	/// 表示する画像を差し替えます。
	/// </summary>
	private void UpdateImage() {
		this.UpdateMaxImageSize();
		TransparencyBackground.SetThumbnailPath(this._backdrop, this.Thumbnail?.Uri);
		this._image.Source = this.Thumbnail is { } thumbnail ? new BitmapImage(new Uri(thumbnail.Uri)) : null;
	}

	/// <summary>
	/// 拡大しない設定のときに、画像を元の大きさより大きく表示しないよう、大きさの上限を更新します。
	/// </summary>
	private void UpdateMaxImageSize() {
		var maxSize = (Width: double.PositiveInfinity, Height: double.PositiveInfinity);
		if (this._thumbnailConfig is { DisableEnlargement.Value: true } && this.Thumbnail is { } thumbnail) {
			maxSize = ThumbnailDisplaySelector.GetOriginalDisplaySize(
				thumbnail.MediaType,
				thumbnail.SourceWidth,
				thumbnail.SourceHeight,
				this.XamlRoot?.RasterizationScale ?? 1.0);
		}
		this._image.MaxWidth = maxSize.Width;
		this._image.MaxHeight = maxSize.Height;
	}
}