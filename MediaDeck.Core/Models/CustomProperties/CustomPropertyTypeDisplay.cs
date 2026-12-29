using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;

namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// カスタムプロパティの値の種類を、画面に出す名前とアイコンに変換するクラス
/// </summary>
public static class CustomPropertyTypeDisplay {
	/// <summary>
	/// 値の種類の名前を取得します。
	/// </summary>
	/// <param name="valueType">値の種類</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>画面に出す名前</returns>
	public static string GetName(CustomPropertyValueType valueType, IStringProvider stringProvider) {
		return stringProvider.GetString($"CustomPropertyValueType_{valueType}");
	}

	/// <summary>
	/// 値の種類と、複数の値を入れられるかをまとめた説明を取得します。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>画面に出す説明</returns>
	public static string GetSummary(CustomPropertyDefinition definition, IStringProvider stringProvider) {
		ArgumentNullException.ThrowIfNull(definition);
		var name = GetName(definition.ValueType, stringProvider);
		return definition.IsArray ? stringProvider.GetString("CustomProperties_MultipleSummaryFormat", name) : name;
	}

	/// <summary>
	/// 値の種類を表すアイコンのグリフを取得します。
	/// </summary>
	/// <param name="valueType">値の種類</param>
	/// <returns>Segoe Fluent Icons のグリフ</returns>
	public static string GetIconGlyph(CustomPropertyValueType valueType) {
		return valueType switch {
			CustomPropertyValueType.Number => "\uE8EF",
			CustomPropertyValueType.Date => "\uE787",
			CustomPropertyValueType.Boolean => "\uE73A",
			CustomPropertyValueType.Choice => "\uE8FD",
			_ => "\uE8D2",
		};
	}
}