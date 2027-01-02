using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.CustomProperties;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.CustomProperties;

/// <summary>
/// <see cref="CustomPropertyMediaTypeHelper"/> と、それを使う <see cref="CustomPropertyDefinition"/> の判定の単体テスト。
/// </summary>
public sealed class CustomPropertyMediaTypeHelperTests {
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
		((int)CustomPropertyMediaTypeHelper.ToFlag(mediaType)).ShouldBe(expected);
	}

	/// <summary>
	/// 不明を除くすべての種類を設定で選べ、種類ごとに別のビットになっていることを検証します。種類を増やしたときの対応漏れを見つけます。
	/// </summary>
	[Fact]
	public void SelectableTypes_CoverAllKnownTypesWithDistinctBits() {
		CustomPropertyMediaTypeHelper.SelectableTypes.ShouldBe(Enum.GetValues<MediaType>().Where(x => x != MediaType.Unknown));
		var flags = CustomPropertyMediaTypeHelper.SelectableTypes.Select(x => (int)CustomPropertyMediaTypeHelper.ToFlag(x)).ToArray();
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
	[InlineData(CustomPropertyMediaTypes.Video, new[] { MediaType.Video }, true)]
	[InlineData(CustomPropertyMediaTypes.Video, new[] { MediaType.Image }, false)]
	[InlineData(CustomPropertyMediaTypes.Video, new[] { MediaType.Video, MediaType.Image }, false)]
	[InlineData(CustomPropertyMediaTypes.Video | CustomPropertyMediaTypes.Image, new[] { MediaType.Video, MediaType.Image }, true)]
	[InlineData(CustomPropertyMediaTypes.None, new[] { MediaType.Image }, false)]
	[InlineData(CustomPropertyMediaTypes.Image, new[] { MediaType.Unknown }, false)]
	[InlineData(CustomPropertyMediaTypes.Image, new MediaType[0], false)]
	public void AlwaysShowsInput_RequiresAllFilesToMatch(CustomPropertyMediaTypes inputMediaTypes, MediaType[] mediaTypes, bool expected) {
		CreateDefinition(inputMediaTypes, CustomPropertyMediaTypes.None).AlwaysShowsInput(mediaTypes).ShouldBe(expected);
	}

	/// <summary>
	/// 選択中のファイルに、値を入れられないようにした種類が 1 つでも含まれると使えないことと、設定で選べない種類はいつも使えることを検証します。
	/// </summary>
	/// <param name="unavailableMediaTypes">値を入れられないようにした種類</param>
	/// <param name="mediaTypes">選択中のファイルの種類</param>
	/// <param name="expected">使える場合は <c>true</c></param>
	[Theory]
	[InlineData(CustomPropertyMediaTypes.None, new[] { MediaType.Image, MediaType.Video, MediaType.Pdf, MediaType.Archive, MediaType.FolderGroup, MediaType.Unknown }, true)]
	[InlineData(CustomPropertyMediaTypes.Video, new[] { MediaType.Video }, false)]
	[InlineData(CustomPropertyMediaTypes.Video, new[] { MediaType.Image }, true)]
	[InlineData(CustomPropertyMediaTypes.Video, new[] { MediaType.Image, MediaType.Video }, false)]
	[InlineData(CustomPropertyMediaTypes.Video | CustomPropertyMediaTypes.Image, new[] { MediaType.Unknown }, true)]
	public void IsAvailableFor_RequiresNoUnavailableType(CustomPropertyMediaTypes unavailableMediaTypes, MediaType[] mediaTypes, bool expected) {
		CreateDefinition(CustomPropertyMediaTypes.None, unavailableMediaTypes).IsAvailableFor(mediaTypes).ShouldBe(expected);
	}

	/// <summary>
	/// 値を入れられない種類では、いつも入力欄を表示する設定が残っていても表示しないことを検証します。
	/// </summary>
	[Fact]
	public void AlwaysShowsInput_IgnoresUnavailableTypes() {
		var definition = CreateDefinition(CustomPropertyMediaTypes.Image | CustomPropertyMediaTypes.Video, CustomPropertyMediaTypes.Video);

		definition.AlwaysShowsInput([MediaType.Image]).ShouldBeTrue();
		definition.AlwaysShowsInput([MediaType.Video]).ShouldBeFalse();
		definition.AlwaysShowsInput([MediaType.Image, MediaType.Video]).ShouldBeFalse();
	}

	/// <summary>
	/// 種類の設定だけを決めたカスタムプロパティの設定を作成します。
	/// </summary>
	/// <param name="inputMediaTypes">値がなくても入力欄を表示する種類</param>
	/// <param name="unavailableMediaTypes">値を入れられないようにした種類</param>
	/// <returns>カスタムプロパティの設定</returns>
	private static CustomPropertyDefinition CreateDefinition(CustomPropertyMediaTypes inputMediaTypes, CustomPropertyMediaTypes unavailableMediaTypes) {
		return new(1, "作者", CustomPropertyValueType.Text, false, null, null, inputMediaTypes, unavailableMediaTypes, []);
	}
}