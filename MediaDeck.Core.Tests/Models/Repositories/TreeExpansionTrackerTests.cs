using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Core.Primitives;
using ObservableCollections;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Repositories;

/// <summary>
/// <see cref="TreeExpansionTracker"/> の単体テスト。
/// </summary>
public class TreeExpansionTrackerTests {
	/// <summary>
	/// テスト用のアルバムツリー（A, A/B, C）を作成します。
	/// </summary>
	private static AlbumObject CreateTree() {
		return new AlbumObject(null, "", [new ValueCountPair<string>("A", 1), new ValueCountPair<string>("A/B", 1), new ValueCountPair<string>("C", 1)]);
	}

	private static AlbumObject Find(AlbumObject root, string path) {
		var stack = new Stack<AlbumObject>([root]);
		while (stack.TryPop(out var album)) {
			if (album.AlbumPath == path) {
				return album;
			}
			foreach (var child in album.ChildAlbums) {
				stack.Push(child);
			}
		}
		throw new InvalidOperationException(path);
	}

	/// <summary>
	/// Apply で保存済みのパスに一致するノードだけが展開されることを確認します。
	/// </summary>
	[Fact]
	public void Apply_ExpandsOnlySavedPaths() {
		var paths = new ObservableList<string>(["A/B"]);
		var sut = new TreeExpansionTracker(paths, StringComparer.Ordinal);
		var root = CreateTree();

		sut.Apply(root);

		Find(root, "A/B").IsExpanded.ShouldBeTrue();
		Find(root, "A").IsExpanded.ShouldBeFalse();
		Find(root, "C").IsExpanded.ShouldBeFalse();
	}

	/// <summary>
	/// Track でツリーに存在しないパスが一覧から取り除かれることを確認します。
	/// </summary>
	[Fact]
	public void Track_RemovesPathsNotInTree() {
		var paths = new ObservableList<string>(["A", "Removed"]);
		var sut = new TreeExpansionTracker(paths, StringComparer.Ordinal);
		var root = CreateTree();
		sut.Apply(root);

		sut.Track(root);

		paths.ShouldBe(["A"]);
	}

	/// <summary>
	/// 追跡中のノードを開閉すると一覧に反映されることを確認します。
	/// </summary>
	[Fact]
	public void Track_NodeToggled_UpdatesPaths() {
		var paths = new ObservableList<string>();
		var sut = new TreeExpansionTracker(paths, StringComparer.Ordinal);
		var root = CreateTree();
		sut.Track(root);

		Find(root, "A").IsExpanded = true;
		Find(root, "A/B").IsExpanded = true;
		paths.ShouldBe(["A", "A/B"]);

		Find(root, "A").IsExpanded = false;
		paths.ShouldBe(["A/B"]);
	}

	/// <summary>
	/// 別のツリーの追跡に切り替えた後は、旧ツリーのノードの変化が一覧に反映されないことを確認します。
	/// </summary>
	[Fact]
	public void Track_AfterSwitchingTree_IgnoresOldTree() {
		var paths = new ObservableList<string>();
		var sut = new TreeExpansionTracker(paths, StringComparer.Ordinal);
		var oldRoot = CreateTree();
		sut.Track(oldRoot);
		Find(oldRoot, "A").IsExpanded = true;

		var newRoot = CreateTree();
		sut.Apply(newRoot);
		sut.Track(newRoot);
		Find(oldRoot, "A").IsExpanded = false;

		paths.ShouldBe(["A"]);
		Find(newRoot, "A").IsExpanded.ShouldBeTrue();
	}

	/// <summary>
	/// 大文字小文字を区別しない比較で、保存済みのパスが一致することを確認します。
	/// </summary>
	[Fact]
	public void Apply_WithIgnoreCaseComparer_MatchesDifferentCase() {
		var paths = new ObservableList<string>(["a"]);
		var sut = new TreeExpansionTracker(paths, StringComparer.OrdinalIgnoreCase);
		var root = CreateTree();

		sut.Apply(root);

		Find(root, "A").IsExpanded.ShouldBeTrue();
	}

	/// <summary>
	/// ApplyPathChange で変更前のパスとその配下だけが書き換えられることを確認します。
	/// </summary>
	[Fact]
	public void ApplyPathChange_RewritesSelfAndDescendantsOnly() {
		var paths = new ObservableList<string>(["Old", "Old/Child", "Older", "Other"]);

		TreeExpansionTracker.ApplyPathChange(paths, "Old", "New", '/', StringComparison.Ordinal);

		paths.ShouldBe(["New", "New/Child", "Older", "Other"]);
	}
}