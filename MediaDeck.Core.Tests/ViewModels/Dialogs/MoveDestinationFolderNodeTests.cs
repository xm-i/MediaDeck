using MediaDeck.ViewModels.Dialogs;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Dialogs;

/// <summary>
/// <see cref="MoveDestinationFolderNode"/> の単体テスト。
/// </summary>
public sealed class MoveDestinationFolderNodeTests {
	private static readonly string Root = Path.Combine(Path.GetTempPath(), "lib");

	/// <summary>
	/// ほかの登録済みフォルダの中にある登録済みフォルダはルートにせず、重複も除くことを検証します。
	/// </summary>
	[Fact]
	public void CreateRoots_ExcludesNestedAndDuplicateFolders() {
		var other = Path.Combine(Path.GetTempPath(), "other");
		var nested = Path.Combine(Root, "nested");

		var roots = MoveDestinationFolderNode.CreateRoots([Root, nested, other, Root + Path.DirectorySeparatorChar], _ => [], _ => false);

		roots.Select(x => x.FolderPath).ShouldBe([Root, other]);
		roots[0].Name.ShouldBe(Root);
	}

	/// <summary>
	/// 子フォルダは開いたときに一度だけ読み込み、読み込み後は未読み込みの子が無い状態になることを検証します。
	/// </summary>
	[Fact]
	public void LoadChildren_LoadsOnce() {
		var child = Path.Combine(Root, "child");
		var calls = 0;
		IReadOnlyList<string> GetChildren(string path) {
			calls++;
			return path == Root ? [child] : [];
		}

		var node = MoveDestinationFolderNode.CreateRoots([Root], GetChildren, path => path == Root).Single();
		node.HasUnrealizedChildren.ShouldBeTrue();

		node.LoadChildren();
		node.LoadChildren();

		calls.ShouldBe(1);
		node.HasUnrealizedChildren.ShouldBeFalse();
		node.Children.Select(x => x.Name).ShouldBe(["child"]);
		node.Children[0].FolderPath.ShouldBe(child);
		node.Children[0].HasUnrealizedChildren.ShouldBeFalse();
	}
}