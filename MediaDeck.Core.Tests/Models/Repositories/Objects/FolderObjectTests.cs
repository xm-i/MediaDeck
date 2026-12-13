using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Core.Primitives;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Repositories.Objects;

/// <summary>
///     <see cref="FolderObject"/> のテストクラスです。
/// </summary>
public class FolderObjectTests {
	private static readonly char Sep = Path.DirectorySeparatorChar;

	/// <summary>
	///     空のディレクトリリストでルートノードが正しく構築されることを確認します。
	/// </summary>
	[Fact]
	public void Constructor_EmptyList_CreatesRootWithNoChildren() {
		// Arrange & Act
		var root = new FolderObject(null, "", []);

		// Assert
		root.FolderName.ShouldBe("PC");
		root.FolderPath.ShouldBe("");
		root.ChildFolders.ShouldBeEmpty();
		root.FileCount.ShouldBe(0);
		root.Parent.ShouldBeNull();
	}

	/// <summary>
	///     単一のディレクトリでルートの子ノードが1つ作られることを確認します。
	/// </summary>
	[Fact]
	public void Constructor_SingleDirectory_CreatesOneChild() {
		// Arrange
		var path = $"C:{Sep}Photos";
		var dirs = new[] { new ValueCountPair<string>("", 5), new ValueCountPair<string>(path, 5) };

		// Act
		var root = new FolderObject(null, "", dirs);

		// Assert
		root.ChildFolders.Count.ShouldBe(1);
		root.ChildFolders[0].FolderPath.ShouldBe(path);
		root.ChildFolders[0].FolderName.ShouldBe(path);
		root.FileCount.ShouldBe(10);
	}

	/// <summary>
	///     ネストしたディレクトリで階層が正しく構築されることを確認します。
	/// </summary>
	[Fact]
	public void Constructor_NestedDirectories_CreatesHierarchy() {
		// Arrange
		var parentPath = $"C:{Sep}Photos";
		var childPath = $"C:{Sep}Photos{Sep}2024";
		var dirs = new[] {
			new ValueCountPair<string>("", 8),
			new ValueCountPair<string>(parentPath, 3),
			new ValueCountPair<string>(childPath, 5)
		};

		// Act
		var root = new FolderObject(null, "", dirs);

		// Assert
		root.ChildFolders.Count.ShouldBe(1);
		var parent = root.ChildFolders[0];
		parent.FolderPath.ShouldBe(parentPath);
		parent.ChildFolders.Count.ShouldBe(1);
		parent.ChildFolders[0].FolderPath.ShouldBe(childPath);
	}

	/// <summary>
	///     子ノードのFolderNameが親パスを除去した名前になることを確認します。
	/// </summary>
	[Fact]
	public void Constructor_ChildFolderName_ExcludesParentPath() {
		// Arrange
		var parentPath = $"C:{Sep}Photos";
		var childPath = $"C:{Sep}Photos{Sep}Summer";
		var dirs = new[] {
			new ValueCountPair<string>(parentPath, 2),
			new ValueCountPair<string>(childPath, 3)
		};

		// Act
		var parent = new FolderObject(null, "", dirs);
		var child = parent.ChildFolders[0]; // C:\Photos
		var grandchild = child.ChildFolders[0]; // C:\Photos\Summer

		// Assert
		grandchild.FolderName.ShouldBe("Summer");
	}

	/// <summary>
	///     分岐を含む多数のフォルダで、各フォルダが直近の祖先の下に 1 回だけ配置され、件数が合計されることを確認します。
	/// </summary>
	[Fact]
	public void Constructor_ManyBranchingDirectories_BuildsExpectedHierarchy() {
		// Arrange: C:\Root\A{i}\B{j}（A{i} と C:\Root は分岐ノードとして件数 0）
		var dirs = new List<ValueCountPair<string>> {
			new("", 0),
			new($"C:{Sep}Root", 0)
		};
		for (var i = 0; i < 50; i++) {
			dirs.Add(new($"C:{Sep}Root{Sep}A{i}", 0));
			for (var j = 0; j < 20; j++) {
				dirs.Add(new($"C:{Sep}Root{Sep}A{i}{Sep}B{j}", 1));
			}
		}

		// Act
		var root = new FolderObject(null, "", [.. dirs]);

		// Assert
		root.FileCount.ShouldBe(1000);
		var rootFolder = root.ChildFolders.ShouldHaveSingleItem();
		rootFolder.FolderPath.ShouldBe($"C:{Sep}Root");
		rootFolder.ChildFolders.Count.ShouldBe(50);
		rootFolder.ChildFolders.ShouldAllBe(x => x.ChildFolders.Count == 20 && x.FileCount == 20 && x.Parent == rootFolder);
		rootFolder.ChildFolders[3].ChildFolders[7].FolderName.ShouldBe("B7");
	}

	/// <summary>
	///     名前の先頭が同じでも別フォルダ（C:\Photos と C:\Photos2）は親子にならないことを確認します。
	/// </summary>
	[Fact]
	public void Constructor_SiblingWithSamePrefix_IsNotTreatedAsChild() {
		var dirs = new[] {
			new ValueCountPair<string>($"C:{Sep}Photos", 1),
			new ValueCountPair<string>($"C:{Sep}Photos2", 2)
		};

		var root = new FolderObject(null, "", dirs);

		root.ChildFolders.Select(x => x.FolderPath).ShouldBe([$"C:{Sep}Photos", $"C:{Sep}Photos2"]);
		root.ChildFolders.ShouldAllBe(x => x.ChildFolders.Count == 0);
	}

	/// <summary>
	///     IsExpandedのデフォルト値がfalseであることを確認します。
	/// </summary>
	[Fact]
	public void IsExpanded_DefaultIsFalse() {
		// Arrange & Act
		var folder = new FolderObject(null, "", []);

		// Assert
		folder.IsExpanded.ShouldBeFalse();
	}

	/// <summary>
	///     MergeFrom で同じパスのノードは使い続け、追加・削除・件数の変化が反映されることを確認します。
	/// </summary>
	[Fact]
	public void MergeFrom_KeepsExistingNodesAndAppliesChanges() {
		var root = new FolderObject(null, "", [new($"C:{Sep}A", 1), new($"C:{Sep}B", 1), new($"C:{Sep}C", 1)]);
		var a = root.ChildFolders.Single(x => x.FolderPath == $"C:{Sep}A");
		var c = root.ChildFolders.Single(x => x.FolderPath == $"C:{Sep}C");
		var changedProperties = new List<string?>();
		c.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName);

		var source = new FolderObject(null, "", [new($"C:{Sep}A", 1), new($"C:{Sep}AA", 2), new($"C:{Sep}C", 5)]);
		root.MergeFrom(source);

		root.ChildFolders.Select(x => x.FolderPath).ShouldBe([$"C:{Sep}A", $"C:{Sep}AA", $"C:{Sep}C"]);
		root.ChildFolders[0].ShouldBeSameAs(a);
		root.ChildFolders[2].ShouldBeSameAs(c);
		root.ChildFolders[1].Parent.ShouldBeSameAs(root);
		c.FileCount.ShouldBe(5);
		changedProperties.ShouldContain(nameof(FolderObject.FileCount));
		root.FileCount.ShouldBe(8);
	}

	/// <summary>
	///     MergeFrom で分岐用の中間ノードが新たに必要になった場合、子ノードがその配下へ移ることを確認します。
	/// </summary>
	[Fact]
	public void MergeFrom_WhenIntermediateNodeAppears_MovesChildUnderIt() {
		var root = new FolderObject(null, "", [new($"C:{Sep}P{Sep}X", 1)]);
		root.ChildFolders.Select(x => x.FolderPath).ShouldBe([$"C:{Sep}P{Sep}X"]);

		var source = new FolderObject(null, "", [new($"C:{Sep}P", 0), new($"C:{Sep}P{Sep}X", 1), new($"C:{Sep}P{Sep}Y", 1)]);
		root.MergeFrom(source);

		var p = root.ChildFolders.ShouldHaveSingleItem();
		p.FolderPath.ShouldBe($"C:{Sep}P");
		p.Parent.ShouldBeSameAs(root);
		p.ChildFolders.Select(x => x.FolderName).ShouldBe(["X", "Y"]);
	}

	/// <summary>
	///     MergeFrom で子ノードの並び順が変わった場合、元の順序に並べ替えられることを確認します。
	/// </summary>
	[Fact]
	public void MergeFrom_ReordersChildren() {
		var root = new FolderObject(null, "", [new($"C:{Sep}B", 1), new($"C:{Sep}C", 1)]);
		var b = root.ChildFolders[0];

		var source = new FolderObject(null, "", [new($"C:{Sep}A", 1), new($"C:{Sep}C", 1), new($"C:{Sep}D", 1)]);
		root.MergeFrom(source);

		root.ChildFolders.Select(x => x.FolderPath).ShouldBe([$"C:{Sep}A", $"C:{Sep}C", $"C:{Sep}D"]);
		root.ChildFolders.ShouldNotContain(b);
	}

	/// <summary>
	///     IsExpanded を変更すると PropertyChanged で通知されることを確認します。
	/// </summary>
	[Fact]
	public void IsExpanded_Changed_RaisesPropertyChanged() {
		var folder = new FolderObject(null, "", []);
		var changedProperties = new List<string?>();
		folder.PropertyChanged += (_, e) => changedProperties.Add(e.PropertyName);

		folder.IsExpanded = true;
		folder.IsExpanded = true;

		changedProperties.ShouldBe([nameof(FolderObject.IsExpanded)]);
	}
}