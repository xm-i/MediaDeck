using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.FolderManager;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.FolderManager;

/// <summary>
/// <see cref="FolderScanRule"/> と <see cref="FolderScanScope"/> が、サブフォルダーの設定に従って対象を判定することを検証するテスト。
/// </summary>
public sealed class FolderScanScopeTests : IDisposable {
	private readonly string _root;

	/// <summary>
	/// テスト用の一時フォルダーに、サブフォルダーとファイルを作成します。
	/// </summary>
	public FolderScanScopeTests() {
		this._root = Path.Combine(Path.GetTempPath(), $"MediaDeck_FolderScanScopeTests_{Guid.NewGuid():N}");
		foreach (var directory in new[] { "Keep", Path.Combine("Skip", "Deep"), "Skip2" }) {
			Directory.CreateDirectory(this.At(directory));
		}
		foreach (var file in new[] { "top.jpg", Path.Combine("Keep", "a.jpg"), Path.Combine("Skip", "b.jpg"), Path.Combine("Skip", "Deep", "c.jpg"), Path.Combine("Skip2", "d.jpg") }) {
			File.WriteAllText(this.At(file), string.Empty);
		}
	}

	/// <summary>
	/// テスト用の一時フォルダーを削除します。
	/// </summary>
	public void Dispose() {
		TestFiles.DeleteDirectory(this._root);
	}

	/// <summary>
	/// 既定の設定では、すべてのサブフォルダーの中のファイルが対象になること。
	/// </summary>
	[Fact]
	public void Rule_Default_EnumeratesAllFiles() {
		var rule = new FolderScanRule(this.CreateFolder());

		rule.HasRestriction.ShouldBeFalse();
		rule.EnumerateFiles().Count().ShouldBe(5);
		rule.EnumerateSubfolders().ShouldBe([this.At("Keep"), this.At("Skip"), this.At("Skip2")], ignoreOrder: true);
	}

	/// <summary>
	/// 除外したフォルダーとその中は対象にならず、名前の先頭が同じだけのフォルダーは対象のままであること。大文字と小文字は区別しないこと。
	/// </summary>
	[Fact]
	public void Rule_WithExcludedFolder_SkipsItAndDescendants() {
		var rule = new FolderScanRule(this.CreateFolder(excluded: "SKIP"));

		rule.EnumerateFiles().ShouldBe([this.At("top.jpg"), this.At(Path.Combine("Keep", "a.jpg")), this.At(Path.Combine("Skip2", "d.jpg"))], ignoreOrder: true);
		rule.EnumerateSubfolders().ShouldBe([this.At("Keep"), this.At("Skip2")], ignoreOrder: true);
	}

	/// <summary>
	/// サブフォルダーを含めない場合は、直下のファイルだけが対象になり、グループにするサブフォルダーもないこと。
	/// </summary>
	[Fact]
	public void Rule_WithoutSubfolders_EnumeratesDirectFilesOnly() {
		var folder = this.CreateFolder();
		folder.IncludeSubfolders = false;
		var rule = new FolderScanRule(folder);

		rule.EnumerateFiles().ShouldBe([this.At("top.jpg")]);
		rule.EnumerateSubfolders().ShouldBeEmpty();
	}

	/// <summary>
	/// 親の設定で除外したフォルダーでも、それ自体が登録されていれば対象になること。どの登録フォルダーにもないパスは除外とみなさないこと。
	/// </summary>
	[Fact]
	public void Scope_NestedRegisteredFolder_IsNotExcluded() {
		var parent = this.CreateFolder(excluded: "Skip");
		var child = new FolderModel { FolderPath = this.At(Path.Combine("Skip", "Deep")) };
		var scope = new FolderScanScope([parent, child]);

		scope.IsExcludedFile(this.At(Path.Combine("Skip", "b.jpg"))).ShouldBeTrue();
		scope.IsExcludedFile(this.At(Path.Combine("Skip", "Deep", "c.jpg"))).ShouldBeFalse();
		scope.IsExcludedFile(this.At("top.jpg")).ShouldBeFalse();
		scope.IsExcludedFile(Path.Combine(Path.GetTempPath(), "other.jpg")).ShouldBeFalse();
	}

	private string At(string relativePath) {
		return Path.Combine(this._root, relativePath);
	}

	private FolderModel CreateFolder(string? excluded = null) {
		var folder = new FolderModel { FolderPath = this._root };
		if (excluded != null) {
			folder.ExcludedFolders.Add(this.At(excluded));
		}
		return folder;
	}
}