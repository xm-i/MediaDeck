using System.Globalization;
using System.Linq.Expressions;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// カスタムプロパティの検索で使える演算子と、検索の式を決めるクラス。複数の値があるファイルは、どれか 1 つが合えば一致する。
/// </summary>
public static class CustomPropertySearch {
	/// <summary>
	/// 大小を比べられる種類で使う演算子
	/// </summary>
	private static readonly CustomPropertySearchOperator[] _comparableOperators = [
		CustomPropertySearchOperator.GreaterThan,
		CustomPropertySearchOperator.GreaterThanOrEqual,
		CustomPropertySearchOperator.Equal,
		CustomPropertySearchOperator.LessThanOrEqual,
		CustomPropertySearchOperator.LessThan,
		CustomPropertySearchOperator.HasValue,
		CustomPropertySearchOperator.HasNoValue,
	];

	/// <summary>
	/// 文字で使う演算子
	/// </summary>
	private static readonly CustomPropertySearchOperator[] _textOperators = [
		CustomPropertySearchOperator.Contains,
		CustomPropertySearchOperator.Equal,
		CustomPropertySearchOperator.HasValue,
		CustomPropertySearchOperator.HasNoValue,
	];

	/// <summary>
	/// 決まった値から選ぶ種類で使う演算子
	/// </summary>
	private static readonly CustomPropertySearchOperator[] _choiceOperators = [
		CustomPropertySearchOperator.Equal,
		CustomPropertySearchOperator.HasValue,
		CustomPropertySearchOperator.HasNoValue,
	];

	/// <summary>
	/// 値の種類に合う演算子を取得します。
	/// </summary>
	/// <param name="valueType">値の種類</param>
	/// <returns>使える演算子（画面に出す順）</returns>
	public static IReadOnlyList<CustomPropertySearchOperator> GetOperators(CustomPropertyValueType valueType) {
		return valueType switch {
			CustomPropertyValueType.Number or CustomPropertyValueType.Date => _comparableOperators,
			CustomPropertyValueType.Boolean or CustomPropertyValueType.Choice => _choiceOperators,
			_ => _textOperators,
		};
	}

	/// <summary>
	/// 比べる値が要る演算子かどうかを判定します。
	/// </summary>
	/// <param name="searchOperator">演算子</param>
	/// <returns>比べる値が要る場合は <c>true</c></returns>
	public static bool NeedsValue(CustomPropertySearchOperator searchOperator) {
		return searchOperator is not (CustomPropertySearchOperator.HasValue or CustomPropertySearchOperator.HasNoValue);
	}

	/// <summary>
	/// 値を、検索条件に保存する文字にします。選択肢は名前が変わっても使えるよう ID にします。
	/// </summary>
	/// <param name="value">値</param>
	/// <returns>保存する文字</returns>
	public static string Serialize(CustomPropertyValue value) {
		ArgumentNullException.ThrowIfNull(value);
		return value.ChoiceId?.ToString(CultureInfo.InvariantCulture)
			?? value.Number?.ToString(CultureInfo.InvariantCulture)
			?? value.Text
			?? string.Empty;
	}

	/// <summary>
	/// 検索条件に保存した文字を値に戻します。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <param name="text">保存した文字</param>
	/// <returns>値。種類に合わない場合と、選択肢が削除されている場合は <c>null</c></returns>
	public static CustomPropertyValue? Deserialize(CustomPropertyDefinition definition, string text) {
		ArgumentNullException.ThrowIfNull(definition);
		switch (definition.ValueType) {
			case CustomPropertyValueType.Number or CustomPropertyValueType.Boolean:
				return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? CustomPropertyValue.FromNumber(number) : null;
			case CustomPropertyValueType.Date:
				return CustomPropertyValue.FromText(text) is { Date: not null } date ? date : null;
			case CustomPropertyValueType.Choice:
				return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var choiceId) && definition.FindChoice(choiceId) is not null
					? CustomPropertyValue.FromChoice(choiceId)
					: null;
			default:
				return text.Length > 0 ? CustomPropertyValue.FromText(text) : null;
		}
	}

	/// <summary>
	/// 検索の式を作成します。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <param name="searchOperator">演算子</param>
	/// <param name="text">保存した文字の比べる値</param>
	/// <param name="isExcluded">呼び出し元で反転して、一致したファイルを除くのに使うか否か</param>
	/// <returns>検索の式。種類に合わない演算子や値の場合は <c>null</c></returns>
	public static Expression<Func<MediaItem, bool>>? Build(CustomPropertyDefinition definition, CustomPropertySearchOperator searchOperator, string text, bool isExcluded = false) {
		ArgumentNullException.ThrowIfNull(definition);
		if (!GetOperators(definition.ValueType).Contains(searchOperator)) {
			return null;
		}
		var id = definition.Id;
		switch (searchOperator) {
			case CustomPropertySearchOperator.HasValue:
				return m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id);
			case CustomPropertySearchOperator.HasNoValue:
				return BuildHasNoValue(definition, isExcluded);
		}
		if (Deserialize(definition, text) is not { } value) {
			return null;
		}
		if (value.ChoiceId is { } choiceId) {
			return m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id && x.CustomPropertyChoiceId == choiceId);
		}
		return value.Number is { } number
			? BuildNumber(id, searchOperator, number)
			: BuildText(id, searchOperator, value.Text ?? string.Empty);
	}

	/// <summary>
	/// 値が入っていないファイルを探す式を作成します。値を入れ忘れたファイルを探せるよう、値を入れられない種類のファイルには一致しません。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <param name="isExcluded">反転して、一致したファイルを除くのに使うか否か</param>
	/// <returns>検索の式</returns>
	private static Expression<Func<MediaItem, bool>> BuildHasNoValue(CustomPropertyDefinition definition, bool isExcluded) {
		var id = definition.Id;
		MediaType[] unavailableTypes = [.. CustomPropertyMediaTypeHelper.SelectableTypes.Where(x => CustomPropertyMediaTypeHelper.Includes(definition.UnavailableMediaTypes, x))];
		// 除く条件は「値がある」と同じ意味になる。種類で絞ってから反転すると、値のない、値を入れられない種類のファイルまで一致してしまう
		if (isExcluded || unavailableTypes.Length == 0) {
			return m => !m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id);
		}
		return m => !unavailableTypes.Contains(m.MediaType) && !m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id);
	}

	/// <summary>
	/// 数値を比べる式を作成します。
	/// </summary>
	/// <param name="id">カスタムプロパティID</param>
	/// <param name="searchOperator">演算子</param>
	/// <param name="number">比べる値</param>
	/// <returns>検索の式</returns>
	private static Expression<Func<MediaItem, bool>>? BuildNumber(int id, CustomPropertySearchOperator searchOperator, double number) {
		return searchOperator switch {
			CustomPropertySearchOperator.Equal => m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id && x.NumberValue.Equals(number)),
			CustomPropertySearchOperator.GreaterThan => m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id && x.NumberValue > number),
			CustomPropertySearchOperator.GreaterThanOrEqual => m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id && x.NumberValue >= number),
			CustomPropertySearchOperator.LessThanOrEqual => m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id && x.NumberValue <= number),
			CustomPropertySearchOperator.LessThan => m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id && x.NumberValue < number),
			_ => null,
		};
	}

	/// <summary>
	/// 文字と日付を比べる式を作成します。日付は、文字の順がそのまま日付の順になる形で保存されています。
	/// </summary>
	/// <param name="id">カスタムプロパティID</param>
	/// <param name="searchOperator">演算子</param>
	/// <param name="text">比べる値</param>
	/// <returns>検索の式</returns>
	private static Expression<Func<MediaItem, bool>>? BuildText(int id, CustomPropertySearchOperator searchOperator, string text) {
		var pattern = SqliteLikePattern.Contains(text);
		return searchOperator switch {
			CustomPropertySearchOperator.Contains => m => m.MediaItemCustomProperties
				.Any(x => x.CustomPropertyId == id && EF.Functions.Like(x.Value!, pattern, SqliteLikePattern.EscapeCharacter)),
			CustomPropertySearchOperator.Equal => m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id && x.Value == text),
			CustomPropertySearchOperator.GreaterThan => m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id && string.Compare(x.Value, text) > 0),
			CustomPropertySearchOperator.GreaterThanOrEqual => m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id && string.Compare(x.Value, text) >= 0),
			CustomPropertySearchOperator.LessThanOrEqual => m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id && string.Compare(x.Value, text) <= 0),
			CustomPropertySearchOperator.LessThan => m => m.MediaItemCustomProperties.Any(x => x.CustomPropertyId == id && string.Compare(x.Value, text) < 0),
			_ => null,
		};
	}
}