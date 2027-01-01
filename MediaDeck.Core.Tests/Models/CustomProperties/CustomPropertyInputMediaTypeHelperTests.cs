using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.CustomProperties;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.CustomProperties;

/// <summary>
/// <see cref="CustomPropertyInputMediaTypeHelper"/> と、<see cref="CustomPropertyDefinition.AlwaysShowsInput"/> の単体テスト。
/// </summary>
public sealed class CustomPropertyInputMediaTypeHelperTests {
	/// <summary>
	/// DB に保存する値が変わらないことを検証します。変わると、保存済みの設定が別の種類を指してしまいます。
	/// </summary>
	/// <param name="mediaType">ファイルの種類</param>
	/// <param name="expected">DB に保存する値</param>
	[Theory]
	[InlineData(MediaType.Image, 1)]
	[InlineData(MediaType.Video, 2)]
	[InlineData(MediaType.Pdf, 4)]
	[InlineData(MediaType.Archive, 8)]
	[InlineData(MediaType.FolderGroup, 16)]
	[InlineData(MediaType.Unknown, 0)]
	public void ToFlag_ReturnsSavedValue(MediaType mediaType, int expected) {
		((int)CustomPropertyInputMediaTypeHelper.ToFlag(mediaType)).ShouldBe(expected);
	}

	/// <summary>
	/// 不明を除くすべての種類を設定で選べ、種類ごとに別のビットになっていることを検証します。種類を増やしたときの対応漏れを見つけます。
	/// </summary>
	[Fact]
	public void SelectableTypes_CoverAllKnownTypesWithDistinctBits() {
		CustomPropertyInputMediaTypeHelper.SelectableTypes.ShouldBe(Enum.GetValues<MediaType>().Where(x => x != MediaType.Unknown));
		var flags = CustomPropertyInputMediaTypeHelper.SelectableTypes.Select(x => (int)CustomPropertyInputMediaTypeHelper.ToFlag(x)).ToArray();
		flags.ShouldAllBe(x => int.IsPow2(x));
		flags.ShouldBeUnique();
	}

	/// <summary>
	/// 選択中のファイルが、すべて選んだ種類のときだけ、値がなくても入力欄を表示することを検証します。
	/// </summary>
	/// <param name="inputMediaTypes">設定で選んだ種類</param>
	/// <param name="mediaTypes">選択中のファイルの種類</param>
	/// <param name="expected">表示する場合は <c>true</c></param>
	[Theory]
	[InlineData(CustomPropertyInputMediaTypes.Video, new[] { MediaType.Video }, true)]
	[InlineData(CustomPropertyInputMediaTypes.Video, new[] { MediaType.Image }, false)]
	[InlineData(CustomPropertyInputMediaTypes.Video, new[] { MediaType.Video, MediaType.Image }, false)]
	[InlineData(CustomPropertyInputMediaTypes.Video | CustomPropertyInputMediaTypes.Image, new[] { MediaType.Video, MediaType.Image }, true)]
	[InlineData(CustomPropertyInputMediaTypes.None, new[] { MediaType.Image }, false)]
	[InlineData(CustomPropertyInputMediaTypes.Image, new[] { MediaType.Unknown }, false)]
	[InlineData(CustomPropertyInputMediaTypes.Image, new MediaType[0], false)]
	public void AlwaysShowsInput_RequiresAllFilesToMatch(CustomPropertyInputMediaTypes inputMediaTypes, MediaType[] mediaTypes, bool expected) {
		new CustomPropertyDefinition(1, "作者", CustomPropertyValueType.Text, false, null, null, inputMediaTypes, []).AlwaysShowsInput(mediaTypes).ShouldBe(expected);
	}
}