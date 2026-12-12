using System.ComponentModel;

namespace MediaDeck.Core.Models.Repositories.Objects;

/// <summary>
/// 展開状態を持つリポジトリツリーのノード。
/// <see cref="IsExpanded"/> の変化は <see cref="INotifyPropertyChanged.PropertyChanged"/> で通知します。
/// </summary>
public interface IExpandableTreeNode : INotifyPropertyChanged {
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
}