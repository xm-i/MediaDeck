using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="RateDisplayUtility"/> の単体テスト。
/// </summary>
public sealed class RateDisplayUtilityTests {
	/// <summary>
	/// 未評価（1 未満）は「—」、評価済みは評価の数だけ星が並び、最大値で頭打ちになることを検証します。
	/// </summary>
	[Theory]
	[InlineData(-1, "—")]
	[InlineData(0, "—")]
	[InlineData(1, "★")]
	[InlineData(3, "★★★")]
	[InlineData(5, "★★★★★")]
	[InlineData(9, "★★★★★")]
	public void ToStarsText_ReturnsDashForUnratedAndStarsOtherwise(int rate, string expected) {
		RateDisplayUtility.ToStarsText(rate).ShouldBe(expected);
	}

	/// <summary>
	/// キャプションは未評価（1 未満・NaN）で空文字列、評価済みは小数第 1 位までの文字列になることを検証します。
	/// </summary>
	[Theory]
	[InlineData(-1d, "")]
	[InlineData(0d, "")]
	[InlineData(double.NaN, "")]
	[InlineData(3d, "3")]
	[InlineData(2.5d, "2.5")]
	[InlineData(3.333d, "3.3")]
	public void ToCaptionText_ReturnsEmptyForUnratedAndFormattedValueOtherwise(double rate, string expected) {
		using var _ = new CultureScope("en-US");
		RateDisplayUtility.ToCaptionText(rate).ShouldBe(expected);
	}

	/// <summary>
	/// テスト中だけ現在のカルチャを切り替えます（小数点の記号をそろえるため）。
	/// </summary>
	private sealed class CultureScope : IDisposable {
		private readonly System.Globalization.CultureInfo _original = System.Globalization.CultureInfo.CurrentCulture;

		/// <summary>
		/// 指定したカルチャに切り替えます。
		/// </summary>
		/// <param name="name">カルチャ名</param>
		public CultureScope(string name) {
			System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo(name);
		}

		/// <summary>
		/// 元のカルチャに戻します。
		/// </summary>
		public void Dispose() {
			System.Globalization.CultureInfo.CurrentCulture = this._original;
		}
	}
}