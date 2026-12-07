using MediaDeck.ViewModels.Panes.ViewerPanes;
using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Controls;

/// <summary>
/// 追加読み込み（Load More）操作および進捗を表示する共通コントロール。
/// </summary>
public sealed partial class LoadMoreControl : LoadMoreControlBase {
	/// <summary>
	/// コンパクト表示モードかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsCompactProperty =
		DependencyProperty.Register(
			nameof(IsCompact),
			typeof(bool),
			typeof(LoadMoreControl),
			new PropertyMetadata(false, OnIsCompactChanged));

	/// <summary>
	/// サイドペイン向けのコンパクト表示モードを使用するかどうかを取得または設定します。
	/// </summary>
	public bool IsCompact {
		get {
			return (bool)this.GetValue(IsCompactProperty);
		}

		set {
			this.SetValue(IsCompactProperty, value);
		}
	}

	/// <summary>
	/// <see cref="LoadMoreControl"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public LoadMoreControl() {
		this.InitializeComponent();
	}

	private static void OnIsCompactChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is LoadMoreControl control) {
			control.RaisePropertyChanged(nameof(control.IsCompact));
		}
	}

	/// <summary>
	/// 標準モードの表示状態を返します。
	/// </summary>
	/// <param name="isCompact">コンパクト表示かどうか。</param>
	/// <returns>標準モードの <see cref="Visibility"/>。</returns>
	private Visibility ToStandardVisibility(bool isCompact) {
		return isCompact ? Visibility.Collapsed : Visibility.Visible;
	}

	/// <summary>
	/// コンパクトモードの表示状態を返します。
	/// </summary>
	/// <param name="isCompact">コンパクト表示かどうか。</param>
	/// <returns>コンパクトモードの <see cref="Visibility"/>。</returns>
	private Visibility ToCompactVisibility(bool isCompact) {
		return isCompact ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// 標準モードで読み込み中インジケーターを有効にするかどうかを返します。
	/// </summary>
	/// <param name="isLoadingMore">読み込み中かどうか。</param>
	/// <param name="isCompact">コンパクト表示かどうか。</param>
	/// <returns>有効にする場合は <c>true</c>。</returns>
	private bool IsStandardLoading(bool isLoadingMore, bool isCompact) {
		return isLoadingMore && !isCompact;
	}

	/// <summary>
	/// コンパクトモードで読み込み中インジケーターを有効にするかどうかを返します。
	/// </summary>
	/// <param name="isLoadingMore">読み込み中かどうか。</param>
	/// <param name="isCompact">コンパクト表示かどうか。</param>
	/// <returns>有効にする場合は <c>true</c>。</returns>
	private bool IsCompactLoading(bool isLoadingMore, bool isCompact) {
		return isLoadingMore && isCompact;
	}

	/// <summary>
	/// プログレスバーの最大値を返します（0 以下にならないよう 1 以上にクランプします）。
	/// </summary>
	/// <param name="totalCount">全件数。</param>
	/// <returns>プログレスバーの最大値。</returns>
	private double ToProgressMaximum(int? totalCount) {
		return Math.Max(1, totalCount ?? 1);
	}

	/// <summary>
	/// プログレスバーの現在値を返します。
	/// </summary>
	/// <param name="loadedCount">読み込み済み件数。</param>
	/// <returns>プログレスバーの現在値。</returns>
	private double ToProgressValue(int loadedCount) {
		return Math.Max(0, loadedCount);
	}

	/// <summary>
	/// サマリーテキストが空でない場合に <see cref="Visibility.Visible"/> を返します。
	/// </summary>
	/// <param name="summaryText">進捗サマリーテキスト。</param>
	/// <returns>表示状態。</returns>
	private Visibility HasSummaryText(string? summaryText) {
		return string.IsNullOrEmpty(summaryText) ? Visibility.Collapsed : Visibility.Visible;
	}
}

/// <summary>
/// <see cref="LoadMoreControl"/> の基底クラス。XAML ジェネリック制約回避のために使用します。
/// </summary>
public abstract class LoadMoreControlBase : UserControlBase<MediaContentLibraryViewModel>;