using System.Globalization;
using System.Text;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.Files.SearchConditions;

namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// カスタムプロパティの値と、画面に出す文字を変換するクラス
/// </summary>
public static class CustomPropertyValueText {
	/// <summary>
	/// 値を画面に出す文字にします。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <param name="value">値</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>画面に出す文字。削除された選択肢など、出せるものがない場合は空文字</returns>
	public static string Format(CustomPropertyDefinition definition, CustomPropertyValue value, IStringProvider stringProvider) {
		ArgumentNullException.ThrowIfNull(definition);
		ArgumentNullException.ThrowIfNull(value);
		return definition.ValueType switch {
			CustomPropertyValueType.Number => value.Number is { } number ? FormatNumber(number) : string.Empty,
			CustomPropertyValueType.Date => value.Date is { } date ? FormatDate(date) : string.Empty,
			CustomPropertyValueType.Boolean => value.Boolean is { } flag ? SearchConditionDisplayHelper.GetBooleanValueDisplayName(flag, stringProvider) : string.Empty,
			CustomPropertyValueType.Choice => definition.FindChoice(value.ChoiceId)?.Name ?? string.Empty,
			_ => value.Text ?? string.Empty,
		};
	}

	/// <summary>
	/// 複数の値を、区切り文字でつないで画面に出す文字にします。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <param name="values">値（入れた順）</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>画面に出す文字。値がない場合は空文字</returns>
	public static string Format(CustomPropertyDefinition definition, IReadOnlyList<CustomPropertyValue> values, IStringProvider stringProvider) {
		ArgumentNullException.ThrowIfNull(values);
		return values.Count switch {
			0 => string.Empty,
			1 => Format(definition, values[0], stringProvider),
			_ => stringProvider.JoinList(values.Select(x => Format(definition, x, stringProvider)).Where(x => x.Length > 0)),
		};
	}

	/// <summary>
	/// 数値を、桁区切りを付けて画面に出す文字にします。
	/// </summary>
	/// <param name="number">数値</param>
	/// <returns>画面に出す文字</returns>
	public static string FormatNumber(double number) {
		return number.ToString("#,0.###############", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// 日付を画面に出す文字にします。
	/// </summary>
	/// <param name="date">日付</param>
	/// <returns>画面に出す文字</returns>
	public static string FormatDate(DateOnly date) {
		return date.ToString("d", CultureInfo.CurrentCulture);
	}

	/// <summary>
	/// 入力された文字を数値として読みます。桁区切り、全角の数字、地域設定の小数点を受け付けます。
	/// </summary>
	/// <param name="text">入力された文字</param>
	/// <param name="number">読み取った数値</param>
	/// <returns>数値として読めた場合は <c>true</c></returns>
	public static bool TryParseNumber(string? text, out double number) {
		number = 0;
		if (string.IsNullOrWhiteSpace(text)) {
			return false;
		}
		// 桁区切りに、空白を使う地域（フランスなど）と、アポストロフィを使う地域（スイス）がある。
		// アポストロフィの種類は OS によって違うため、カルチャの設定は見ずにどちらも取り除く
		var compact = string.Concat(text
			.Normalize(NormalizationForm.FormKC)
			.Replace('\u2212', '-')
			.Where(x => !char.IsWhiteSpace(x) && x is not ('\'' or '\u2019')));
		return double.TryParse(
				DecimalSeparatorNormalizer.Normalize(compact, CultureInfo.CurrentCulture),
				NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint,
				CultureInfo.InvariantCulture,
				out number)
			&& double.IsFinite(number);
	}
}