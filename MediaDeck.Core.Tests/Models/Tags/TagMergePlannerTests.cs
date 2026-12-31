using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Tags;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Tags;

/// <summary>
/// <see cref="TagMergePlanner"/> の、エイリアスのまとめ方のテスト。
/// </summary>
public sealed class TagMergePlannerTests {
	/// <summary>
	/// 元のタグの名前とエイリアスを、重複なしで統合先のエイリアスに加えることを検証します。
	/// </summary>
	/// <param name="source">元のタグ（「名前/読み」を「,」で区切ったもの。先頭がタグ名で、残りがエイリアス）</param>
	/// <param name="target">統合先のタグ（書き方は元のタグと同じ）</param>
	/// <param name="expected">統合後のエイリアス。増えるものに「+」、読みが付くものに「*」を付ける</param>
	[Theory]
	[InlineData("ネコ/ねこ", "猫/ねこ", "+ネコ/ねこ")]
	[InlineData("ネコ", "猫,キャット", "キャット,+ネコ")]
	[InlineData("ネコ,キャット,にゃんこ/にゃんこ", "猫,キャット", "キャット,+ネコ,+にゃんこ/にゃんこ")]
	// 統合先の名前と同じエイリアスは増やさない。英字の大文字と小文字は、タグ名と同じく区別しない
	[InlineData("ネコ,猫,CAT", "猫,cat", "cat,+ネコ")]
	// すでにあるエイリアスに読みがなければ、読みだけを補う
	[InlineData("ネコ/ねこ", "猫,ネコ", "*ネコ/ねこ")]
	[InlineData("ネコ/ねこ", "猫,ネコ/ねこ", "ネコ/ねこ")]
	[InlineData("ネコ", "猫,ネコ/ねこ", "ネコ/ねこ")]
	// 読みが違うときは、どちらの読みでも見つかるように両方残す
	[InlineData("日本/にほん", "Japan,日本/にっぽん", "日本/にっぽん,+日本/にほん")]
	// 元のタグの中の重複もまとめる
	[InlineData("ネコ,ネコ/ねこ", "猫", "+ネコ/ねこ")]
	// 空のままのエイリアスは移さない。統合先のものは、そのまま残す
	[InlineData("ネコ, ", "猫,", ",+ネコ")]
	public void Create_MergesAliases(string source, string target, string expected) {
		using var sourceTag = CreateTag(1, source);
		using var targetTag = CreateTag(2, target);

		var plan = TagMergePlanner.Create(sourceTag, targetTag, [sourceTag, targetTag]);

		string.Join(',', plan.Aliases.Select(Format)).ShouldBe(expected);
	}

	private static string Format(TagMergeAlias alias) {
		var prefix = alias.Change switch {
			TagMergeAliasChange.Added => "+",
			TagMergeAliasChange.RubyFilled => "*",
			_ => string.Empty,
		};
		return $"{prefix}{alias.Alias}{(alias.Ruby == null ? string.Empty : $"/{alias.Ruby}")}";
	}

	private static TagModel CreateTag(int id, string text) {
		var names = text.Split(',').Select(x => x.Split('/')).Select(x => (Name: x[0], Ruby: x.ElementAtOrDefault(1))).ToArray();
		return new TagModel {
			TagId = id,
			TagName = names[0].Name,
			Ruby = names[0].Ruby,
			TagAliases = [.. names.Skip(1).Select(x => new TagAliasModel { Alias = x.Name, Ruby = x.Ruby })],
		};
	}
}