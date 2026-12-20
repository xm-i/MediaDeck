namespace MediaDeck.Composition.Interfaces;

/// <summary>
/// ローカライズ済み文字列リソースへの薄いアクセサ。
/// ViewModel / Service など UI 非依存層から
/// Resources.resw のキーを安全に解決するために利用する。
/// </summary>
public interface IStringProvider {
	/// <summary>
	/// 指定したリソースキーに対応するローカライズ文字列を取得する。
	/// 見つからない場合は <paramref name="key"/> をそのまま返す。
	/// </summary>
	/// <param name="key">resw のキー（例: "ConfigWindow_Title"）。</param>
	public string GetString(string key);

	/// <summary>
	/// <see cref="string.Format(System.IFormatProvider, string, object?[])"/> 互換のフォーマット適用版。
	/// </summary>
	public string GetString(string key, params object?[] args);

	/// <summary>
	/// 指定した件数に応じて CLDR の複数形規則でリソースキー（例: <c>{baseKey}_One</c> / <c>{baseKey}_Other</c>）を選び、
	/// フォーマットを適用したローカライズ文字列を取得する。
	/// </summary>
	/// <param name="baseKey">サフィックス（<c>_One</c> 等）を除いたベースキー（例: "Archive_FilesCountFormat"）。</param>
	/// <param name="count">複数形カテゴリの判定に使う整数件数。</param>
	/// <param name="args">フォーマット引数。省略または空の場合は <paramref name="count"/> が <c>{0}</c> として渡される。</param>
	/// <returns>ローカライズされた文字列。</returns>
	public string GetPluralString(string baseKey, long count, params object?[] args);

	/// <summary>
	/// アプリの表示言語ではなく、指定した言語の文字列を返すプロバイダーを取得する。
	/// Web ビューアのように、ブラウザーの言語で文言を出したい場合に使う。
	/// </summary>
	/// <remarks>
	/// 既定の実装は自分自身を返す（言語を切り替えられない実装やテストのスタブ向け）。
	/// 対応していない言語を指定した場合は、リソースの既定の言語へフォールバックする。
	/// </remarks>
	/// <param name="languageTag">言語タグ（例: "ja-JP"、"zh-TW"）。</param>
	/// <returns>指定した言語の文字列を返すプロバイダー。</returns>
	public IStringProvider ForLanguage(string languageTag) {
		return this;
	}
}