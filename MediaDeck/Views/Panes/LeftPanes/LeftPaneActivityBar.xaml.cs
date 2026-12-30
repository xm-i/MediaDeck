using System.Globalization;

using MediaDeck.ViewModels.Panes.LeftPanes;

using Microsoft.UI.Xaml;

namespace MediaDeck.Views.Panes.LeftPanes;

/// <summary>
/// 左端に縦に並べるアイコンの列。左ペインの上の段に開くリポジトリの切り替えと、下の段に積む並べ替え・グループ・フィルターの出し入れを行います。
/// </summary>
public sealed partial class LeftPaneActivityBar {
	/// <summary>
	/// <see cref="LeftPaneActivityBar"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public LeftPaneActivityBar() {
		this.InitializeComponent();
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