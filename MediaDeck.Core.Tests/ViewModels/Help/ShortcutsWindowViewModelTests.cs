using System.Xml.Linq;
using MediaDeck.Composition.Interfaces;
using MediaDeck.ViewModels.Help;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Help;

/// <summary>
/// <see cref="ShortcutsWindowViewModel"/> と <see cref="ShortcutKeyText"/> の単体テストクラス
/// </summary>
public sealed class ShortcutsWindowViewModelTests {
	/// <summary>
	/// 一覧に出す文言とキーの名前が、すべて日本語リソースにあることを確認します。
	/// </summary>
	[Fact]
	public void Groups_AllTexts_ExistInResources() {
		var resources = LoadJapaneseResources();
		var missing = new List<string>();
		var provider = new Mock<IStringProvider>();
		provider.Setup(x => x.GetString(It.IsAny<string>())).Returns((string key) => {
			if (!resources.TryGetValue(key, out var value)) {
				missing.Add(key);
			}
			return value ?? key;
		});

		using var vm = new ShortcutsWindowViewModel(provider.Object);

		missing.ShouldBeEmpty();
		vm.Groups.Count.ShouldBe(6);
		vm.Groups.ShouldAllBe(x => x.Items.Count > 0 && x.HasNote == (x.Note != string.Empty));
		vm.Groups[0].Items[0].ShouldSatisfyAllConditions(
			x => x.Keys.ShouldBe(["F1"]),
			x => x.Description.ShouldBe(resources["Shortcuts_ShowList"]));
		// メニューと同じ文言の末尾の「...」は出さない
		vm.Groups.SelectMany(x => x.Items).ShouldAllBe(x => !x.Description.EndsWith('.'));
	}

	/// <summary>
	/// 言語によって書き方が変わるキーだけがリソースの名前になり、「+」のキーもそのまま表示されることを確認します。
	/// </summary>
	/// <param name="keys">キーの組み合わせ</param>
	/// <param name="expected">期待する表示文字列</param>
	[Theory]
	[InlineData("Ctrl Shift B", "Strg+Umschalt+B")]
	[InlineData("Ctrl +", "Strg++")]
	[InlineData("F1", "F1")]
	public void Format_UsesLocalizedKeyNames(string keys, string expected) {
		var provider = new Mock<IStringProvider>();
		provider.Setup(x => x.GetString("KeyName_Ctrl")).Returns("Strg");
		provider.Setup(x => x.GetString("KeyName_Shift")).Returns("Umschalt");

		ShortcutKeyText.Format(provider.Object, keys).ShouldBe(expected);
	}

	/// <summary>
	/// 日本語リソースの文言を読み込みます。
	/// </summary>
	/// <returns>キーと文言。</returns>
	private static Dictionary<string, string> LoadJapaneseResources() {
		var directory = new DirectoryInfo(AppContext.BaseDirectory);
		while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "MediaDeck", "Strings"))) {
			directory = directory.Parent;
		}
		var path = Path.Combine(directory.ShouldNotBeNull().FullName, "MediaDeck", "Strings", "ja", "Resources.resw");
		return XDocument.Load(path).Root!.Elements("data")
			.ToDictionary(x => x.Attribute("name")!.Value, x => x.Element("value")!.Value);
	}
}