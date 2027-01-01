using MediaDeck.Core.Primitives;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.FileDetailManagers.Objects;

/// <summary>
/// <see cref="FileProperty"/> の単体テスト。
/// </summary>
public class FilePropertyTests {
	/// <summary>
	/// 省略できる項目を指定しない場合に、値だけを持つ項目になることを検証します。
	/// </summary>
	[Fact]
	public void Constructor_SetsIdAndTitleAndTextOnly() {
		var property = new FileProperty("Id", "Title", "Value");

		property.Id.ShouldBe("Id");
		property.Title.ShouldBe("Title");
		property.Text.ShouldBe("Value");
		property.SubText.ShouldBeNull();
		property.Description.ShouldBeNull();
		property.Breakdown.ShouldBeEmpty();
		property.HasBreakdown.ShouldBeFalse();
	}
}