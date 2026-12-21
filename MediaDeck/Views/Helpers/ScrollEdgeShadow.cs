using CommunityToolkit.WinUI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Shapes;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// スクロールできる方向の端に、ふわっとした影を出すための添付プロパティ。
/// </summary>
/// <remarks>
/// <see cref="ScrollViewer"/> 自身、または内部に <see cref="ScrollViewer"/> を持つコントロール
/// (<see cref="ListView"/> / <see cref="GridView"/> / <see cref="TreeView"/> など) に
/// <c>helpers:ScrollEdgeShadow.IsEnabled="True"</c> を付けると、まだ先にスクロールできる方向の端に影を表示する。
/// 影はスクロール領域の中 (スクロールバーの下) に重ねて置き、クリックなどの操作は通す。
/// 影の濃さは端からの距離に応じて変わるため、端に近づくにつれて自然に消える。
/// 影の見た目は <c>Common.xaml</c> の <c>ScrollEdgeShadowTemplate</c> で定義する。
/// </remarks>
public static class ScrollEdgeShadow {
	/// <summary>
	/// 影の濃さが最大になるまでのスクロール量 (px)。
	/// </summary>
	private const double RampDistance = 32;

	/// <summary>
	/// 影の表示テンプレートのリソースキー。
	/// </summary>
	private const string TemplateResourceKey = "ScrollEdgeShadowTemplate";

	/// <summary>
	/// 影を表示するかどうかを示す添付プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsEnabledProperty =
		DependencyProperty.RegisterAttached(
			"IsEnabled",
			typeof(bool),
			typeof(ScrollEdgeShadow),
			new PropertyMetadata(false, OnIsEnabledChanged));

	/// <summary>
	/// 要素ごとの接続状態を保持する添付プロパティ。
	/// </summary>
	private static readonly DependencyProperty AttachmentProperty =
		DependencyProperty.RegisterAttached(
			"Attachment",
			typeof(Attachment),
			typeof(ScrollEdgeShadow),
			new PropertyMetadata(null));

	/// <summary>
	/// 影を表示するかどうかを取得します。
	/// </summary>
	/// <param name="element">対象の要素。</param>
	/// <returns>影を表示する場合は <see langword="true"/>。</returns>
	public static bool GetIsEnabled(DependencyObject element) {
		return (bool)element.GetValue(IsEnabledProperty);
	}

	/// <summary>
	/// 影を表示するかどうかを設定します。
	/// </summary>
	/// <param name="element">対象の要素。</param>
	/// <param name="value">影を表示する場合は <see langword="true"/>。</param>
	public static void SetIsEnabled(DependencyObject element, bool value) {
		element.SetValue(IsEnabledProperty, value);
	}

	/// <summary>
	/// <see cref="IsEnabledProperty"/> の変更時に、影の接続と解除を行います。
	/// </summary>
	/// <param name="d">対象の要素。</param>
	/// <param name="e">変更内容。</param>
	private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is not FrameworkElement host) {
			return;
		}
		if (host.GetValue(AttachmentProperty) is Attachment old) {
			old.Dispose();
			host.ClearValue(AttachmentProperty);
		}
		if (e.NewValue is true) {
			host.SetValue(AttachmentProperty, new Attachment(host));
		}
	}

	/// <summary>
	/// 端からの距離を影の不透明度 (0〜1) に変換します。
	/// </summary>
	/// <param name="distance">端までのスクロール量 (px)。</param>
	/// <returns>影の不透明度。</returns>
	private static double ToOpacity(double distance) {
		return Math.Clamp(distance / RampDistance, 0, 1);
	}

	/// <summary>
	/// 1 つの要素に対する影の接続状態を管理するクラス。
	/// </summary>
	private sealed class Attachment : IDisposable {
		private readonly FrameworkElement _host;
		private ScrollViewer? _scrollViewer;
		private Grid? _overlayParent;
		private FrameworkElement? _overlay;
		private Rectangle? _top;
		private Rectangle? _bottom;
		private Rectangle? _left;
		private Rectangle? _right;
		private long _scrollableHeightToken;
		private long _scrollableWidthToken;
		private bool _isWaitingLayout;

		/// <summary>
		/// <see cref="Attachment"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		/// <param name="host">添付プロパティを設定した要素。</param>
		public Attachment(FrameworkElement host) {
			this._host = host;
			host.Loaded += this.Host_Loaded;
			host.Unloaded += this.Host_Unloaded;
			if (host.IsLoaded) {
				this.AttachOrWait();
			}
		}

		/// <summary>
		/// 影を取り外し、イベントの購読を解除します。
		/// </summary>
		public void Dispose() {
			this._host.Loaded -= this.Host_Loaded;
			this._host.Unloaded -= this.Host_Unloaded;
			this.StopWaitingLayout();
			this.Detach();
		}

		/// <summary>
		/// 要素の読み込み時に影を取り付けます。
		/// </summary>
		/// <param name="sender">イベントの発生元。</param>
		/// <param name="e">イベントデータ。</param>
		private void Host_Loaded(object sender, RoutedEventArgs e) {
			this.AttachOrWait();
		}

		/// <summary>
		/// 要素がツリーから外れたときに影を取り外します。
		/// </summary>
		/// <param name="sender">イベントの発生元。</param>
		/// <param name="e">イベントデータ。</param>
		private void Host_Unloaded(object sender, RoutedEventArgs e) {
			this.StopWaitingLayout();
			this.Detach();
		}

		/// <summary>
		/// 影の取り付けを試み、テンプレートがまだ適用されていなければレイアウト後に再試行します。
		/// </summary>
		private void AttachOrWait() {
			if (this.TryAttach() || this._isWaitingLayout) {
				return;
			}
			this._isWaitingLayout = true;
			this._host.LayoutUpdated += this.Host_LayoutUpdated;
		}

		/// <summary>
		/// レイアウト更新のたびに影の取り付けを再試行します。
		/// </summary>
		/// <param name="sender">イベントの発生元。</param>
		/// <param name="e">イベントデータ。</param>
		private void Host_LayoutUpdated(object? sender, object e) {
			if (this.TryAttach()) {
				this.StopWaitingLayout();
			}
		}

		/// <summary>
		/// レイアウト更新の待機をやめます。
		/// </summary>
		private void StopWaitingLayout() {
			if (!this._isWaitingLayout) {
				return;
			}
			this._isWaitingLayout = false;
			this._host.LayoutUpdated -= this.Host_LayoutUpdated;
		}

		/// <summary>
		/// <see cref="ScrollViewer"/> のテンプレート内、スクロール領域の直後 (スクロールバーより下) に影を差し込みます。
		/// </summary>
		/// <returns>取り付け済み、または取り付けできた場合は <see langword="true"/>。</returns>
		private bool TryAttach() {
			if (this._scrollViewer is not null) {
				return true;
			}
			var scrollViewer = this._host as ScrollViewer ?? this._host.FindDescendant<ScrollViewer>();
			if (scrollViewer?.FindDescendant<ScrollContentPresenter>() is not { } presenter
				|| presenter.Parent is not Grid parent
				|| !Application.Current.Resources.TryGetValue(TemplateResourceKey, out var resource)
				|| resource is not DataTemplate template
				|| template.LoadContent() is not Grid overlay) {
				return false;
			}

			Grid.SetRow(overlay, Grid.GetRow(presenter));
			Grid.SetRowSpan(overlay, Grid.GetRowSpan(presenter));
			Grid.SetColumn(overlay, Grid.GetColumn(presenter));
			Grid.SetColumnSpan(overlay, Grid.GetColumnSpan(presenter));
			parent.Children.Insert(parent.Children.IndexOf(presenter) + 1, overlay);

			this._top = FindShadow(overlay, "TopShadow");
			this._bottom = FindShadow(overlay, "BottomShadow");
			this._left = FindShadow(overlay, "LeftShadow");
			this._right = FindShadow(overlay, "RightShadow");
			this._overlay = overlay;
			this._overlayParent = parent;
			this._scrollViewer = scrollViewer;

			scrollViewer.ViewChanged += this.ScrollViewer_ViewChanged;
			this._scrollableHeightToken = scrollViewer.RegisterPropertyChangedCallback(ScrollViewer.ScrollableHeightProperty, this.ScrollViewer_ScrollableChanged);
			this._scrollableWidthToken = scrollViewer.RegisterPropertyChangedCallback(ScrollViewer.ScrollableWidthProperty, this.ScrollViewer_ScrollableChanged);
			this.UpdateShadows();
			return true;
		}

		/// <summary>
		/// 影を取り外し、<see cref="ScrollViewer"/> のイベント購読を解除します。
		/// </summary>
		private void Detach() {
			if (this._scrollViewer is { } scrollViewer) {
				scrollViewer.ViewChanged -= this.ScrollViewer_ViewChanged;
				scrollViewer.UnregisterPropertyChangedCallback(ScrollViewer.ScrollableHeightProperty, this._scrollableHeightToken);
				scrollViewer.UnregisterPropertyChangedCallback(ScrollViewer.ScrollableWidthProperty, this._scrollableWidthToken);
			}
			if (this._overlay is { } overlay) {
				this._overlayParent?.Children.Remove(overlay);
			}
			this._scrollViewer = null;
			this._overlayParent = null;
			this._overlay = null;
			this._top = null;
			this._bottom = null;
			this._left = null;
			this._right = null;
		}

		/// <summary>
		/// スクロール位置の変化に合わせて影を更新します。
		/// </summary>
		/// <param name="sender">イベントの発生元。</param>
		/// <param name="e">イベントデータ。</param>
		private void ScrollViewer_ViewChanged(object? sender, ScrollViewerViewChangedEventArgs e) {
			this.UpdateShadows();
		}

		/// <summary>
		/// スクロールできる量 (中身や表示領域の大きさ) の変化に合わせて影を更新します。
		/// </summary>
		/// <param name="sender">変更された要素。</param>
		/// <param name="dp">変更されたプロパティ。</param>
		private void ScrollViewer_ScrollableChanged(DependencyObject sender, DependencyProperty dp) {
			this.UpdateShadows();
		}

		/// <summary>
		/// 現在のスクロール位置から、各方向の影の濃さを決めます。
		/// </summary>
		private void UpdateShadows() {
			if (this._scrollViewer is not { } sv) {
				return;
			}
			SetOpacity(this._top, ToOpacity(sv.VerticalOffset));
			SetOpacity(this._bottom, ToOpacity(sv.ScrollableHeight - sv.VerticalOffset));
			SetOpacity(this._left, ToOpacity(sv.HorizontalOffset));
			SetOpacity(this._right, ToOpacity(sv.ScrollableWidth - sv.HorizontalOffset));
		}

		/// <summary>
		/// 影のテンプレートから指定した名前の影を探します。
		/// </summary>
		/// <param name="overlay">影のテンプレートのルート。</param>
		/// <param name="name">影の名前。</param>
		/// <returns>見つかった影。見つからない場合は <see langword="null"/>。</returns>
		private static Rectangle? FindShadow(Grid overlay, string name) {
			return overlay.Children.OfType<Rectangle>().FirstOrDefault(x => x.Name == name);
		}

		/// <summary>
		/// 影の不透明度を設定します。
		/// </summary>
		/// <param name="shadow">対象の影。</param>
		/// <param name="opacity">不透明度。</param>
		private static void SetOpacity(Rectangle? shadow, double opacity) {
			if (shadow is not null) {
				shadow.Opacity = opacity;
			}
		}
	}
}