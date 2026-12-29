namespace MediaDeck.Composition.Objects;

/// <summary>
/// 1 つのファイルに入っているカスタムプロパティの値すべて。中身は変わらない。
/// </summary>
public sealed class CustomPropertyValueSet {
	/// <summary>
	/// プロパティID ごとの値（入れた順）
	/// </summary>
	private readonly Dictionary<int, CustomPropertyValue[]> _values;

	/// <summary>
	/// 値が 1 つも入っていない状態
	/// </summary>
	public static CustomPropertyValueSet Empty {
		get;
	} = new([]);

	/// <summary>
	/// <see cref="CustomPropertyValueSet"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="values">プロパティID と値の組。同じプロパティの値は、入れた順に並べる</param>
	public CustomPropertyValueSet(IEnumerable<(int CustomPropertyId, CustomPropertyValue Value)> values) {
		this._values = values
			.GroupBy(x => x.CustomPropertyId, x => x.Value)
			.ToDictionary(x => x.Key, x => x.ToArray());
	}

	/// <summary>
	/// 指定したプロパティの値を取得します。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <returns>値（入れた順）。入っていない場合は空</returns>
	public IReadOnlyList<CustomPropertyValue> Get(int customPropertyId) {
		return this._values.TryGetValue(customPropertyId, out var values) ? values : [];
	}
}