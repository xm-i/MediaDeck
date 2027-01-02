using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.ViewModels.Dialogs;
using Moq;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Dialogs;

/// <summary>
/// <see cref="MetadataValueDialogViewModel"/> の単体テスト。
/// </summary>
public class MetadataValueDialogViewModelTests {
	private readonly Mock<IClipboardService> _clipboard = new();

	/// <summary>
	/// 表示名のあるキーだけ、元のキーを別に表示することを検証します。
	/// </summary>
	[Theory]
	[InlineData("BitRate", "ビットレート", true)]
	[InlineData("PNG-tEXt/parameters", "PNG-tEXt/parameters", false)]
	public void Key_IsShownOnlyWhenDisplayNameDiffers(string key, string expectedName, bool expectedShowsKey) {
		using var sut = this.Create(key, "value");

		(sut.Key, sut.DisplayName, sut.ShowsKey).ShouldBe((key, expectedName, expectedShowsKey));
		sut.IsWordWrapEnabled.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 上限までの値は、すべて表示することを検証します。
	/// </summary>
	[Fact]
	public void DisplayText_WithinLimit_ShowsWholeValue() {
		var value = new string('a', MetadataValueDialogViewModel.MaxDisplayLength);
		using var sut = this.Create("key", value);

		sut.DisplayText.Value.ShouldBe(value);
		sut.IsDisplayTruncated.ShouldBeFalse();
		sut.TruncationNotice.ShouldBeEmpty();
	}

	/// <summary>
	/// 上限を超える値は、先頭だけを注記付きで表示し、コピーでは全文を渡すことを検証します。
	/// </summary>
	[Fact]
	public void OverLimit_ShowsHeadWithNoticeAndCopiesWholeValue() {
		var head = new string('a', MetadataValueDialogViewModel.MaxDisplayLength);
		using var sut = this.Create("key", head + "b");

		sut.DisplayText.Value.ShouldBe(head);
		sut.IsDisplayTruncated.ShouldBeTrue();
		sut.TruncationNotice.ShouldStartWith("MetadataValueDialog_TruncatedFormat");

		sut.CopyCommand.Execute(Unit.Default);

		this._clipboard.Verify(x => x.SetText(head + "b"), Times.Once);
		this._clipboard.VerifyNoOtherCalls();
	}

	/// <summary>
	/// 折り返さないときだけ、長い行を改行して説明を出し、コピーには改行を足さないことを検証します。
	/// </summary>
	[Fact]
	public void WordWrapOff_BreaksLongLinesOnlyForDisplay() {
		var head = new string('a', MetadataValueDialogViewModel.MaxUnwrappedLineLength);
		using var sut = this.Create("key", head + "b");
		(sut.DisplayText.Value, sut.IsLineBreakNoticeVisible.Value).ShouldBe((head + "b", false));

		sut.IsWordWrapEnabled.Value = false;

		(sut.DisplayText.Value, sut.IsLineBreakNoticeVisible.Value).ShouldBe((head + "\nb", true));
		sut.LineBreakNotice.ShouldStartWith("MetadataValueDialog_LineBreakFormat");
		sut.CopyCommand.Execute(Unit.Default);
		this._clipboard.Verify(x => x.SetText(head + "b"), Times.Once);

		sut.IsWordWrapEnabled.Value = true;

		(sut.DisplayText.Value, sut.IsLineBreakNoticeVisible.Value).ShouldBe((head + "b", false));
	}

	/// <summary>
	/// 長い行のない値では、折り返さないときも表示が変わらないことを検証します。
	/// </summary>
	[Fact]
	public void WordWrapOff_WithoutLongLines_KeepsText() {
		using var sut = this.Create("key", "a\r\nb");

		sut.IsWordWrapEnabled.Value = false;

		(sut.DisplayText.Value, sut.IsLineBreakNoticeVisible.Value).ShouldBe(("a\r\nb", false));
	}

	/// <summary>
	/// テスト対象を作ります。
	/// </summary>
	private MetadataValueDialogViewModel Create(string key, string value) {
		var stringProvider = new Mock<IStringProvider>();
		stringProvider.Setup(x => x.GetString(It.IsAny<string>())).Returns((string name) => name == "Metadata_Key_BitRate" ? "ビットレート" : name);
		stringProvider.Setup(x => x.GetString(It.IsAny<string>(), It.IsAny<object?[]>()))
			.Returns((string name, object?[] args) => $"{name}({string.Join('|', args)})");
		return new MetadataValueDialogViewModel(key, value, this._clipboard.Object, stringProvider.Object);
	}
}