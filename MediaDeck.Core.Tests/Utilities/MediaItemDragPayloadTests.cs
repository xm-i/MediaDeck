using MediaDeck.Common.Utilities;
using Shouldly;

namespace MediaDeck.Core.Tests.Utilities;

/// <summary>
/// <see cref="MediaItemDragPayload"/> の単体テスト。
/// </summary>
public sealed class MediaItemDragPayloadTests {
	/// <summary>
	/// ID 一覧のシリアライズ時に重複が除去され、カンマ区切りで出力されることを確認します。
	/// </summary>
	[Fact]
	public void SerializeIds_RemovesDuplicatesAndFormatsCommaSeparated() {
		var result = MediaItemDragPayload.SerializeIds([10, 20, 10, 30]);

		result.ShouldBe("10,20,30");
	}

	/// <summary>
	/// 空の ID 一覧をシリアライズすると空文字列になることを確認します。
	/// </summary>
	[Fact]
	public void SerializeIds_WhenEmpty_ReturnsEmptyString() {
		var result = MediaItemDragPayload.SerializeIds([]);

		result.ShouldBeEmpty();
	}

	/// <summary>
	/// カンマ区切り文字列のパースで空白除去・不正値除外・重複除去が行われることを確認します。
	/// </summary>
	[Fact]
	public void ParseIds_TrimsSkipsInvalidAndDeduplicates() {
		var result = MediaItemDragPayload.ParseIds(" 1, abc , 2, 1, , 3 ");

		result.ShouldBe([1, 2, 3]);
	}

	/// <summary>
	/// <c>null</c> や空白のみの文字列をパースすると空配列になることを確認します。
	/// </summary>
	/// <param name="payload">入力文字列。</param>
	[Theory]
	[InlineData(null)]
	[InlineData("")]
	[InlineData("   ")]
	[InlineData("invalid,nan")]
	public void ParseIds_WhenNullEmptyOrInvalid_ReturnsEmpty(string? payload) {
		var result = MediaItemDragPayload.ParseIds(payload);

		result.ShouldBeEmpty();
	}
}