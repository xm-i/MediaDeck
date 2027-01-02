using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Primitives;

namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// 選択中のファイルに入っている、カスタムプロパティ 1 つの値の集計
/// </summary>
/// <param name="Definition">カスタムプロパティの設定</param>
/// <param name="FileCount">選択中のファイルの件数</param>
/// <param name="Values">入っている値と、その値が入ったファイルの件数</param>
/// <param name="EmptyFileCount">値が 1 つも入っていないファイルの件数</param>
/// <param name="IsAvailable">値を入れられるかどうか。値を入れられない種類のファイルを選んでいる間は <c>false</c></param>
/// <param name="AlwaysShowsInput">値が入っていなくても入力欄を表示するかどうか</param>
public sealed record CustomPropertyDetail(
	CustomPropertyDefinition Definition,
	int FileCount,
	IReadOnlyList<ValueCountPair<CustomPropertyValue>> Values,
	int EmptyFileCount,
	bool IsAvailable,
	bool AlwaysShowsInput) {
	/// <summary>
	/// 値の入ったファイルがあるかどうか
	/// </summary>
	public bool HasValue {
		get {
			return this.Values.Count > 0;
		}
	}

	/// <summary>
	/// ファイルによって値が違うかどうか。値の入っていないファイルが混ざっている場合も含みます。
	/// </summary>
	public bool IsMixed {
		get {
			return this.Values.Count > 1 || (this.Values.Count == 1 && this.EmptyFileCount > 0);
		}
	}

	/// <summary>
	/// 選択中のファイルの値を集計します。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <param name="valueSets">選択中のファイルの値</param>
	/// <param name="mediaTypes">選択中のファイルの種類</param>
	/// <returns>集計した結果。値は、複数の値を入れられる場合は見つかった順、1 つだけの場合は並べ替えと同じ順</returns>
	public static CustomPropertyDetail Create(CustomPropertyDefinition definition, IReadOnlyCollection<CustomPropertyValueSet> valueSets, IReadOnlyCollection<MediaType> mediaTypes) {
		ArgumentNullException.ThrowIfNull(definition);
		ArgumentNullException.ThrowIfNull(valueSets);
		var counts = new Dictionary<CustomPropertyValue, int>();
		// Dictionary は追加した順を保証しないため、見つかった順は別に持つ
		var foundValues = new List<CustomPropertyValue>();
		var emptyFileCount = 0;
		foreach (var valueSet in valueSets) {
			var values = valueSet.Get(definition.Id);
			if (values.Count == 0) {
				emptyFileCount++;
			}
			foreach (var value in values.Distinct()) {
				if (counts.TryAdd(value, 1)) {
					foundValues.Add(value);
				} else {
					counts[value]++;
				}
			}
		}
		var orderedValues = definition.IsArray ? foundValues : Sort(definition, foundValues);
		return new(
			definition,
			valueSets.Count,
			[.. orderedValues.Select(x => new ValueCountPair<CustomPropertyValue>(x, counts[x]))],
			emptyFileCount,
			definition.IsAvailableFor(mediaTypes),
			definition.AlwaysShowsInput(mediaTypes));
	}

	/// <summary>
	/// 値を、並べ替えと同じ順（数値は小さい順、選択肢は並び順など）に並べます。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <param name="values">値</param>
	/// <returns>並べた値</returns>
	private static IEnumerable<CustomPropertyValue> Sort(CustomPropertyDefinition definition, IEnumerable<CustomPropertyValue> values) {
		return definition.ValueType switch {
			CustomPropertyValueType.Number => values.OrderBy(x => x.Number),
			// はいを先にする
			CustomPropertyValueType.Boolean => values.OrderByDescending(x => x.Number),
			CustomPropertyValueType.Choice => values.OrderBy(x => definition.Choices.Index().FirstOrDefault(y => y.Item.Id == x.ChoiceId, (int.MaxValue, null!)).Index),
			_ => values.OrderBy(x => x.Text ?? string.Empty, SqliteNoCaseComparer.Instance),
		};
	}
}