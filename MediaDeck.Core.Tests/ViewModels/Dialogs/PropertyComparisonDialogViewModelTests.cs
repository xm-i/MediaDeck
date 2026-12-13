using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.ViewModels.Dialogs;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Dialogs;

/// <summary>
/// <see cref="PropertyComparisonDialogViewModel"/> の単体テスト。
/// </summary>
public sealed class PropertyComparisonDialogViewModelTests {
	/// <summary>
	/// Duration プロパティで有効な再生時間入力を確定できることを検証します。
	/// </summary>
	[Theory]
	[InlineData("600")]
	[InlineData("10:00")]
	[InlineData("10m")]
	[InlineData("1h30m")]
	public void TryConfirm_WithDurationDescriptor_ValidInput_Succeeds(string input) {
		using var vm = new PropertyComparisonDialogViewModel(new StubStringProvider());
		var descriptor = MediaItemPropertyCatalog.Find("Duration")!;
		vm.Initialize(descriptor);

		vm.SelectedOperator.Value = vm.OperatorItems.First(x => x.Value == SearchTypeComparison.GreaterThan);
		vm.StringValue.Value = $" {input} ";

		vm.GetRawValueString().ShouldBe(input);
		vm.TryConfirm(out var errorMessage).ShouldBeTrue();
		errorMessage.ShouldBeNull();
		vm.ConfirmedOperator.ShouldBe(SearchTypeComparison.GreaterThan);
		vm.ConfirmedValue.ShouldBe(input);
	}

	/// <summary>
	/// Duration プロパティで不正な入力時に専用のエラーメッセージを返すことを検証します。
	/// </summary>
	[Fact]
	public void TryConfirm_WithDurationDescriptor_InvalidInput_ReturnsDurationError() {
		using var vm = new PropertyComparisonDialogViewModel(new StubStringProvider());
		var descriptor = MediaItemPropertyCatalog.Find("Duration")!;
		vm.Initialize(descriptor);

		vm.StringValue.Value = "invalid";

		vm.TryConfirm(out var errorMessage).ShouldBeFalse();
		errorMessage.ShouldBe("PropertyComparisonDialog_Error_CannotParseDuration");
	}
}