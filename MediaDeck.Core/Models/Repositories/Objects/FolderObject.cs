using MediaDeck.Core.Primitives;

namespace MediaDeck.Core.Models.Repositories.Objects;

public partial class FolderObject : IExpandableTreeNode {
	private bool _isExpanded;

	public string FolderPath {
		get;
		set;
	}

	public FolderObject? Parent {
		get;
		set;
	}

	public FolderObject[] ChildFolders {
		get;
		set;
	}

	public string FolderName {
		get;
		set;
	}

	public long FileCount {
		get;
		set;
	}

	/// <summary>
	/// ツリー上で展開されているかどうかを取得または設定します。
	/// </summary>
	public bool IsExpanded {
		get {
			return this._isExpanded;
		}
		set {
			if (this._isExpanded == value) {
				return;
			}
			this._isExpanded = value;
			this.IsExpandedChanged?.Invoke(this, EventArgs.Empty);
		}
	}

	/// <inheritdoc />
	public event EventHandler? IsExpandedChanged;

	/// <inheritdoc />
	string IExpandableTreeNode.NodePath {
		get {
			return this.FolderPath;
		}
	}

	/// <inheritdoc />
	IEnumerable<IExpandableTreeNode> IExpandableTreeNode.ChildNodes {
		get {
			return this.ChildFolders;
		}
	}

	public FolderObject(FolderObject? parent, string currentPath, ValueCountPair<string>[] directories) {
		this.Parent = parent;
		this.FolderPath = currentPath;

		// 子フォルダを設定する。フォルダ数 n に対して O(n×深さ) で済むよう、
		// 全件の総当たりではなく、パスの親をたどって一覧に含まれる祖先を探す
		var allPaths = new HashSet<string>(directories.Select(x => x.Value), StringComparer.Ordinal);
		var childPaths = new List<string>();
		var childPathSet = new HashSet<string>(StringComparer.Ordinal);
		foreach (var dir in directories) {
			if (dir.Value == this.FolderPath || childPathSet.Contains(dir.Value)) {
				// 自分自身と重複は除外
				continue;
			}
			if (this.FindNearestAncestorOrSelf(GetParentPath(dir.Value), allPaths) != null) {
				// 一覧の中に親（自分より深いもの）が含まれている
				continue;
			}
			childPaths.Add(dir.Value);
			childPathSet.Add(dir.Value);
		}

		// 各フォルダを、それ自身または祖先にあたる子フォルダへ振り分ける
		var descendantsByChild = childPaths.ToDictionary(x => x, _ => new List<ValueCountPair<string>>(), StringComparer.Ordinal);
		foreach (var dir in directories) {
			if (this.FindNearestAncestorOrSelf(dir.Value, childPathSet) is { } childPath) {
				descendantsByChild[childPath].Add(dir);
			}
		}
		this.ChildFolders = [.. childPaths.Select(x => new FolderObject(this, x, [.. descendantsByChild[x]]))];

		if (parent == null) {
			this.FolderName = "PC";
		} else {
			if (string.IsNullOrWhiteSpace(parent.FolderPath)) {
				this.FolderName = this.FolderPath;
			} else {
				this.FolderName = this.FolderPath.Replace($"{parent.FolderPath}{Path.DirectorySeparatorChar}", "");
			}
		}
		this.FileCount = directories.Sum(x => x.Count);
	}

	/// <summary>
	/// 指定パス自身から親方向へたどり、このフォルダより深い範囲で <paramref name="candidates"/> に含まれる最初のパスを返します。
	/// </summary>
	/// <param name="path">開始パス。</param>
	/// <param name="candidates">探すパスの集合。</param>
	/// <returns>見つかったパス。見つからない場合は <c>null</c>。</returns>
	private string? FindNearestAncestorOrSelf(string path, HashSet<string> candidates) {
		var current = path;
		while (current.Length > this.FolderPath.Length) {
			if (candidates.Contains(current)) {
				return current;
			}
			current = GetParentPath(current);
		}
		return null;
	}

	/// <summary>
	/// 区切り文字で 1 階層上のパスを返します。区切り文字がない場合は空文字（ルート）を返します。
	/// </summary>
	/// <param name="path">対象パス。</param>
	/// <returns>1 階層上のパス。</returns>
	private static string GetParentPath(string path) {
		var index = path.LastIndexOf(Path.DirectorySeparatorChar);
		return index < 0 ? string.Empty : path[..index];
	}
}