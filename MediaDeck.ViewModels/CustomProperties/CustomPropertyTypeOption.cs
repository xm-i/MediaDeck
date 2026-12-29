using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.ViewModels.CustomProperties;

/// <summary>
/// 値の種類の選択肢
/// </summary>
/// <param name="ValueType">値の種類</param>
/// <param name="DisplayName">画面に出す名前</param>
/// <param name="IconGlyph">アイコンのグリフ</param>
public sealed record CustomPropertyTypeOption(CustomPropertyValueType ValueType, string DisplayName, string IconGlyph) {
	/// <summary>
	/// 選べる種類の一覧を作成します。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>選べる種類</returns>
	public static IReadOnlyList<CustomPropertyTypeOption> CreateAll(IStringProvider stringProvider) {
		return [
			.. Enum.GetValues<CustomPropertyValueType>().Select(x => new CustomPropertyTypeOption(
				x,
				CustomPropertyTypeDisplay.GetName(x, stringProvider),
				CustomPropertyTypeDisplay.GetIconGlyph(x))),
		];
	}

	/// <summary>
	/// スクリーンリーダーが読み上げる名前を返します。
	/// </summary>
	/// <returns>種類の名前</returns>
	public override string ToString() {
		return this.DisplayName;
	}
}