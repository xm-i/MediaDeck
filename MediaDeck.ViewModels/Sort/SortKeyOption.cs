using MediaDeck.Composition.Enum;

namespace MediaDeck.ViewModels.Sort;

/// <summary>
/// ソートキーの選択肢を表すモデルクラス。
/// </summary>
public sealed class SortKeyOption {
	/// <summary>
	/// <see cref="SortKeyOption"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="key">ソートキー。</param>
	/// <param name="displayName">表示名。</param>
	/// <param name="iconGlyph">アイコングリフ。</param>
	/// <param name="customPropertyId">カスタムプロパティの選択肢の場合の、カスタムプロパティの ID。</param>
	/// <param name="caption">名前の横に小さく出す説明。</param>
	public SortKeyOption(SortItemKey key, string displayName, string iconGlyph, int? customPropertyId = null, string caption = "") {
		this.Key = key;
		this.DisplayName = displayName;
		this.IconGlyph = iconGlyph;
		this.CustomPropertyId = customPropertyId;
		this.Caption = caption;
	}

	/// <summary>
	/// ソートキーを取得します。
	/// </summary>
	public SortItemKey Key {
		get;
	}

	/// <summary>
	/// カスタムプロパティの ID を取得します。カスタムプロパティでない場合は <see langword="null"/>。
	/// </summary>
	public int? CustomPropertyId {
		get;
	}

	/// <summary>
	/// 名前の横に小さく出す説明を取得します。作り付けの項目と同じ名前のカスタムプロパティを見分けるために使います。
	/// </summary>
	public string Caption {
		get;
	}

	/// <summary>
	/// 表示名を取得します。
	/// </summary>
	public string DisplayName {
		get;
	}

	/// <summary>
	/// Segoe Fluent Icons のグリフ文字列を取得します。
	/// </summary>
	public string IconGlyph {
		get;
	}
}