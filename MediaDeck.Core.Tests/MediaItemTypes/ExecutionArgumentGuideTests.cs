using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.MediaItemTypes.Base.Models;
using Shouldly;

namespace MediaDeck.Core.Tests.MediaItemTypes;

/// <summary>
/// <see cref="ExecutionArgumentGuide"/> のテストです。
/// </summary>
public class ExecutionArgumentGuideTests {
	/// <summary>
	/// 案内するプレースホルダーが、どれも実際に置き換えられることを検証します。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	[Theory]
	[InlineData(MediaType.Image)]
	[InlineData(MediaType.Video)]
	[InlineData(MediaType.Pdf)]
	[InlineData(MediaType.Archive)]
	[InlineData(MediaType.FolderGroup)]
	public void Placeholders_AreResolved(MediaType mediaType) {
		var samplePath = ExecutionArgumentGuide.GetSamplePath(mediaType);
		foreach (var placeholder in ExecutionArgumentGuide.GetPlaceholders(new StubStringProvider())) {
			ArgumentPlaceholderResolver.Resolve($"{{path}} {placeholder.Text}", samplePath).ShouldNotContain(placeholder.Text);
		}

		var positionPlaceholders = ExecutionArgumentGuide.GetPositionPlaceholders(mediaType, new StubStringProvider());
		(positionPlaceholders.Count > 0).ShouldBe(ExecutionArgumentGuide.SupportsPositionArgs(mediaType));
		foreach (var placeholder in positionPlaceholders) {
			ArgumentPlaceholderResolver.Resolve($"{{path}} {placeholder.Text}", samplePath, ExecutionArgumentGuide.GetSamplePosition(mediaType)!.Value).ShouldNotContain(placeholder.Text);
		}
	}

	/// <summary>
	/// 代表的なアプリの引数が、見本のファイルと位置で正しいコマンドになることを検証します。
	/// 内容は、各アプリの説明（docs/media-item-types.md の 3.3 節）に合わせています。
	/// </summary>
	/// <param name="mediaType">メディア種別。</param>
	/// <param name="expected">期待する引数。<c>FILE</c> は見本のファイルの場所（引用符付き）。</param>
	[Theory]
	[InlineData(MediaType.Image, "FILE /fs|-fullscreen FILE")]
	[InlineData(MediaType.Video, "--start-time=83.5 FILE|--start=83.5 FILE|FILE /start 83500")]
	[InlineData(MediaType.Pdf, "-page 12 FILE|/A \"page=12\" FILE|/A \"page=12\" FILE")]
	[InlineData(MediaType.Archive, "-page 12 FILE")]
	[InlineData(MediaType.FolderGroup, "")]
	public void Presets_ResolveToAppArguments(MediaType mediaType, string expected) {
		var samplePath = ExecutionArgumentGuide.GetSamplePath(mediaType);

		var arguments = ExecutionArgumentGuide.GetPresets(mediaType, new StubStringProvider())
			.Select(x => x.Args is { } args
				? ArgumentPlaceholderResolver.Resolve(args, samplePath)
				: ArgumentPlaceholderResolver.Resolve(x.PositionArgs!, samplePath, ExecutionArgumentGuide.GetSamplePosition(mediaType)!.Value));

		string.Join('|', arguments).ShouldBe(expected.Replace("FILE", $"\"{samplePath}\"", StringComparison.Ordinal));
	}
}