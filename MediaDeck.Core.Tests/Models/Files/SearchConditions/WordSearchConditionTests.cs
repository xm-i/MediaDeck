using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.SearchConditions;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

/// <summary>
///     <see cref="WordSearchCondition"/> のテストクラスです。
/// </summary>
public class WordSearchConditionTests {
	[Fact]
	public void Word_ThrowsWhenNotInitialized() {
		var condition = new WordSearchCondition();
		Should.Throw<InvalidOperationException>(() => _ = condition.Word);
	}

	[Fact]
	public void DisplayText_ShowsWord() {
		var condition = new WordSearchCondition { Word = "sunset" };
		condition.DisplayText.ShouldBe("Word=sunset");
	}

	[Fact]
	public void WherePredicate_IsNotNull() {
		var condition = new WordSearchCondition { Word = "test" };
		condition.WherePredicate.ShouldNotBeNull();
	}

	[Theory]
	[InlineData("sun", true)]
	[InlineData("xyz", false)]
	public void IsMatchForSuggest_MatchesCorrectly(string searchWord, bool expected) {
		var condition = new WordSearchCondition { Word = "sunset" };
		condition.IsMatchForSuggest(searchWord).ShouldBe(expected);
	}

	/// <summary>
	/// 入力中の文字列の候補の判定で、大文字小文字・全角半角の違いを無視し、ひらがなとカタカナは区別することを検証します。
	/// </summary>
	/// <param name="word">条件の単語</param>
	/// <param name="searchWord">入力中の文字列</param>
	[Theory]
	[InlineData("Sunset", "sun", true)]
	[InlineData("МОСКВА", "москва", true)]
	[InlineData("ＰＨＯＴＯ", "photo", true)]
	[InlineData("カメラ", "ｶﾒ", true)]
	[InlineData("カメラ", "かめ", false)]
	public void IsMatchForSuggest_IgnoresCaseAndWidth(string word, string searchWord, bool expected) {
		var condition = new WordSearchCondition { Word = word };
		condition.IsMatchForSuggest(searchWord).ShouldBe(expected);
	}

	/// <summary>
	/// SQLite で実行したキーワード検索が、SQLite の <c>LIKE</c> の範囲で ASCII の大文字小文字だけを同一視し、
	/// 単語中の <c>%</c>、<c>_</c>、<c>\</c> をそのままの文字として探すことを検証します。
	/// キリル文字・アクセント付き文字の大文字小文字、全角半角、ひらがなカタカナは区別する（行ごとにアプリの関数を呼ばないため）。
	/// </summary>
	/// <param name="word">検索する単語</param>
	/// <param name="expectedIds">一致するメディアの ID</param>
	[Theory]
	[InlineData("pictures", new long[] { 1, 2, 4, 5, 6, 7 })]
	[InlineData("Москва", new long[] { 1 })]
	[InlineData("москва", new long[0])]
	[InlineData("Café", new long[] { 2 })]
	[InlineData("CAFÉ", new long[0])]
	[InlineData("ＰＨＯＴＯ", new long[] { 3 })]
	[InlineData("photo", new long[0])]
	[InlineData("カメラ", new long[] { 3 })]
	[InlineData("かめら", new long[0])]
	[InlineData("100%", new long[] { 4 })]
	[InlineData("a_b", new long[] { 6 })]
	[InlineData(@"Pictures\a", new long[] { 6, 7 })]
	[InlineData("ウキョウ", new long[] { 5 })]
	public async Task WherePredicate_OnSqlite_MatchesWithLikeAndEscapesWildcards(string word, long[] expectedIds) {
		using var factory = new SqliteTestDbFactory();
		await using (var context = factory.CreateDbContext()) {
			context.MediaItems.AddRange(
				CreateMediaItem(1, @"C:\Pictures\Москва.jpg"),
				CreateMediaItem(2, @"C:\Pictures\Café.jpg"),
				CreateMediaItem(3, @"C:\ＰＨＯＴＯ\カメラ.jpg"),
				CreateMediaItem(4, @"C:\Pictures\100%.jpg"),
				CreateMediaItem(5, @"C:\Pictures\5.jpg", "トウキョウタワー"),
				CreateMediaItem(6, @"C:\Pictures\a_b.jpg"),
				CreateMediaItem(7, @"C:\Pictures\axb 1000.jpg"));
			await context.SaveChangesAsync();
		}

		await using var query = factory.CreateDbContext();
		var condition = new WordSearchCondition { Word = word };
		var ids = await query.MediaItems
			.Where(condition.WherePredicate!)
			.Select(x => x.MediaItemId)
			.OrderBy(x => x)
			.ToArrayAsync();

		ids.ShouldBe(expectedIds);
	}

	/// <summary>
	/// テスト用のメディアを作ります。
	/// </summary>
	/// <param name="id">メディアの ID</param>
	/// <param name="filePath">ファイルパス</param>
	/// <param name="positionName">場所の表示名（省略時は場所なし）</param>
	/// <returns>メディア</returns>
	private static MediaItem CreateMediaItem(long id, string filePath, string? positionName = null) {
		return new MediaItem {
			MediaType = MediaType.Image,
			MediaItemId = id,
			FilePath = filePath,
			DirectoryPath = Path.GetDirectoryName(filePath) ?? string.Empty,
			Description = string.Empty,
			IsUnderFolderGroup = false,
			Position = positionName is null ? null : new Position { Latitude = id, Longitude = id, DisplayName = positionName, Addresses = [], NameDetails = [], MediaItems = [] },
		};
	}
}