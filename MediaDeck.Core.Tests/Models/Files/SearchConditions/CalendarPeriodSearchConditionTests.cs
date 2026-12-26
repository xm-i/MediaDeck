using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Calendar;
using MediaDeck.Core.Models.Files.SearchConditions;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

/// <summary>
/// <see cref="CalendarPeriodSearchCondition"/> のテスト。
/// </summary>
public sealed class CalendarPeriodSearchConditionTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();

	/// <inheritdoc />
	public void Dispose() {
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 期間の始まりを含み、終わりを含まないことと、除外の条件・日時なしの条件が日時のないファイルを正しく扱うことを検証します。
	/// </summary>
	[Fact]
	public async Task WherePredicate_MatchesItemsInPeriod() {
		await TestMediaItems.SeedAsync(this._dbFactory,
			TestMediaItems.Create(1, configure: x => x.TakenTime = new DateTime(2026, 11, 15).AddTicks(-1)),
			TestMediaItems.Create(2, configure: x => x.TakenTime = new DateTime(2026, 11, 15)),
			TestMediaItems.Create(3, configure: x => x.TakenTime = new DateTime(2026, 11, 16).AddTicks(-1)),
			TestMediaItems.Create(4, configure: x => x.TakenTime = new DateTime(2026, 11, 16)),
			TestMediaItems.Create(5, configure: x => x.TakenTime = new DateTime(2026, 12, 1)),
			TestMediaItems.Create(6));

		(await this.SearchAsync(Create(2026, 11, 15))).ShouldBe([2, 3]);
		(await this.SearchAsync(Create(2026, 11))).ShouldBe([1, 2, 3, 4]);
		(await this.SearchAsync(Create(2026))).ShouldBe([1, 2, 3, 4, 5]);
		(await this.SearchAsync((CalendarPeriodSearchCondition)Create(2026, 11).WithExcluded(true))).ShouldBe([5, 6]);
		(await this.SearchAsync(CalendarPeriodSearchCondition.Create(CalendarDateBasis.TakenTime, null))).ShouldBe([6]);
		// 保存された値が壊れていても、例外にせず 0 件にする
		(await this.SearchAsync(Create(2026, 2, 30))).ShouldBeEmpty();
	}

	/// <summary>
	/// 基準に選んだ日時で絞り込むことと、撮影日時以外には日時のないファイルがないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(CalendarDateBasis.TakenTime, 1)]
	[InlineData(CalendarDateBasis.CreationTime, 2)]
	[InlineData(CalendarDateBasis.ModifiedTime, 3)]
	[InlineData(CalendarDateBasis.RegisteredTime, 4)]
	[InlineData(CalendarDateBasis.LastAccessTime, 5)]
	public async Task WherePredicate_UsesSelectedBasis(CalendarDateBasis basis, int month) {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1, configure: x => {
			x.TakenTime = new DateTime(2026, 1, 1);
			x.CreationTime = new DateTime(2026, 2, 1);
			x.ModifiedTime = new DateTime(2026, 3, 1);
			x.RegisteredTime = new DateTime(2026, 4, 1);
			x.LastAccessTime = new DateTime(2026, 5, 1);
		}));

		for (var i = 1; i <= 5; i++) {
			(await this.SearchAsync(Create(2026, i, basis: basis))).Length.ShouldBe(i == month ? 1 : 0);
		}
		(await this.SearchAsync(CalendarPeriodSearchCondition.Create(basis, null))).ShouldBeEmpty();
	}

	/// <summary>
	/// 閲覧日時では、期間の中で 1 回でも開いたファイルを 1 件ずつ探し、日時なしでは開いた記録のないファイルを探すことを検証します。
	/// </summary>
	[Fact]
	public async Task WherePredicate_ViewedTime_MatchesAnyView() {
		await TestMediaItems.SeedAsync(this._dbFactory, TestMediaItems.Create(1), TestMediaItems.Create(2), TestMediaItems.Create(3));
		await using (var db = await this._dbFactory.CreateDbContextAsync()) {
			db.MediaItemViewHistories.AddRange(
				View(1, new DateTime(2026, 11, 15)),
				View(1, new DateTime(2026, 11, 15, 12, 0, 0)),
				View(1, new DateTime(2026, 11, 20)),
				View(2, new DateTime(2026, 11, 16)));
			await db.SaveChangesAsync();
		}

		(await this.SearchAsync(Create(2026, 11, 15, CalendarDateBasis.ViewedTime))).ShouldBe([1]);
		(await this.SearchAsync(Create(2026, 11, 20, CalendarDateBasis.ViewedTime))).ShouldBe([1]);
		(await this.SearchAsync(Create(2026, 11, basis: CalendarDateBasis.ViewedTime))).ShouldBe([1, 2]);
		(await this.SearchAsync((CalendarPeriodSearchCondition)Create(2026, 11, 15, CalendarDateBasis.ViewedTime).WithExcluded(true))).ShouldBe([2, 3]);
		(await this.SearchAsync(CalendarPeriodSearchCondition.Create(CalendarDateBasis.ViewedTime, null))).ShouldBe([3]);

		static MediaItemViewHistory View(long id, DateTime viewedTime) {
			return new() {
				MediaItemId = id,
				ViewedTime = viewedTime,
				ViewSource = MediaViewSource.DetailViewer
			};
		}
	}

	/// <summary>
	/// 期間の条件を OR のすべての行に加えることを検証します。
	/// </summary>
	[Fact]
	public void ApplyToAllRows_AddsToEveryRow() {
		var word1 = new WordSearchCondition { Word = "a" };
		var word2 = new WordSearchCondition { Word = "b" };
		List<ISearchCondition> conditions = [word1, new OrSeparatorSearchCondition(), word2];

		CalendarPeriodSearchCondition.ApplyToAllRows(conditions, CalendarDateBasis.TakenTime, new CalendarPeriod(2026, 11));

		var rows = SearchConditionRows.Split(conditions);
		rows.Count.ShouldBe(2);
		foreach (var (row, word) in rows.Zip([word1, word2])) {
			row.ShouldContain(word);
			row.OfType<CalendarPeriodSearchCondition>().ShouldHaveSingleItem().GetPeriod().ShouldBe(new CalendarPeriod(2026, 11));
		}
	}

	/// <summary>
	/// 加える期間を丸ごと含む条件だけを置き換え、意味が変わる条件（別の期間・別の基準・除外）は残すことを検証します。
	/// </summary>
	[Fact]
	public void ApplyToAllRows_ReplacesOnlyContainingPeriod() {
		var otherBasis = Create(2026, basis: CalendarDateBasis.CreationTime);
		var excluded = Create(2026).WithExcluded(true);
		List<ISearchCondition> conditions = [Create(2026, 11), otherBasis, excluded];

		CalendarPeriodSearchCondition.ApplyToAllRows(conditions, CalendarDateBasis.TakenTime, new CalendarPeriod(2026, 11, 15));
		conditions.OfType<CalendarPeriodSearchCondition>().Select(x => x.GetPeriod()).ShouldBe([new CalendarPeriod(2026, 11, 15), new CalendarPeriod(2026), new CalendarPeriod(2026)], ignoreOrder: true);
		conditions.ShouldContain(otherBasis);
		conditions.ShouldContain(excluded);

		// 日の条件を年の条件で置き換えると、絞り込みが緩くなってしまう
		CalendarPeriodSearchCondition.ApplyToAllRows(conditions, CalendarDateBasis.TakenTime, new CalendarPeriod(2026));
		conditions.OfType<CalendarPeriodSearchCondition>().Count().ShouldBe(4);
	}

	/// <summary>
	/// すべての行に入っている条件を外し、ほかの条件はそのまま残すことを検証します。
	/// </summary>
	[Fact]
	public void RemoveFromAllRows_UndoesApply() {
		var word1 = new WordSearchCondition { Word = "a" };
		var word2 = new WordSearchCondition { Word = "b" };
		var separator = new OrSeparatorSearchCondition();
		List<ISearchCondition> conditions = [word1, separator, word2];
		CalendarPeriodSearchCondition.ApplyToAllRows(conditions, CalendarDateBasis.TakenTime, new CalendarPeriod(2026, 11, 15));

		var removed = CalendarPeriodSearchCondition.RemoveFromAllRows(conditions);

		removed.ShouldNotBeNull().GetPeriod().ShouldBe(new CalendarPeriod(2026, 11, 15));
		conditions.ShouldBe([word1, separator, word2]);
		CalendarPeriodSearchCondition.RemoveFromAllRows(conditions).ShouldBeNull();
	}

	/// <summary>
	/// 一部の行だけにある条件と除外の条件は、利用者が組み合わせたものとして残すことを検証します。
	/// </summary>
	[Fact]
	public void RemoveFromAllRows_KeepsConditionsComposedByUser() {
		List<ISearchCondition> partial = [Create(2026, 11), new OrSeparatorSearchCondition(), new WordSearchCondition { Word = "a" }];
		CalendarPeriodSearchCondition.RemoveFromAllRows(partial).ShouldBeNull();
		partial.Count.ShouldBe(3);

		List<ISearchCondition> excluded = [Create(2026, 11).WithExcluded(true)];
		CalendarPeriodSearchCondition.RemoveFromAllRows(excluded).ShouldBeNull();
		excluded.Count.ShouldBe(1);
	}

	/// <summary>
	/// 検索条件の表示に、基準の名前と期間を出すことを検証します。
	/// </summary>
	[Fact]
	public void Format_ShowsBasisAndPeriod() {
		using var _ = new TestCultureScope("en-US");
		var strings = new StubStringProvider();

		var period = SearchConditionDisplayHelper.Format(Create(2026, 11, basis: CalendarDateBasis.ModifiedTime), strings);
		period.Kind.ShouldBe(SearchConditionKind.CalendarPeriod);
		period.KindName.ShouldBe("ModifiedTime");
		period.Value.ShouldBe("November 2026");

		var undated = SearchConditionDisplayHelper.Format(CalendarPeriodSearchCondition.Create(CalendarDateBasis.TakenTime, null), strings);
		undated.KindName.ShouldBe("TakenTime");
		undated.Value.ShouldBe("SearchToken_CalendarPeriodNone");
	}

	/// <summary>
	/// 期間の検索条件を作ります。
	/// </summary>
	private static CalendarPeriodSearchCondition Create(int year, int? month = null, int? day = null, CalendarDateBasis basis = CalendarDateBasis.TakenTime) {
		return CalendarPeriodSearchCondition.Create(basis, new CalendarPeriod(year, month, day));
	}

	/// <summary>
	/// 条件に一致するファイルの ID を取得します。
	/// </summary>
	private async Task<long[]> SearchAsync(CalendarPeriodSearchCondition condition) {
		await using var db = await this._dbFactory.CreateDbContextAsync();
		return await db.MediaItems.Where([condition]).Select(x => x.MediaItemId).OrderBy(x => x).ToArrayAsync();
	}
}