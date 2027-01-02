using System.Globalization;
using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.Filter;

/// <summary>
/// <see cref="DateTimeFilterExpressions"/> の単体テスト。
/// </summary>
public sealed class DateTimeFilterExpressionsTests {
	private static readonly DateOnly _today = new(2026, 3, 31);

	/// <summary>
	/// 今日からさかのぼる範囲の境目の日が、単位ごとに正しく求められることを検証します。
	/// </summary>
	/// <param name="amount">長さ</param>
	/// <param name="unit">単位</param>
	/// <param name="boundary">「以内」に含まれる最初の日</param>
	[Theory]
	[InlineData(30, DateTimeFilterUnit.Day, "2026-03-01")]
	[InlineData(2, DateTimeFilterUnit.Week, "2026-03-17")]
	// 1 か月前に同じ日がないときは、その月の最後の日になる
	[InlineData(1, DateTimeFilterUnit.Month, "2026-02-28")]
	[InlineData(1, DateTimeFilterUnit.Year, "2025-03-31")]
	public void Relative_BoundaryDayIsWithinAndNotBefore(int amount, DateTimeFilterUnit unit, string boundary) {
		var first = DateTime.Parse(boundary, CultureInfo.InvariantCulture);
		var within = Compile(DateTimeFilterMode.Within, amount, unit);
		var before = Compile(DateTimeFilterMode.Before, amount, unit);

		within(first).ShouldBeTrue();
		within(first.AddTicks(-1)).ShouldBeFalse();
		before(first).ShouldBeFalse();
		before(first.AddTicks(-1)).ShouldBeTrue();
	}

	/// <summary>
	/// 「以内」に、今日の終わりまでを含め、明日以降を含めないことを検証します。
	/// </summary>
	[Fact]
	public void Within_EndsAtEndOfToday() {
		var within = Compile(DateTimeFilterMode.Within, 1, DateTimeFilterUnit.Day);

		within(new DateTime(2026, 4, 1).AddTicks(-1)).ShouldBeTrue();
		within(new DateTime(2026, 4, 1)).ShouldBeFalse();
	}

	/// <summary>
	/// 日付で表せる範囲を超えてさかのぼっても、例外にならないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(DateTimeFilterUnit.Day)]
	[InlineData(DateTimeFilterUnit.Week)]
	[InlineData(DateTimeFilterUnit.Month)]
	[InlineData(DateTimeFilterUnit.Year)]
	public void Relative_TooLong_IsClamped(DateTimeFilterUnit unit) {
		Compile(DateTimeFilterMode.Within, int.MaxValue, unit)(new DateTime(1900, 1, 1)).ShouldBeTrue();
		Compile(DateTimeFilterMode.Before, int.MaxValue, unit)(new DateTime(1900, 1, 1)).ShouldBeFalse();
	}

	/// <summary>
	/// 長さや期間が決まっていないフィルターには、何も一致しないことを検証します。
	/// </summary>
	[Theory]
	[InlineData(DateTimeFilterMode.Range)]
	[InlineData(DateTimeFilterMode.Within)]
	[InlineData(DateTimeFilterMode.Before)]
	public void MissingPeriod_MatchesNothing(DateTimeFilterMode mode) {
		Compile(mode, null, DateTimeFilterUnit.Day)(new DateTime(2026, 3, 31)).ShouldBeFalse();
	}

	private static Func<DateTime, bool> Compile(DateTimeFilterMode mode, int? amount, DateTimeFilterUnit unit) {
		var filter = new DateTimeFilterItemObject { Target = DateTimeFilterTarget.TakenTime, Mode = mode, Amount = amount, Unit = unit };
		var predicate = DateTimeFilterExpressions.Build(filter, _today).Compile();
		return time => predicate(TestMediaItems.Create(1, configure: x => x.TakenTime = time));
	}
}