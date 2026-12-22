using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Common;

/// <summary>
/// <see cref="ProcessUILanguageUtility"/> の単体テスト。
/// 実際の設定はプロセス全体に影響し Windows でしか動かないため、設定を行わない入力だけを検証する。
/// </summary>
public sealed class ProcessUILanguageUtilityTests {
	/// <summary>
	/// 言語タグが空の場合は、何も設定せずに <see langword="false"/> を返すことを検証します。
	/// </summary>
	/// <param name="languageTag">言語タグ</param>
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData(" ")]
	public void TrySet_EmptyTag_ReturnsFalse(string? languageTag) {
		ProcessUILanguageUtility.TrySet(languageTag).ShouldBeFalse();
	}
}