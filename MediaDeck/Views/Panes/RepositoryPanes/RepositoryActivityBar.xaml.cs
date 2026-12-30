using MediaDeck.ViewModels.Panes.RepositoryPanes;

namespace MediaDeck.Views.Panes.RepositoryPanes;

/// <summary>
/// 左端に縦に並べるアイコンの列。左ペインに開くリポジトリの切り替えと、左ペインの開閉を行います。
/// </summary>
public sealed partial class RepositoryActivityBar {
	/// <summary>
	/// <see cref="RepositoryActivityBar"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public RepositoryActivityBar() {
		this.InitializeComponent();
	}
}

/// <summary>
/// RepositoryActivityBar の基底クラス。UserControlBase を介して ViewModel プロパティを提供します。
/// </summary>
public abstract class RepositoryActivityBarUserControl : UserControlBase<RepositorySelectorViewModel>;