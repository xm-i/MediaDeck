using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// カスタムプロパティの設定（名前・値の種類・入力の制限）。中身は変わらず、設定を変えると新しいものに置き換わる。
/// </summary>
/// <param name="Id">カスタムプロパティID</param>
/// <param name="Name">名前</param>
/// <param name="ValueType">値の種類</param>
/// <param name="IsArray">1 つのファイルに複数の値を入れられるか否か</param>
/// <param name="MinValue">数値の最小。制限しない場合は <c>null</c></param>
/// <param name="MaxValue">数値の最大。制限しない場合は <c>null</c></param>
/// <param name="InputMediaTypes">値がなくても入力欄を表示するメディアの種類</param>
/// <param name="UnavailableMediaTypes">値を入れられないようにしたメディアの種類</param>
/// <param name="Choices">選択肢（並び順）</param>
public sealed record CustomPropertyDefinition(
	int Id,
	string Name,
	CustomPropertyValueType ValueType,
	bool IsArray,
	double? MinValue,
	double? MaxValue,
	CustomPropertyMediaTypes InputMediaTypes,
	CustomPropertyMediaTypes UnavailableMediaTypes,
	IReadOnlyList<CustomPropertyChoiceDefinition> Choices) {
	/// <summary>
	/// DB のレコードから設定を作成します。
	/// </summary>
	/// <param name="entity">選択肢も読み込んだレコード</param>
	/// <returns>カスタムプロパティの設定</returns>
	public static CustomPropertyDefinition FromEntity(CustomProperty entity) {
		ArgumentNullException.ThrowIfNull(entity);
		return new(
			entity.CustomPropertyId,
			entity.PropertyName,
			entity.ValueType,
			entity.IsArray,
			entity.MinValue,
			entity.MaxValue,
			entity.InputMediaTypes,
			entity.UnavailableMediaTypes,
			[
				.. entity.Choices
					.OrderBy(x => x.SortOrder)
					.ThenBy(x => x.CustomPropertyChoiceId)
					.Select(x => new CustomPropertyChoiceDefinition(x.CustomPropertyChoiceId, x.ChoiceName)),
			]);
	}

	/// <summary>
	/// ID で選択肢を探します。
	/// </summary>
	/// <param name="choiceId">選択肢ID</param>
	/// <returns>選択肢。見つからない場合は <c>null</c></returns>
	public CustomPropertyChoiceDefinition? FindChoice(int? choiceId) {
		return this.Choices.FirstOrDefault(x => x.Id == choiceId);
	}

	/// <summary>
	/// 数値が範囲の中にあるかどうかを判定します。
	/// </summary>
	/// <param name="number">数値</param>
	/// <returns>範囲の中にあるか、範囲を決めていなければ <c>true</c></returns>
	public bool IsInRange(double number) {
		return !(number < this.MinValue) && !(number > this.MaxValue);
	}

	/// <summary>
	/// 値を入れられるかどうかを判定します。
	/// </summary>
	/// <param name="mediaTypes">選択中のファイルの種類</param>
	/// <returns>選択中のファイルに、値を入れられないようにした種類が 1 つも含まれなければ <c>true</c></returns>
	public bool IsAvailableFor(IReadOnlyCollection<MediaType> mediaTypes) {
		ArgumentNullException.ThrowIfNull(mediaTypes);
		return !mediaTypes.Any(x => CustomPropertyMediaTypeHelper.Includes(this.UnavailableMediaTypes, x));
	}

	/// <summary>
	/// 値がなくても入力欄を表示するかどうかを判定します。
	/// </summary>
	/// <param name="mediaTypes">選択中のファイルの種類</param>
	/// <returns>選択中のファイルに値を入れられて、すべて設定で選んだ種類なら <c>true</c></returns>
	public bool AlwaysShowsInput(IReadOnlyCollection<MediaType> mediaTypes) {
		ArgumentNullException.ThrowIfNull(mediaTypes);
		return mediaTypes.Count > 0
			&& mediaTypes.All(x => CustomPropertyMediaTypeHelper.Includes(this.InputMediaTypes, x))
			&& this.IsAvailableFor(mediaTypes);
	}

	/// <summary>
	/// 複数の値を入れられる種類かどうかを判定します。はい・いいえは、両方を入れても意味がないため 1 つだけにします。
	/// </summary>
	/// <param name="valueType">値の種類</param>
	/// <returns>複数の値を入れられる種類なら <c>true</c></returns>
	public static bool CanBeArray(CustomPropertyValueType valueType) {
		return valueType != CustomPropertyValueType.Boolean;
	}
}