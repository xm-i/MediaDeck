namespace MediaDeck.Core.Models.DisplayItems;

/// <summary>
/// グリッドのカードに表示する 1 項目分の内容。
/// </summary>
/// <param name="Text">文字列（値がない場合は空文字列）</param>
/// <param name="Glyph">文字列の前に付ける Segoe Fluent Icons のグリフ（付けない場合は <see langword="null"/>）</param>
public readonly record struct MediaCardItemText(string Text, string? Glyph = null) {
	/// <summary>
	/// 値がないときの内容
	/// </summary>
	public static MediaCardItemText Empty {
		get;
	} = new(string.Empty);

	/// <summary>
	/// 表示するものがないかどうか
	/// </summary>
	public bool IsEmpty {
		get {
			return this.Text.Length == 0 && this.Glyph is null;
		}
	}
}