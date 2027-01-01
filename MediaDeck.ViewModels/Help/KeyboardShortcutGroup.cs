namespace MediaDeck.ViewModels.Help;

/// <summary>
/// ショートカットキー一覧の、使う場面ごとのまとまり。
/// </summary>
/// <param name="Title">見出し。</param>
/// <param name="Note">使える条件の説明。ない場合は空文字。</param>
/// <param name="Items">ショートカットキー。</param>
public sealed record KeyboardShortcutGroup(string Title, string Note, IReadOnlyList<KeyboardShortcutItem> Items) {
	/// <summary>
	/// 使える条件の説明があるかどうかを取得します。
	/// </summary>
	public bool HasNote {
		get {
			return this.Note.Length > 0;
		}
	}
}

/// <summary>
/// ショートカットキー一覧の 1 行。
/// </summary>
/// <param name="Keys">キーの組み合わせの表示文字列。複数ある場合は、<paramref name="Description"/> に書いた操作の順に並べます。</param>
/// <param name="Description">操作の説明。</param>
public sealed record KeyboardShortcutItem(IReadOnlyList<string> Keys, string Description);