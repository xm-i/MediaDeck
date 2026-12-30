using MediaDeck.ViewModels.Panes.LeftPanes;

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
}

/// <summary>
/// LeftPaneActivityBar の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class LeftPaneActivityBarUserControl : UserControlBase<LeftPaneViewModel>;