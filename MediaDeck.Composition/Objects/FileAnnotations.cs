namespace MediaDeck.Composition.Objects;

/// <summary>
/// ほかのソフトがファイルに書き込んだ、評価とキーワード。
/// </summary>
/// <param name="Rate">評価（1〜5）。評価なし・却下と書かれている場合は 0、何も書かれていない場合は <c>null</c></param>
/// <param name="Keywords">キーワード。書かれていない場合は空</param>
public sealed record FileAnnotations(int? Rate, IReadOnlyList<KeywordPath> Keywords) {
	/// <summary>
	/// 評価もキーワードも書かれていないことを表す値。
	/// </summary>
	public static FileAnnotations Empty {
		get;
	} = new(null, []);

	/// <summary>
	/// 書かれていない項目を、別の場所から読み取った内容で補います。
	/// </summary>
	/// <param name="other">補うのに使う内容</param>
	/// <returns>補った結果</returns>
	public FileAnnotations FillMissing(FileAnnotations other) {
		return new(this.Rate ?? other.Rate, this.Keywords.Count > 0 ? this.Keywords : other.Keywords);
	}
}

/// <summary>
/// 階層を持つキーワード。階層のないキーワードは <paramref name="Parent"/> が <c>null</c> になります。
/// </summary>
/// <param name="Name">キーワード</param>
/// <param name="Parent">1 つ上の階層のキーワード</param>
public sealed record KeywordPath(string Name, KeywordPath? Parent = null) {
	/// <summary>
	/// 最上位からの名前を並べた一覧からキーワードを作ります。前後の空白は取り除き、空の名前は飛ばします。
	/// </summary>
	/// <param name="names">最上位からの名前</param>
	/// <returns>キーワード。名前が 1 つもない場合は <c>null</c></returns>
	public static KeywordPath? Create(IEnumerable<string> names) {
		KeywordPath? path = null;
		foreach (var name in names.Select(x => x.Trim()).Where(x => x.Length > 0)) {
			path = new KeywordPath(name, path);
		}
		return path;
	}

	/// <summary>
	/// 自分と、上の階層のキーワードを、自分から順に取得します。
	/// </summary>
	/// <returns>キーワードの一覧</returns>
	public IEnumerable<KeywordPath> SelfAndAncestors() {
		for (var path = this; path is not null; path = path.Parent) {
			yield return path;
		}
	}
}