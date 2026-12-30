using MediaDeck.ViewModels.Panes.LeftPanes;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.LeftPanes;

/// <summary>
/// <see cref="LeftPaneLayout"/>（左ペインに今出しているもの）のテストクラス。
/// </summary>
public sealed class LeftPaneLayoutTests {
	/// <summary>
	/// 出しているものの組み合わせごとに、段の有無と、境目を動かせるかどうかを検証します。
	/// 境目を動かせるのは、上の段とフィルターの両方を出しているときだけです。
	/// </summary>
	/// <param name="repository">上の段を出しているかどうか。</param>
	/// <param name="sort">並べ替えを出しているかどうか。</param>
	/// <param name="group">グループを出しているかどうか。</param>
	/// <param name="filter">フィルターを出しているかどうか。</param>
	/// <param name="isOpen">左ペインを表示する想定かどうか。</param>
	/// <param name="hasConditions">下の段がある想定かどうか。</param>
	/// <param name="isSplit">境目を動かせる想定かどうか。</param>
	[Theory]
	[InlineData(false, false, false, false, false, false, false)]
	[InlineData(true, false, false, false, true, false, false)]
	[InlineData(true, true, false, false, true, true, false)]
	[InlineData(true, false, true, false, true, true, false)]
	[InlineData(true, false, false, true, true, true, true)]
	[InlineData(true, true, true, true, true, true, true)]
	[InlineData(false, true, false, false, true, true, false)]
	[InlineData(false, false, false, true, true, true, false)]
	[InlineData(false, true, true, true, true, true, false)]
	public void Properties_ReflectOpenItems(
		bool repository,
		bool sort,
		bool group,
		bool filter,
		bool isOpen,
		bool hasConditions,
		bool isSplit) {
		var layout = new LeftPaneLayout(repository, sort, group, filter);

		layout.IsOpen.ShouldBe(isOpen);
		layout.HasConditions.ShouldBe(hasConditions);
		layout.IsSplit.ShouldBe(isSplit);
	}
}