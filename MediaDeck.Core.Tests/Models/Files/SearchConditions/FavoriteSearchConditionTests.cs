using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

/// <summary>
/// <see cref="FavoriteSearchCondition"/> の単体テスト。
/// </summary>
public sealed class FavoriteSearchConditionTests {
	/// <summary>
	/// 条件が空のときに付け外しでき、付けている間だけお気に入りのファイルに絞り込まれることを検証します。
	/// </summary>
	[Fact]
	public async Task ApplyAndRemove_EmptyConditions_FiltersOnlyWhileApplied() {
		using var dbFactory = new SqliteTestDbFactory();
		await TestMediaItems.SeedAsync(dbFactory,
			TestMediaItems.Create(1),
			TestMediaItems.Create(2, configure: x => x.IsFavorite = true));
		await using var db = await dbFactory.CreateDbContextAsync();
		List<ISearchCondition> conditions = [];
		FavoriteSearchCondition.IsApplied(conditions).ShouldBeFalse();

		FavoriteSearchCondition.Apply(conditions);

		FavoriteSearchCondition.IsApplied(conditions).ShouldBeTrue();
		conditions.ShouldHaveSingleItem().DisplayText.ShouldBe("prop.IsFavorite = True");
		(await db.MediaItems.Where(conditions).Select(x => x.MediaItemId).ToArrayAsync()).ShouldBe([2L]);

		FavoriteSearchCondition.Remove(conditions);

		FavoriteSearchCondition.IsApplied(conditions).ShouldBeFalse();
		conditions.ShouldBeEmpty();
	}

	/// <summary>
	/// OR の行すべてに条件を加え、外すとほかの条件と行の分かれ方が元に戻ることを検証します。
	/// </summary>
	[Fact]
	public void ApplyAndRemove_OrRows_AffectsEveryRow() {
		var word1 = new WordSearchCondition { Word = "a" };
		var word2 = new WordSearchCondition { Word = "b" };
		var separator = new OrSeparatorSearchCondition();
		List<ISearchCondition> conditions = [word1, separator, word2];

		FavoriteSearchCondition.Apply(conditions);

		FavoriteSearchCondition.IsApplied(conditions).ShouldBeTrue();
		var rows = SearchConditionRows.Split(conditions);
		rows.Count.ShouldBe(2);
		foreach (var (row, word) in rows.Zip([word1, word2])) {
			row.ShouldContain(word);
			row.OfType<PropertySearchCondition>().ShouldHaveSingleItem().PropertyName.ShouldBe(FavoriteSearchCondition.PropertyName);
		}

		FavoriteSearchCondition.Remove(conditions);

		conditions.ShouldBe([word1, separator, word2]);
	}

	/// <summary>
	/// 一部の行にしか条件がない間は、お気に入り以外も表示されるため、絞り込んでいないとみなすことを検証します。
	/// </summary>
	[Fact]
	public void IsApplied_OnlySomeRows_ReturnsFalse() {
		List<ISearchCondition> conditions = [Create("True"), new OrSeparatorSearchCondition(), new WordSearchCondition { Word = "b" }];

		FavoriteSearchCondition.IsApplied(conditions).ShouldBeFalse();

		FavoriteSearchCondition.Apply(conditions);
		FavoriteSearchCondition.IsApplied(conditions).ShouldBeTrue();
		conditions.OfType<PropertySearchCondition>().Count().ShouldBe(2);
	}

	/// <summary>
	/// 値と除外の組み合わせから、お気に入りだけになる条件かどうかを判定し、食い違う条件は重ねずに置き換えることを検証します。
	/// </summary>
	/// <param name="value">比べる値</param>
	/// <param name="isExcluded">除外の条件かどうか</param>
	/// <param name="isConfigured">比較を設定済みかどうか</param>
	/// <param name="expected">お気に入りだけになる場合は <c>true</c></param>
	[Theory]
	[InlineData("True", false, true, true)]
	[InlineData("true", false, true, true)]
	[InlineData("False", true, true, true)]
	[InlineData("False", false, true, false)]
	[InlineData("True", true, true, false)]
	[InlineData("", false, true, false)]
	[InlineData("True", false, false, false)]
	public void Apply_ReplacesContradictingCondition(string value, bool isExcluded, bool isConfigured, bool expected) {
		List<ISearchCondition> conditions = [Create(value, isExcluded, isConfigured)];

		FavoriteSearchCondition.IsApplied(conditions).ShouldBe(expected);
		FavoriteSearchCondition.Apply(conditions);

		FavoriteSearchCondition.IsApplied(conditions).ShouldBeTrue();
		conditions.Count.ShouldBe(1);
	}

	/// <summary>
	/// 外すときに、お気に入り以外の条件や「お気に入りではない」条件は残すことを検証します。
	/// </summary>
	[Fact]
	public void Remove_KeepsOtherConditions() {
		var exists = new PropertySearchCondition { PropertyName = "IsExists", Value = "True", IsConfigured = true };
		var notFavorite = Create("False");
		List<ISearchCondition> conditions = [exists, Create("True"), notFavorite];

		FavoriteSearchCondition.Remove(conditions);

		conditions.ShouldBe([exists, notFavorite]);
	}

	/// <summary>
	/// お気に入りのプロパティ検索条件を作成します。
	/// </summary>
	/// <param name="value">比べる値</param>
	/// <param name="isExcluded">除外の条件かどうか</param>
	/// <param name="isConfigured">比較を設定済みかどうか</param>
	/// <returns>検索条件</returns>
	private static PropertySearchCondition Create(string value, bool isExcluded = false, bool isConfigured = true) {
		return new PropertySearchCondition {
			PropertyName = "IsFavorite",
			Operator = SearchTypeComparison.Equal,
			Value = value,
			IsExcluded = isExcluded,
			IsConfigured = isConfigured
		};
	}
}