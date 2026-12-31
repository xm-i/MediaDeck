using MediaDeck.Composition.Enum;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.ViewModels.Dialogs;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Dialogs;

/// <summary>
/// <see cref="CustomPropertyComparisonDialogViewModel"/> の単体テスト。
/// </summary>
public sealed class CustomPropertyComparisonDialogViewModelTests {
	private readonly CustomPropertyComparisonDialogViewModel _sut = new(new StubStringProvider());

	/// <summary>
	/// 種類に合う入力欄と比較方法だけを出すことを検証します。
	/// </summary>
	/// <param name="valueType">値の種類</param>
	/// <param name="isText">文字の入力欄か否か</param>
	/// <param name="isDate">日付の入力欄か否か</param>
	/// <param name="isChoice">選択肢の入力欄か否か</param>
	/// <param name="hasGreaterThan">「より大きい」を選べるか否か</param>
	/// <param name="hasContains">「を含む」を選べるか否か</param>
	[Theory]
	[InlineData(CustomPropertyValueType.Text, true, false, false, false, true)]
	[InlineData(CustomPropertyValueType.Number, true, false, false, true, false)]
	[InlineData(CustomPropertyValueType.Date, false, true, false, true, false)]
	[InlineData(CustomPropertyValueType.Boolean, false, false, true, false, false)]
	[InlineData(CustomPropertyValueType.Choice, false, false, true, false, false)]
	public void Initialize_ShowsInputForType(CustomPropertyValueType valueType, bool isText, bool isDate, bool isChoice, bool hasGreaterThan, bool hasContains) {
		this._sut.Initialize(Define(valueType));

		this._sut.PropertyNameText.ShouldBe("名前");
		(this._sut.IsTextInput, this._sut.IsDateInput, this._sut.IsChoiceInput).ShouldBe((isText, isDate, isChoice));
		var operators = this._sut.OperatorItems.Select(x => x.Value).ToArray();
		operators.Contains(CustomPropertySearchOperator.GreaterThan).ShouldBe(hasGreaterThan);
		operators.Contains(CustomPropertySearchOperator.Contains).ShouldBe(hasContains);
		operators.ShouldContain(CustomPropertySearchOperator.HasValue);
		operators.ShouldContain(CustomPropertySearchOperator.HasNoValue);
		this._sut.SelectedOperator.Value.ShouldBe(this._sut.OperatorItems[0]);
		this._sut.NeedsValue.Value.ShouldBeTrue();
	}

	/// <summary>
	/// 種類ごとの入力を、検索条件に保存できる値として確定することを検証します。
	/// </summary>
	[Fact]
	public void TryConfirm_ReturnsSearchableValue() {
		this._sut.Initialize(Define(CustomPropertyValueType.Number));
		this._sut.SelectedOperator.Value = this._sut.OperatorItems.First(x => x.Value == CustomPropertySearchOperator.GreaterThan);
		this._sut.InputText.Value = " 800 ";
		this.Confirm().ShouldBe((CustomPropertySearchOperator.GreaterThan, "800"));

		this._sut.Initialize(Define(CustomPropertyValueType.Date));
		this._sut.SelectedDate.Value = new DateTimeOffset(new DateTime(2026, 11, 2, 0, 0, 0, DateTimeKind.Local));
		this.Confirm().Value.ShouldBe("2026-11-02");

		this._sut.Initialize(Define(CustomPropertyValueType.Choice, new CustomPropertyChoiceDefinition(7, "壁紙"), new CustomPropertyChoiceDefinition(8, "印刷")));
		this._sut.SelectedChoice.Value = this._sut.ChoiceItems[1];
		this.Confirm().Value.ShouldBe("8");

		this._sut.Initialize(Define(CustomPropertyValueType.Boolean));
		var yes = this.Confirm().Value;
		this._sut.SelectedChoice.Value = this._sut.ChoiceItems[1];
		this.Confirm().Value.ShouldNotBe(yes);
	}

	/// <summary>
	/// 「値がある」「値がない」は、値を入れずに確定できることを検証します。
	/// </summary>
	[Fact]
	public void TryConfirm_HasNoValue_NeedsNoInput() {
		this._sut.Initialize(Define(CustomPropertyValueType.Text));
		this._sut.SelectedOperator.Value = this._sut.OperatorItems.First(x => x.Value == CustomPropertySearchOperator.HasNoValue);

		this._sut.NeedsValue.Value.ShouldBeFalse();
		this.Confirm().ShouldBe((CustomPropertySearchOperator.HasNoValue, string.Empty));
	}

	/// <summary>
	/// 値が空のときと数値に直せないときは、理由を示して確定しないことを検証します。
	/// </summary>
	/// <param name="valueType">値の種類</param>
	/// <param name="text">入力</param>
	/// <param name="expected">示す理由</param>
	[Theory]
	[InlineData(CustomPropertyValueType.Text, " ", "PropertyComparisonDialog_Error_EnterValue")]
	[InlineData(CustomPropertyValueType.Number, "", "PropertyComparisonDialog_Error_EnterValue")]
	[InlineData(CustomPropertyValueType.Number, "abc", "PropertyComparisonDialog_Error_CannotParseValue")]
	[InlineData(CustomPropertyValueType.Date, "", "PropertyComparisonDialog_Error_EnterValue")]
	[InlineData(CustomPropertyValueType.Choice, "", "PropertyComparisonDialog_Error_EnterValue")]
	public void TryConfirm_InvalidInput_ReturnsReason(CustomPropertyValueType valueType, string text, string expected) {
		this._sut.Initialize(Define(valueType));
		this._sut.InputText.Value = text;

		this._sut.TryConfirm(out var errorMessage).ShouldBeFalse();
		errorMessage.ShouldBe(expected);
	}

	/// <summary>
	/// カスタムプロパティの設定を作ります。
	/// </summary>
	/// <param name="valueType">値の種類</param>
	/// <param name="choices">選択肢</param>
	/// <returns>カスタムプロパティの設定</returns>
	private static CustomPropertyDefinition Define(CustomPropertyValueType valueType, params CustomPropertyChoiceDefinition[] choices) {
		return new CustomPropertyDefinition(1, "名前", valueType, false, null, null, CustomPropertyInputMediaTypes.None, choices);
	}

	/// <summary>
	/// 入力を確定します。
	/// </summary>
	/// <returns>確定した比較方法と値</returns>
	private (CustomPropertySearchOperator Operator, string Value) Confirm() {
		this._sut.TryConfirm(out var errorMessage).ShouldBeTrue();
		errorMessage.ShouldBeNull();
		return (this._sut.ConfirmedOperator, this._sut.ConfirmedValue);
	}
}