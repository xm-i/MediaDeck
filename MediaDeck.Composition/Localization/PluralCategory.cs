namespace MediaDeck.Composition.Localization;

/// <summary>
/// Unicode CLDR の基数（cardinal）複数形カテゴリを表します。
/// </summary>
public enum PluralCategory {
	/// <summary>
	/// 単数形（例: 英語・ドイツ語・スペイン語・イタリア語の 1、フランス語・ポルトガル語の 0/1、ロシア語の 1/21/31...）。
	/// </summary>
	One,

	/// <summary>
	/// 少数形（例: ロシア語の 2-4/22-24...）。
	/// </summary>
	Few,

	/// <summary>
	/// 多数形（例: ロシア語の 0/5-20/25-30...）。
	/// </summary>
	Many,

	/// <summary>
	/// その他（日本語・中国語・韓国語の全整数、および各言語の既定カテゴリ）。
	/// </summary>
	Other,
}