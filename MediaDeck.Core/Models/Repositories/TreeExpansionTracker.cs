using MediaDeck.Core.Models.Repositories.Objects;

namespace MediaDeck.Core.Models.Repositories;

/// <summary>
/// リポジトリツリーの展開状態を、タブ状態に保存されたパス一覧と同期します。
/// ツリーを再構築しても、アプリを再起動しても、利用者が開いたノードを開いたままにするため。
/// </summary>
/// <param name="expandedPaths">展開しているノードのパス一覧（タブ状態として永続化される）。</param>
/// <param name="comparer">パスの比較方法。</param>
public sealed class TreeExpansionTracker(ObservableList<string> expandedPaths, StringComparer comparer) {
	private IExpandableTreeNode? _trackedRoot;

	/// <summary>
	/// 保存されているパス一覧に従って、新しいツリーの各ノードの展開状態を設定します。
	/// </summary>
	/// <param name="root">展開状態を設定するツリーのルート。</param>
	public void Apply(IExpandableTreeNode root) {
		var paths = new HashSet<string>(expandedPaths, comparer);
		foreach (var node in EnumerateDescendants(root)) {
			node.IsExpanded = paths.Contains(node.NodePath);
		}
	}

	/// <summary>
	/// 指定したツリーの展開状態の追跡を開始します。それまで追跡していたツリーの追跡は終了します。
	/// 追跡開始時に、ツリーに存在しないパスを一覧から取り除き、ツリーの展開状態と一覧を一致させます。
	/// </summary>
	/// <param name="root">追跡するツリーのルート。</param>
	public void Track(IExpandableTreeNode root) {
		if (this._trackedRoot != null) {
			// 差し替え後に旧ツリーのノードが変化しても、一覧に反映しない
			foreach (var node in EnumerateDescendants(this._trackedRoot)) {
				node.IsExpandedChanged -= this.OnIsExpandedChanged;
			}
		}
		this._trackedRoot = root;

		var nodes = EnumerateDescendants(root).ToArray();
		var current = nodes.Where(x => x.IsExpanded).Select(x => x.NodePath).Order(StringComparer.Ordinal).ToArray();
		if (!expandedPaths.SequenceEqual(current, comparer)) {
			expandedPaths.Clear();
			expandedPaths.AddRange(current);
		}
		foreach (var node in nodes) {
			node.IsExpandedChanged += this.OnIsExpandedChanged;
		}
	}

	/// <summary>
	/// パス一覧のうち、変更前のパス（とその配下）を変更後のパスに書き換えます。
	/// </summary>
	/// <param name="paths">書き換えるパス一覧。</param>
	/// <param name="oldPath">変更前のパス。</param>
	/// <param name="newPath">変更後のパス。</param>
	/// <param name="separator">パスの区切り文字。</param>
	/// <param name="comparison">パスの比較方法。</param>
	public static void ApplyPathChange(ObservableList<string> paths, string oldPath, string newPath, char separator, StringComparison comparison) {
		for (var i = 0; i < paths.Count; i++) {
			var path = paths[i];
			if (string.Equals(path, oldPath, comparison) || path.StartsWith($"{oldPath}{separator}", comparison)) {
				paths[i] = $"{newPath}{path[oldPath.Length..]}";
			}
		}
	}

	/// <summary>
	/// ノードの展開状態の変化をパス一覧に反映します。
	/// </summary>
	/// <param name="sender">展開状態が変化したノード。</param>
	/// <param name="e">イベント引数。</param>
	private void OnIsExpandedChanged(object? sender, EventArgs e) {
		if (sender is not IExpandableTreeNode node) {
			return;
		}
		var index = -1;
		for (var i = 0; i < expandedPaths.Count; i++) {
			if (comparer.Equals(expandedPaths[i], node.NodePath)) {
				index = i;
				break;
			}
		}
		if (node.IsExpanded && index < 0) {
			expandedPaths.Add(node.NodePath);
		} else if (!node.IsExpanded && index >= 0) {
			expandedPaths.RemoveAt(index);
		}
	}

	/// <summary>
	/// ルートを除く全ノードを列挙します。ルートはツリー上に表示されないため対象外とします。
	/// </summary>
	/// <param name="root">ツリーのルート。</param>
	/// <returns>ルート配下の全ノード。</returns>
	private static IEnumerable<IExpandableTreeNode> EnumerateDescendants(IExpandableTreeNode root) {
		var stack = new Stack<IExpandableTreeNode>(root.ChildNodes);
		while (stack.TryPop(out var node)) {
			yield return node;
			foreach (var child in node.ChildNodes) {
				stack.Push(child);
			}
		}
	}
}