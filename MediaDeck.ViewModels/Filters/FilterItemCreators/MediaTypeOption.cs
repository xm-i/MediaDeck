using MediaDeck.Composition.Enum;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// メディアタイプフィルターの選択肢を表すモデルクラス。
/// </summary>
public sealed class MediaTypeOption {
	/// <summary>
	/// <see cref="MediaTypeOption"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="displayString">表示名。</param>
	/// <param name="value">メディアタイプ。</param>
	/// <param name="iconGlyph">アイコングリフ。</param>
	public MediaTypeOption(string displayString, MediaType value, string iconGlyph) {
		this.DisplayString = displayString;
		this.Value = value;
		this.IconGlyph = iconGlyph;
	}

	/// <summary>
	/// 表示名を取得します。
	/// </summary>
	public string DisplayString {
		get;
	}

	/// <summary>
	/// メディアタイプを取得します。
	/// </summary>
	public MediaType Value {
		get;
	}

	/// <summary>
	/// Segoe Fluent Icons のグリフ文字列を取得します。
	/// </summary>
	public string IconGlyph {
		get;
	}
}