namespace MediaDeck.Core.Models.Repositories.Objects;

/// <summary>
/// 展開状態を持つリポジトリツリーのノード。
/// </summary>
public interface IExpandableTreeNode {
	/// <summary>
	/// 展開状態を保存する際のキーとなる、ノードのパスを取得します。
	/// </summary>
	public string NodePath {
		get;
	}

	/// <summary>
	/// ノードが展開されているかどうかを取得または設定します。
	/// </summary>
	public bool IsExpanded {
		get;
		set;
	}

	/// <summary>
	/// 子ノードを取得します。
	/// </summary>
	public IEnumerable<IExpandableTreeNode> ChildNodes {
		get;
	}

	/// <summary>
	/// <see cref="IsExpanded"/> が変化したときに発生します。
	/// </summary>
	public event EventHandler? IsExpandedChanged;
}