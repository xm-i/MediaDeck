namespace MediaDeck.Core.Models.CustomProperties;

/// <summary>
/// カスタムプロパティの選択肢
/// </summary>
/// <param name="Id">選択肢ID</param>
/// <param name="Name">選択肢の名前</param>
public sealed record CustomPropertyChoiceDefinition(int Id, string Name) {
	/// <summary>
	/// スクリーンリーダーが読み上げる名前を返します。
	/// </summary>
	/// <returns>選択肢の名前</returns>
	public override string ToString() {
		return this.Name;
	}
}