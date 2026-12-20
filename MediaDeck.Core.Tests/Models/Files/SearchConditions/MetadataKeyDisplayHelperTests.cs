using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files.SearchConditions;
using Moq;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Files.SearchConditions;

/// <summary>
/// <see cref="MetadataKeyDisplayHelper"/> の単体テスト。
/// </summary>
public sealed class MetadataKeyDisplayHelperTests {
	private readonly IStringProvider _strings = CreateProvider(new Dictionary<string, string> {
		["Metadata_Key_BitRate"] = "ビットレート",
		["Metadata_Key_SubtitleFormat"] = "字幕 {0}",
		["Metadata_Key_SubtitleTagFormat"] = "字幕 {0} の {1}",
	});

	/// <summary>
	/// アプリが付けたキー・字幕ごとのキーは表示言語の名前にし、それ以外はそのまま返すことを検証します。
	/// </summary>
	/// <param name="key">メタデータのキー</param>
	/// <param name="expected">表示名</param>
	[Theory]
	[InlineData("BitRate", "ビットレート")]
	[InlineData("Subtitle 2", "字幕 2")]
	[InlineData("Subtitle 1 title", "字幕 1 の title")]
	[InlineData("Exif IFD0/Make", "Exif IFD0/Make")]
	[InlineData("Format", "Format")] // 表示名のリソースがない場合はキーのまま
	[InlineData("bitrate", "bitrate")] // アプリが付けるキーと大文字小文字が違うものは別のキー
	[InlineData("Subtitle", "Subtitle")]
	[InlineData("", "")]
	[InlineData(null, "")]
	public void GetDisplayName_ReturnsLocalizedNameForKnownKeys(string? key, string expected) {
		MetadataKeyDisplayHelper.GetDisplayName(key, this._strings).ShouldBe(expected);
	}

	/// <summary>
	/// 指定した値を返し、ない場合はキーをそのまま返す文字列プロバイダーを作ります。
	/// </summary>
	/// <param name="values">リソースの値</param>
	/// <returns>文字列プロバイダー</returns>
	private static IStringProvider CreateProvider(Dictionary<string, string> values) {
		var mock = new Mock<IStringProvider>();
		mock.Setup(x => x.GetString(It.IsAny<string>()))
			.Returns((string key) => values.TryGetValue(key, out var value) ? value : key);
		mock.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns((string key, object?[] args) => values.TryGetValue(key, out var value) ? string.Format(value, args) : key);
		return mock.Object;
	}
}