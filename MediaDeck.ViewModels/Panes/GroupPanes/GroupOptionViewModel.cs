using MediaDeck.Composition.Enum;

namespace MediaDeck.ViewModels.Panes.GroupPanes;

/// <summary>
/// グルーピングセレクターに表示する 1 つのグルーピングキー選択肢を表す ViewModel。
/// </summary>
public sealed class GroupOptionViewModel {
	/// <summary>
	/// <see cref="GroupOptionViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="key">グルーピングキー。</param>
	/// <param name="displayName">多言語表示名。</param>
	/// <param name="iconGlyph">アイコンのグリフ文字。</param>
	public GroupOptionViewModel(GroupKey key, string displayName, string iconGlyph) {
		this.Key = key;
		this.DisplayName = displayName;
		this.IconGlyph = iconGlyph;
	}

	/// <summary>
	/// グルーピングキーを取得します。
	/// </summary>
	public GroupKey Key {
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

	/// <summary>
	/// 表示名を返します。一覧の項目としてスクリーンリーダーに読み上げられます。
	/// </summary>
	/// <returns>表示名。</returns>
	public override string ToString() {
		return this.DisplayName;
	}
}