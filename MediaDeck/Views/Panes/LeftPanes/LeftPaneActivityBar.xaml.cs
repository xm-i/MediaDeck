using System.Globalization;

using MediaDeck.ViewModels;
using MediaDeck.ViewModels.Panes.LeftPanes;

using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Panes.LeftPanes;

/// <summary>
/// 左端に縦に並べるアイコンの列。左ペインの上の段に開くリポジトリの切り替え、下の段に積む並べ替え・グループ・フィルターの出し入れ、および下端の通知・歯車メニューを表示します。
/// </summary>
public sealed partial class LeftPaneActivityBar {
	/// <summary>
	/// 下端に表示する通知・歯車メニューの ViewModel の依存関係プロパティ。
	/// </summary>
	public static readonly DependencyProperty NavigationMenuViewModelProperty =
		DependencyProperty.Register(
			nameof(NavigationMenuViewModel),
			typeof(NavigationMenuViewModel),
			typeof(LeftPaneActivityBar),
			new PropertyMetadata(null, OnNavigationMenuViewModelChanged));

	/// <summary>
	/// 下端に表示する通知・歯車メニューの ViewModel を取得または設定します。
	/// </summary>
	public NavigationMenuViewModel? NavigationMenuViewModel {
		get {
			return (NavigationMenuViewModel?)this.GetValue(NavigationMenuViewModelProperty);
		}

		set {
			this.SetValue(NavigationMenuViewModelProperty, value);
		}
	}

	/// <summary>
	/// <see cref="LeftPaneActivityBar"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public LeftPaneActivityBar() {
		this.InitializeComponent();
	}

	/// <summary>
	/// <see cref="NavigationMenuViewModel"/> の変更をバインディング先へ通知します。
	/// </summary>
	/// <param name="d">対象のコントロール。</param>
	/// <param name="e">イベント引数。</param>
	private static void OnNavigationMenuViewModelChanged(DependencyObject d, DependencyPropertyChangedEventArgs e) {
		if (d is LeftPaneActivityBar control) {
			control.RaisePropertyChanged(nameof(control.NavigationMenuViewModel));
		}
	}

	/// <summary>
	/// アイコンに重ねる数の表示状態を返します（x:Bind 用）。
	/// </summary>
	/// <param name="activeCount">今効いているものの数。</param>
	/// <returns>1 以上のときは表示。</returns>
	public static Visibility ToBadgeVisibility(int activeCount) {
		return activeCount > 0 ? Visibility.Visible : Visibility.Collapsed;
	}

	/// <summary>
	/// アイコンに重ねる数を、読み上げソフトに伝える文字列にします（x:Bind 用）。
	/// </summary>
	/// <param name="activeCount">今効いているものの数。</param>
	/// <returns>数。0 のときは空の文字列。</returns>
	public static string ToStatus(int activeCount) {
		return activeCount > 0 ? activeCount.ToString(CultureInfo.CurrentCulture) : string.Empty;
	}
}

/// <summary>
/// LeftPaneActivityBar の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class LeftPaneActivityBarUserControl : UserControlBase<LeftPaneViewModel>;