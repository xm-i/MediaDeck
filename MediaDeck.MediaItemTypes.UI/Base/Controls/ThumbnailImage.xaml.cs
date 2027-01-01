using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Foundation;

namespace MediaDeck.MediaItemTypes.UI.Base.Controls;

/// <summary>
/// 表示サイズ（物理ピクセル）に応じて小さいサムネイルと大きいサムネイル（画像は元ファイル）を
/// 自動的に切り替え、適切なデコード解像度で表示するコントロール。
/// 枠への合わせ方は <see cref="ThumbnailConfigModel.FitMode"/> と <see cref="ThumbnailConfigModel.DisableEnlargement"/> に従い、設定の変更にも追従します。
/// </summary>
public sealed partial class ThumbnailImage : UserControl {
	private static readonly TimeSpan ResizeDebounceInterval = TimeSpan.FromMilliseconds(120);

	private readonly ThumbnailConfigModel? _thumbnailConfig = Ioc.Default.GetService<ThumbnailConfigModel>();
	private readonly SerialDisposable _displayConfigDisposable = new();
	private readonly SerialDisposable _itemDisposable = new();
	private DispatcherQueueTimer? _debounceTimer;
	private XamlRoot? _attachedXamlRoot;
	private bool _fallbackToSmall;
	private string? _appliedUri;
	private int _appliedDecodeWidth;
	private int _appliedDecodeHeight;
	private long _loadGeneration;
	private bool _isLoaded;
	private Border? _outline;

	/// <summary>
	/// 表示対象のメディアアイテム ViewModel の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty MediaItemProperty =
		DependencyProperty.Register(
			nameof(MediaItem),
			typeof(IMediaItemViewModel),
			typeof(ThumbnailImage),
			new PropertyMetadata(null, OnMediaItemPropertyChanged));

	/// <summary>
	/// 表示対象のメディアアイテム ViewModel を取得または設定します。
	/// </summary>
	public IMediaItemViewModel? MediaItem {
		get {
			return (IMediaItemViewModel?)this.GetValue(MediaItemProperty);
		}
		set {
			this.SetValue(MediaItemProperty, value);
		}
	}

	/// <summary>
	/// 画像が枠より小さく表示されるときの、画像の角の丸みを取得または設定します。表示する前に設定してください。
	/// 画像が枠いっぱいに表示されるときは、枠の側で角を丸めるため使いません。
	/// </summary>
	public CornerRadius ImageCornerRadius {
		get;
		set;
	}

	/// <summary>
	/// 画像の輪郭に重ねる枠のスタイルを取得または設定します。設定しなければ枠を出しません。表示する前に設定してください。
	/// 枠いっぱいに表示されてはみ出す画像では、見えている範囲の端に重ねます。
	/// </summary>
	public Style? OutlineStyle {
		get {
			return this._outline?.Style;
		}
		set {
			if (this._outline is null) {
				this._outline = new Border {
					HorizontalAlignment = HorizontalAlignment.Center,
					VerticalAlignment = VerticalAlignment.Center,
					IsHitTestVisible = false,
					Visibility = Visibility.Collapsed,
				};
				this.Root.Children.Add(this._outline);
				this.Backdrop.SizeChanged += (_, _) => this.UpdateOutline();
			}
			this._outline.Style = value;
		}
	}

	/// <summary>
	/// 輪郭の枠を隠すかどうかを取得または設定します。外側に別の枠を付けるときに使います。
	/// </summary>
	public bool IsOutlineHidden {
		get;
		set {
			if (field == value) {
				return;
			}
			field = value;
			this.UpdateOutline();
		}
	}

	/// <summary>
	/// <see cref="ThumbnailImage"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public ThumbnailImage() {
		this.InitializeComponent();
		this.Loaded += this.OnLoaded;
		this.Unloaded += this.OnUnloaded;
		this.SizeChanged += this.OnSizeChanged;
	}

	/// <summary>
	/// 必要な大きさを、与えられた範囲までに抑えて返します。
	/// 枠いっぱいに表示するときの画像は枠より大きな範囲を求めるため、そのまま伝えると、行の高さなど周りの配置がずれます。
	/// </summary>
	/// <param name="availableSize">与えられた範囲。</param>
	/// <returns>必要な大きさ。</returns>
	protected override Size MeasureOverride(Size availableSize) {
		var desiredSize = base.MeasureOverride(availableSize);
		return new Size(
			Math.Min(desiredSize.Width, availableSize.Width),
			Math.Min(desiredSize.Height, availableSize.Height));
	}

	private static void OnMediaItemPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is ThumbnailImage control) {
			control.OnMediaItemChanged(e.NewValue as IMediaItemViewModel);
		}
	}

	private void OnLoaded(object sender, RoutedEventArgs e) {
		this._isLoaded = true;
		this.AttachXamlRoot();
		this.SubscribeDisplayConfig();
		this.SubscribeMediaItem(this.MediaItem);
		this.UpdateImage(immediate: true);
	}

	/// <summary>
	/// 設定・アイテム・ディスプレイの拡大率の変更に追従するのをやめ、読み込み中の画像の結果を無視します。
	/// </summary>
	/// <param name="sender">イベント発生元。</param>
	/// <param name="e">イベント引数。</param>
	private void OnUnloaded(object sender, RoutedEventArgs e) {
		// Unloaded は遅れて届くため、すでに表示へ戻っている場合は解除しない（表示中なのに更新されなくなるため）
		if (this.IsLoaded) {
			return;
		}
		this._isLoaded = false;
		this.StopDebounceTimer();
		this._displayConfigDisposable.Disposable = null;
		this._itemDisposable.Disposable = null;
		this.DetachXamlRoot();
		this._loadGeneration++;
	}

	/// <summary>
	/// 輪郭の枠の大きさを、画像の見えている範囲に合わせます。
	/// </summary>
	private void UpdateOutline() {
		if (this._outline is not { } outline) {
			return;
		}
		var width = Math.Min(this.Backdrop.ActualWidth, this.ActualWidth);
		var height = Math.Min(this.Backdrop.ActualHeight, this.ActualHeight);
		if (this.IsOutlineHidden || width <= 0 || height <= 0) {
			outline.Visibility = Visibility.Collapsed;
			return;
		}
		outline.Width = width;
		outline.Height = height;
		outline.Visibility = Visibility.Visible;
	}

	private void OnSizeChanged(object sender, SizeChangedEventArgs e) {
		this.UpdateOutline();
		if (!this._isLoaded || this.MediaItem is null) {
			return;
		}
		if (this.ActualWidth <= 0 && this.ActualHeight <= 0) {
			return;
		}
		// 初回レイアウト確定時はデバウンスせず即座に表示し、以降のズーム変更のみデバウンスする
		var immediate = this._appliedUri is null;
		this.UpdateImage(immediate: immediate);
	}

	private void OnMediaItemChanged(IMediaItemViewModel? newItem) {
		this._fallbackToSmall = false;
		if (newItem is null || IsMediaItemDisposed(newItem)) {
			this._itemDisposable.Disposable = null;
			this.ClearImageState();
			return;
		}

		if (this._isLoaded) {
			this.SubscribeMediaItem(newItem);
			this.UpdateImage(immediate: true);
		}
	}

	/// <summary>
	/// 枠への合わせ方と、拡大するかどうかの設定を画像に反映し、以降の変更にも追従します。
	/// </summary>
	private void SubscribeDisplayConfig() {
		if (this._thumbnailConfig is not { } config) {
			return;
		}
		var cd = new CompositeDisposable();
		config.FitMode
			.Subscribe(fitMode => {
				this.InnerImage.Stretch = ToStretch(fitMode);
				this.UpdateImageCornerRadius();
			})
			.AddTo(cd);
		config.DisableEnlargement
			.Subscribe(_ => {
				this.UpdateMaxImageSize();
				this.UpdateImageCornerRadius();
			})
			.AddTo(cd);
		this._displayConfigDisposable.Disposable = cd;
	}

	/// <summary>
	/// 画像が枠より小さく表示されることのある設定のときだけ、画像の角を丸めます。
	/// </summary>
	private void UpdateImageCornerRadius() {
		var canBeSmaller = this._thumbnailConfig is { FitMode.Value: ThumbnailFitMode.Contain } or { DisableEnlargement.Value: true };
		this.Backdrop.CornerRadius = canBeSmaller ? this.ImageCornerRadius : default;
	}

	/// <summary>
	/// 拡大しない設定のときに、画像を元の大きさより大きく表示しないよう、大きさの上限を更新します。
	/// 上限の範囲の中では、枠への合わせ方がそのまま働きます。
	/// </summary>
	private void UpdateMaxImageSize() {
		var maxSize = (Width: double.PositiveInfinity, Height: double.PositiveInfinity);
		if (this._thumbnailConfig is { DisableEnlargement.Value: true } && this.MediaItem?.FileModel is { } file) {
			maxSize = ThumbnailDisplaySelector.GetOriginalDisplaySize(
				file.MediaType,
				file.Resolution?.Width,
				file.Resolution?.Height,
				this.XamlRoot?.RasterizationScale ?? 1.0);
		}
		this.InnerImage.MaxWidth = maxSize.Width;
		this.InnerImage.MaxHeight = maxSize.Height;
	}

	/// <summary>
	/// 枠への合わせ方に対応する、画像の拡大縮小モードを取得します。
	/// </summary>
	/// <param name="fitMode">枠への合わせ方。</param>
	/// <returns>画像の拡大縮小モード。</returns>
	public static Stretch ToStretch(ThumbnailFitMode fitMode) {
		return fitMode switch {
			ThumbnailFitMode.Cover => Stretch.UniformToFill,
			ThumbnailFitMode.Fill => Stretch.Fill,
			_ => Stretch.Uniform
		};
	}

	private void SubscribeMediaItem(IMediaItemViewModel? item) {
		if (item is null || IsMediaItemDisposed(item)) {
			this._itemDisposable.Disposable = null;
			return;
		}

		var cd = new CompositeDisposable();
		try {
			item.ThumbnailFilePath
				.Skip(1)
				.Subscribe(_ => this.OnSourceUriChanged())
				.AddTo(cd);
			item.Resolution
				.Subscribe(_ => this.UpdateMaxImageSize())
				.AddTo(cd);
			this._itemDisposable.Disposable = cd;
		} catch (ObjectDisposedException) {
			cd.Dispose();
			this._itemDisposable.Disposable = null;
		}
	}

	private static bool IsMediaItemDisposed(IMediaItemViewModel item) {
		return item is IDisposableBase { DisposeState: not DisposeState.NotDisposed }
			|| item.ThumbnailFilePath.IsCompletedOrDisposed
			|| item.LargeThumbnailFilePath.IsCompletedOrDisposed;
	}

	private void ClearImageState() {
		this.StopDebounceTimer();
		this._appliedUri = null;
		this._appliedDecodeWidth = 0;
		this._appliedDecodeHeight = 0;
		this._loadGeneration++;
		this.InnerImage.Source = null;
	}

	private void OnSourceUriChanged() {
		this._fallbackToSmall = false;
		this.UpdateImage(immediate: true, forceReload: true);
	}

	private void AttachXamlRoot() {
		this.DetachXamlRoot();
		this._attachedXamlRoot = this.XamlRoot;
		this._attachedXamlRoot?.Changed += this.OnXamlRootChanged;
	}

	private void DetachXamlRoot() {
		this._attachedXamlRoot?.Changed -= this.OnXamlRootChanged;
		this._attachedXamlRoot = null;
	}

	private void OnXamlRootChanged(XamlRoot sender, XamlRootChangedEventArgs args) {
		this.UpdateMaxImageSize();
		this.UpdateImage(immediate: false);
	}

	private void UpdateImage(bool immediate, bool forceReload = false) {
		if (!this._isLoaded || this.MediaItem is not { } item) {
			return;
		}
		if (IsMediaItemDisposed(item)) {
			this._itemDisposable.Disposable = null;
			this.ClearImageState();
			return;
		}
		if (this.ActualWidth <= 0 && this.ActualHeight <= 0) {
			return;
		}

		var scale = this.XamlRoot?.RasterizationScale ?? 1.0;
		var displayPx = (int)Math.Ceiling(Math.Max(this.ActualWidth, this.ActualHeight) * scale);
		var selection = ThumbnailDisplaySelector.Select(
			item.ThumbnailFilePath.Value,
			item.LargeThumbnailFilePath.Value,
			item.FileModel.ThumbnailSize,
			displayPx,
			(int?)item.FileModel.Resolution?.Width,
			(int?)item.FileModel.Resolution?.Height,
			this._fallbackToSmall,
			item.FileModel.LargeThumbnailSize);

		if (!forceReload
			&& selection.Uri == this._appliedUri
			&& selection.DecodePixelWidth == this._appliedDecodeWidth
			&& selection.DecodePixelHeight == this._appliedDecodeHeight) {
			return;
		}

		if (!immediate) {
			this.ScheduleDebouncedUpdate();
			return;
		}

		this.StopDebounceTimer();
		TransparencyBackground.SetThumbnailPath(this.Backdrop, item.ThumbnailFilePath.Value);
		this.ApplySelection(selection);
	}

	private void ScheduleDebouncedUpdate() {
		if (this._debounceTimer is null) {
			this._debounceTimer = this.DispatcherQueue.CreateTimer();
			this._debounceTimer.Interval = ResizeDebounceInterval;
			this._debounceTimer.IsRepeating = false;
			this._debounceTimer.Tick += this.OnDebounceTimerTick;
		}
		this._debounceTimer.Stop();
		this._debounceTimer.Start();
	}

	private void StopDebounceTimer() {
		this._debounceTimer?.Stop();
	}

	private void OnDebounceTimerTick(DispatcherQueueTimer sender, object args) {
		if (!this._isLoaded) {
			return;
		}
		this.UpdateImage(immediate: true);
	}

	private void ApplySelection(ThumbnailDisplaySelection selection) {
		if (!Uri.TryCreate(selection.Uri, UriKind.Absolute, out var uri)) {
			return;
		}

		var generation = ++this._loadGeneration;
		var bitmap = new BitmapImage {
			DecodePixelType = DecodePixelType.Physical
		};
		if (selection.DecodePixelWidth > 0) {
			bitmap.DecodePixelWidth = selection.DecodePixelWidth;
		}
		if (selection.DecodePixelHeight > 0) {
			bitmap.DecodePixelHeight = selection.DecodePixelHeight;
		}
		if (selection.IsLarge) {
			bitmap.ImageFailed += (_, _) => {
				if (this._loadGeneration != generation || !this._isLoaded) {
					return;
				}
				this._fallbackToSmall = true;
				this.UpdateImage(immediate: true, forceReload: true);
			};
		}
		bitmap.UriSource = uri;

		this._appliedUri = selection.Uri;
		this._appliedDecodeWidth = selection.DecodePixelWidth;
		this._appliedDecodeHeight = selection.DecodePixelHeight;
		this.InnerImage.Source = bitmap;
	}
}