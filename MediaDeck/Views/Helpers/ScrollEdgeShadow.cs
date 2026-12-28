using CommunityToolkit.WinUI;
using MediaDeck.Common.Utilities;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Animation;
using Microsoft.UI.Xaml.Shapes;

namespace MediaDeck.Views.Helpers;

/// <summary>
/// スクロールできる方向の端に、ふわっとした影と揺れる三角を出すための添付プロパティ。
/// </summary>
/// <remarks>
/// <see cref="ScrollViewer"/> 自身、または内部に <see cref="ScrollViewer"/> を持つコントロール
/// (<see cref="ListView"/> / <see cref="GridView"/> / <see cref="TreeView"/> など) に
/// <c>helpers:ScrollEdgeShadow.IsEnabled="True"</c> を付けると、まだ先にスクロールできる方向の端に影と三角を表示する。
/// <see cref="AutoSuggestBox"/> に付けると、入力したときに開く候補の一覧に表示する。
/// 影と三角はスクロール領域の中 (スクロールバーの下) に重ねて置き、クリックなどの操作は通す。
/// 影の濃さは端からの距離に応じて変わるため、端に近づくにつれて自然に消える。
/// 三角は、まだ先にスクロールできる間はどの一覧でも同じ濃さで出し、端の直前でだけ消す。
/// 三角は見えている間だけ揺らし、見えない方向ではアニメーションを止める。
/// 見た目は <c>Common.xaml</c> の <c>ScrollEdgeShadowTemplate</c> で定義する。
/// </remarks>
public static class ScrollEdgeShadow {
	/// <summary>
	/// 影の濃さが最大になるまでのスクロール量 (px)。
	/// </summary>
	private const double RampDistance = 48;

	/// <summary>
	/// 三角の濃さが最大になるまでのスクロール量 (px)。
	/// </summary>
	/// <remarks>
	/// 影と同じ距離で薄くすると、端の近くまでスクロールした一覧だけ三角がほとんど見えなくなり、
	/// 一覧ごとに三角の濃さが違って見えるため、端の直前でだけ消す。
	/// </remarks>
	private const double ArrowRampDistance = 8;

	/// <summary>
	/// 三角が揺れる幅 (px)。
	/// </summary>
	private const double ArrowBobDistance = 3;

	/// <summary>
	/// 三角が片道を揺れる時間。
	/// </summary>
	private static readonly TimeSpan _arrowBobDuration = TimeSpan.FromMilliseconds(900);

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
	/// 影 (グラデーション) の濃さの倍率 (0〜1) を示す添付プロパティ。三角の濃さは変えない。
	/// </summary>
	/// <remarks>
	/// 背景より明るいカードの上など、既定の濃さでは影がまわりの背景より暗く見える場所で小さくする。
	/// </remarks>
	public static readonly DependencyProperty ShadowOpacityProperty =
		DependencyProperty.RegisterAttached(
			"ShadowOpacity",
			typeof(double),
			typeof(ScrollEdgeShadow),
			new PropertyMetadata(1d, OnShadowOpacityChanged));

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
	/// 影の濃さの倍率を取得します。
	/// </summary>
	/// <param name="element">対象の要素。</param>
	/// <returns>影の濃さの倍率 (0〜1)。</returns>
	public static double GetShadowOpacity(DependencyObject element) {
		return (double)element.GetValue(ShadowOpacityProperty);
	}

	/// <summary>
	/// 影の濃さの倍率を設定します。
	/// </summary>
	/// <param name="element">対象の要素。</param>
	/// <param name="value">影の濃さの倍率 (0〜1)。</param>
	public static void SetShadowOpacity(DependencyObject element, double value) {
		element.SetValue(ShadowOpacityProperty, value);
	}

	/// <summary>
	/// <see cref="ShadowOpacityProperty"/> の変更時に、取り付け済みの影へ濃さを反映します。
	/// </summary>
	/// <param name="d">対象の要素。</param>
	/// <param name="e">変更内容。</param>
	private static void OnShadowOpacityChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d.GetValue(AttachmentProperty) is Attachment attachment) {
			attachment.ApplyShadowOpacity();
		}
	}

	/// <summary>
	/// <see cref="IsEnabledProperty"/> の変更時に、影の接続と解除を行います。
	/// </summary>
	/// <param name="d">対象の要素。</param>
	/// <param name="e">変更内容。</param>
	private static void OnIsEnabledChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is AutoSuggestBox suggestBox) {
			suggestBox.GotFocus -= SuggestBox_GotFocus;
			if (e.NewValue is true) {
				suggestBox.GotFocus += SuggestBox_GotFocus;
			}
			ApplyToSuggestionList(suggestBox);
			return;
		}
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
	/// 候補の出る入力欄にフォーカスが移ったときに、候補の一覧へ設定を反映します。
	/// </summary>
	/// <param name="sender">候補の出る入力欄。</param>
	/// <param name="e">イベントデータ。</param>
	private static void SuggestBox_GotFocus(object sender, RoutedEventArgs e) {
		if (sender is AutoSuggestBox suggestBox) {
			ApplyToSuggestionList(suggestBox);
		}
	}

	/// <summary>
	/// 候補の出る入力欄の <see cref="IsEnabledProperty"/> を、候補の一覧に反映します。
	/// </summary>
	/// <remarks>
	/// 候補の一覧は、入力欄のテンプレートにあるポップアップの中にあり、XAML から指定できない。入力欄からたどっても
	/// ポップアップの中身は見つからないため、ポップアップを探してからその中を探す。まだ表示されていない入力欄には
	/// テンプレートがなく見つからないため、候補が開く前に必ず起きる、フォーカスの移動でも呼ぶ
	/// （反映済みの一覧に呼んでも何も起きない）。
	/// </remarks>
	/// <param name="suggestBox">候補の出る入力欄。</param>
	private static void ApplyToSuggestionList(AutoSuggestBox suggestBox) {
		if (suggestBox.FindDescendant<Popup>()?.Child?.FindDescendantOrSelf<ListView>() is { } list) {
			SetIsEnabled(list, GetIsEnabled(suggestBox));
		}
	}

	/// <summary>
	/// 端までのスクロール量を、指定した距離で最大になる不透明度 (0〜1) に変換します。
	/// </summary>
	/// <param name="distance">端までのスクロール量 (px)。</param>
	/// <param name="rampDistance">不透明度が最大になるスクロール量 (px)。</param>
	/// <returns>不透明度。</returns>
	private static double ToOpacity(double distance, double rampDistance) {
		return Math.Clamp(distance / rampDistance, 0, 1);
	}

	/// <summary>
	/// 1 方向の端 (影と三角のまとまり) を管理するクラス。
	/// </summary>
	private sealed class Edge {
		private readonly FrameworkElement _root;
		private readonly UIElement? _shadow;
		private readonly Storyboard? _arrowStoryboard;
		private bool _isAnimating;
		private double _shadowRampOpacity;
		private double _shadowScale = 1;

		/// <summary>
		/// <see cref="Edge"/> クラスの新しいインスタンスを初期化します。
		/// </summary>
		/// <param name="root">端の要素 (影と三角を含む Grid)。</param>
		/// <param name="shadow">影 (グラデーション)。見つからない場合は <see langword="null"/>。</param>
		/// <param name="arrow">揺らす三角。見つからない場合は <see langword="null"/>。</param>
		/// <param name="bobProperty">三角を揺らす方向のプロパティ (<c>X</c> または <c>Y</c>)。</param>
		/// <param name="bobTo">三角を揺らす先の座標。</param>
		public Edge(FrameworkElement root, UIElement? shadow, UIElement? arrow, string bobProperty, double bobTo) {
			this._root = root;
			this._shadow = shadow;
			if (arrow is not null) {
				this._arrowStoryboard = CreateArrowStoryboard(arrow, bobProperty, bobTo);
			}
		}

		/// <summary>
		/// 端までのスクロール量から影と三角の濃さを設定し、見えているかどうかに合わせて三角のアニメーションを開始・停止します。
		/// </summary>
		/// <param name="distance">端までのスクロール量 (px)。</param>
		public void SetDistance(double distance) {
			// 端全体 (三角を含む) は端の直前でだけ消し、影はさらに長い距離で薄くする
			var opacity = ToOpacity(distance, ArrowRampDistance);
			this._root.Opacity = opacity;
			this._shadowRampOpacity = ToOpacity(distance, RampDistance);
			this.UpdateShadowOpacity();
			var visible = opacity > 0;
			if (visible == this._isAnimating || this._arrowStoryboard is null) {
				return;
			}
			this._isAnimating = visible;
			if (visible) {
				this._arrowStoryboard.Begin();
			} else {
				this._arrowStoryboard.Stop();
			}
		}

		/// <summary>
		/// 影 (グラデーション) だけの濃さの倍率を設定します。三角の濃さは変えません。
		/// </summary>
		/// <param name="scale">影の濃さの倍率 (0〜1)。</param>
		public void SetShadowOpacity(double scale) {
			this._shadowScale = scale;
			this.UpdateShadowOpacity();
		}

		/// <summary>
		/// 端までの距離による濃さと倍率から、影の不透明度を反映します。
		/// </summary>
		private void UpdateShadowOpacity() {
			this._shadow?.Opacity = this._shadowRampOpacity * this._shadowScale;
		}

		/// <summary>
		/// 三角のアニメーションを止めます。
		/// </summary>
		public void Stop() {
			this._arrowStoryboard?.Stop();
			this._isAnimating = false;
		}

		/// <summary>
		/// 三角を揺らし、明滅させるストーリーボードを作ります。
		/// </summary>
		/// <param name="arrow">対象の三角。</param>
		/// <param name="bobProperty">揺らす方向のプロパティ (<c>X</c> または <c>Y</c>)。</param>
		/// <param name="bobTo">揺らす先の座標。</param>
		/// <returns>作成したストーリーボード。</returns>
		private static Storyboard CreateArrowStoryboard(UIElement arrow, string bobProperty, double bobTo) {
			var transform = new TranslateTransform();
			arrow.RenderTransform = transform;

			var bob = new DoubleAnimation {
				From = 0,
				To = bobTo,
				Duration = _arrowBobDuration,
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
			};
			Storyboard.SetTarget(bob, transform);
			Storyboard.SetTargetProperty(bob, bobProperty);

			var fade = new DoubleAnimation {
				From = 0.5,
				To = 1,
				Duration = _arrowBobDuration,
				AutoReverse = true,
				RepeatBehavior = RepeatBehavior.Forever,
				EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut }
			};
			Storyboard.SetTarget(fade, arrow);
			Storyboard.SetTargetProperty(fade, nameof(UIElement.Opacity));

			var storyboard = new Storyboard();
			storyboard.Children.Add(bob);
			storyboard.Children.Add(fade);
			return storyboard;
		}
	}

	/// <summary>
	/// 1 つの要素に対する影の接続状態を管理するクラス。
	/// </summary>
	private sealed class Attachment : IDisposable {
		private readonly FrameworkElement _host;
		private ScrollViewer? _scrollViewer;
		private ScrollContentPresenter? _presenter;
		private ItemsControl? _itemsOwner;
		private Grid? _overlayParent;
		private FrameworkElement? _overlay;
		private Edge? _top;
		private Edge? _bottom;
		private Edge? _left;
		private Edge? _right;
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
			// Unloaded は遅れて届くため、すでに表示へ戻っている場合は解除しない（表示中なのに影が出なくなるため）
			if (this._host.IsLoaded) {
				return;
			}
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

			this._top = CreateEdge(overlay, "TopEdge", nameof(TranslateTransform.Y), -ArrowBobDistance);
			this._bottom = CreateEdge(overlay, "BottomEdge", nameof(TranslateTransform.Y), ArrowBobDistance);
			this._left = CreateEdge(overlay, "LeftEdge", nameof(TranslateTransform.X), -ArrowBobDistance);
			this._right = CreateEdge(overlay, "RightEdge", nameof(TranslateTransform.X), ArrowBobDistance);
			this._overlay = overlay;
			this._overlayParent = parent;
			this._scrollViewer = scrollViewer;
			this._presenter = presenter;
			this._itemsOwner = scrollViewer.Content is ItemsPresenter ? scrollViewer.FindAscendant<ItemsControl>() : null;
			this.ApplyShadowOpacity();

			scrollViewer.ViewChanged += this.ScrollViewer_ViewChanged;
			this._scrollableHeightToken = scrollViewer.RegisterPropertyChangedCallback(ScrollViewer.ScrollableHeightProperty, this.ScrollViewer_ScrollableChanged);
			this._scrollableWidthToken = scrollViewer.RegisterPropertyChangedCallback(ScrollViewer.ScrollableWidthProperty, this.ScrollViewer_ScrollableChanged);
			this.UpdateShadows();
			return true;
		}

		/// <summary>
		/// 添付プロパティで指定した影の濃さの倍率を、各方向の影に反映します。
		/// </summary>
		public void ApplyShadowOpacity() {
			var opacity = Math.Clamp(GetShadowOpacity(this._host), 0, 1);
			this._top?.SetShadowOpacity(opacity);
			this._bottom?.SetShadowOpacity(opacity);
			this._left?.SetShadowOpacity(opacity);
			this._right?.SetShadowOpacity(opacity);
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
			this._top?.Stop();
			this._bottom?.Stop();
			this._left?.Stop();
			this._right?.Stop();
			if (this._overlay is { } overlay) {
				this._overlayParent?.Children.Remove(overlay);
			}
			this._scrollViewer = null;
			this._presenter = null;
			this._itemsOwner = null;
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
			if (this._scrollViewer is not { } sv || this._presenter is not { } presenter) {
				return;
			}
			// ListBox の既定のパネル (VirtualizingStackPanel) は、並ぶ方向の位置をピクセルではなく項目の数で返し、一番上でも 0 にならない
			var itemOrientation = (this._itemsOwner?.ItemsPanelRoot as VirtualizingStackPanel)?.Orientation;
			var vertical = itemOrientation == Orientation.Vertical
				? ScrollEdgeDistance.FromItems(sv.VerticalOffset, sv.ScrollableHeight, sv.ViewportHeight, presenter.ActualHeight)
				: ScrollEdgeDistance.FromPixels(sv.VerticalOffset, sv.ScrollableHeight);
			var horizontal = itemOrientation == Orientation.Horizontal
				? ScrollEdgeDistance.FromItems(sv.HorizontalOffset, sv.ScrollableWidth, sv.ViewportWidth, presenter.ActualWidth)
				: ScrollEdgeDistance.FromPixels(sv.HorizontalOffset, sv.ScrollableWidth);
			this._top?.SetDistance(vertical.Leading);
			this._bottom?.SetDistance(vertical.Trailing);
			this._left?.SetDistance(horizontal.Leading);
			this._right?.SetDistance(horizontal.Trailing);
		}

		/// <summary>
		/// 影のテンプレートから指定した名前の端を探し、管理用の <see cref="Edge"/> を作ります。
		/// </summary>
		/// <param name="overlay">影のテンプレートのルート。</param>
		/// <param name="name">端の名前。三角は「名前 + Arrow」で探し、影は端の中の <see cref="Rectangle"/> を使う。</param>
		/// <param name="bobProperty">三角を揺らす方向のプロパティ。</param>
		/// <param name="bobTo">三角を揺らす先の座標。</param>
		/// <returns>作成した <see cref="Edge"/>。端が見つからない場合は <see langword="null"/>。</returns>
		private static Edge? CreateEdge(Grid overlay, string name, string bobProperty, double bobTo) {
			if (overlay.Children.OfType<Panel>().FirstOrDefault(x => x.Name == name) is not { } root) {
				return null;
			}
			var shadow = root.Children.OfType<Rectangle>().FirstOrDefault();
			var arrow = root.Children.OfType<FrameworkElement>().FirstOrDefault(x => x.Name == name + "Arrow");
			return new Edge(root, shadow, arrow, bobProperty, bobTo);
		}
	}
}