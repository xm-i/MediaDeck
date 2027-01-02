using CommunityToolkit.Mvvm.DependencyInjection;
using MediaDeck.Services;
using MediaDeck.ViewModels.Panes.FilterPanes;
using MediaDeck.Views.Filters;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MediaDeck.Views.Panes.FilterPanes;

/// <summary>
/// 登録したフィルターの一覧から、適用するものを選ぶペインのビュー。
/// </summary>
public sealed partial class FilterSelector {
	/// <summary>
	/// ツールバー向けのコンパクト表示にするかどうかの依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty IsCompactProperty =
		DependencyProperty.Register(
			nameof(IsCompact),
			typeof(bool),
			typeof(FilterSelector),
			new PropertyMetadata(false, OnIsCompactChanged));

	/// <summary>
	/// フライアウト内に置いたときの一覧の幅。
	/// </summary>
	private const double CompactListWidth = 280;

	/// <summary>
	/// フライアウト内に置いたときの一覧の最大の高さ。
	/// </summary>
	private const double CompactListMaxHeight = 420;

	/// <summary>
	/// <see cref="FilterSelector"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FilterSelector() {
		this.InitializeComponent();
		this.ApplyListPlacement();
	}

	/// <summary>
	/// ツールバー向けのコンパクト表示（見出しなしの 1 つのボタンから一覧を開く）にするかどうかを取得または設定します。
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
	/// コンパクト表示のボタンから一覧を開いているかどうかを取得します。
	/// </summary>
	public bool IsCompactListOpen {
		get {
			return this.CompactFilterFlyout.IsOpen;
		}
	}

	/// <summary>
	/// コンパクト表示のボタンから開いた一覧が閉じたときに発生します。
	/// </summary>
	public event EventHandler? CompactListClosed;

	private static void OnIsCompactChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is FilterSelector control) {
			control.ApplyListPlacement();
			control.RaisePropertyChanged(nameof(control.IsCompact));
		}
	}

	/// <summary>
	/// 表示モードに合わせて、フィルター一覧を左ペインの面またはフライアウトのどちらかに置きます。
	/// </summary>
	private void ApplyListPlacement() {
		if (this.IsCompact) {
			if (ReferenceEquals(this.StandardListHost.Child, this.FilterListContent)) {
				this.StandardListHost.Child = null;
			}
			this.FilterListContent.Width = CompactListWidth;
			this.FilterListContent.MaxHeight = CompactListMaxHeight;
			this.CompactFilterFlyout.Content = this.FilterListContent;
		} else {
			if (ReferenceEquals(this.CompactFilterFlyout.Content, this.FilterListContent)) {
				this.CompactFilterFlyout.Content = null;
			}
			this.FilterListContent.Width = double.NaN;
			this.FilterListContent.MaxHeight = double.PositiveInfinity;
			this.StandardListHost.Child = this.FilterListContent;
		}
	}

	/// <summary>
	/// 左ペイン表示（コンパクトでない）のときだけ表示する要素の表示状態を返します。
	/// </summary>
	/// <param name="isCompact">コンパクト表示かどうか。</param>
	/// <returns>表示状態。</returns>
	private Visibility ToStandardVisibility(bool isCompact) {
		return isCompact ? Visibility.Collapsed : Visibility.Visible;
	}

	/// <summary>
	/// コンパクト表示のときだけ表示する要素の表示状態を返します。
	/// </summary>
	/// <param name="isCompact">コンパクト表示かどうか。</param>
	/// <returns>表示状態。</returns>
	private Visibility ToCompactVisibility(bool isCompact) {
		return isCompact ? Visibility.Visible : Visibility.Collapsed;
	}

	private void CompactFilterFlyout_Closed(object? sender, object e) {
		this.CompactListClosed?.Invoke(this, EventArgs.Empty);
	}

	private void OpenFilterSettingsWindowButton_Click(object sender, RoutedEventArgs e) {
		Ioc.Default.GetRequiredService<IWindowService>().ActivateCentered<FilterManagerWindow>(this);
	}

	/// <summary>
	/// 上下の矢印キーで前後の行に、Home / End で先頭と末尾の行に移ります。
	/// 外側の ScrollViewer に任せると、行を移らずにスクロールだけするため、その前に処理します。
	/// </summary>
	private void FilterList_KeyDown(object sender, KeyRoutedEventArgs e) {
		switch (e.Key) {
			case VirtualKey.Up:
				FocusManager.TryMoveFocus(FocusNavigationDirection.Up, new FindNextElementOptions { SearchRoot = this.FilterList });
				break;
			case VirtualKey.Down:
				FocusManager.TryMoveFocus(FocusNavigationDirection.Down, new FindNextElementOptions { SearchRoot = this.FilterList });
				break;
			case VirtualKey.Home:
				(FocusManager.FindFirstFocusableElement(this.FilterList) as Control)?.Focus(FocusState.Keyboard);
				break;
			case VirtualKey.End:
				(FocusManager.FindLastFocusableElement(this.FilterList) as Control)?.Focus(FocusState.Keyboard);
				break;
			default:
				return;
		}
		e.Handled = true;
	}
}

/// <summary>
/// <see cref="FilterSelector"/> の基底クラス。<see cref="UserControlBase{T}"/> を介して <see cref="FilterSelectorViewModel"/> を提供します。
/// </summary>
public abstract class FilterSelectorUserControl : UserControlBase<FilterSelectorViewModel>;