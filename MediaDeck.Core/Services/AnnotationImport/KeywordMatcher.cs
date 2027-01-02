using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Objects;

namespace MediaDeck.Core.Services.AnnotationImport;

/// <summary>
/// キーワードに当てはまる今あるタグを、名前とエイリアスで探すクラス。
/// </summary>
internal sealed class KeywordMatcher {
	private readonly Dictionary<string, List<AnnotationTag>> _tagsByText = new(SqliteNoCaseComparer.Instance);

	/// <summary>
	/// <see cref="KeywordMatcher"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tags">今あるタグ</param>
	public KeywordMatcher(IEnumerable<ITagModel> tags) {
		var orderedTags = tags.OrderBy(x => x.TagId).Select(x => (Model: x, Tag: new AnnotationTag(x.TagName, x))).ToArray();
		// 名前が同じタグを先頭にするため、すべての名前を登録してからエイリアスを登録する
		foreach (var (_, tag) in orderedTags) {
			this.Add(tag.Name, tag);
		}
		foreach (var (model, tag) in orderedTags) {
			foreach (var alias in model.TagAliases.Select(x => x.Alias.Trim()).Where(x => x.Length > 0)) {
				this.Add(alias, tag);
			}
		}
	}

	/// <summary>
	/// キーワードに当てはまる今あるタグを取得します。
	/// </summary>
	/// <param name="keyword">キーワード</param>
	/// <returns>当てはまるタグ。名前が同じタグ、エイリアスが同じタグを作った順、の順に並べたもの</returns>
	public IReadOnlyList<AnnotationTag> Find(string keyword) {
		return this._tagsByText.TryGetValue(keyword, out var tags) ? tags : [];
	}

	/// <summary>
	/// 調べたファイルごとに、付けるタグをまだ決めていないキーワードを取得します。
	/// </summary>
	/// <param name="files">調べたファイル</param>
	/// <returns>取り込めるものがあるファイル</returns>
	/// <remarks>
	/// タグの名前は重複できないため、階層が違っても同じ名前のキーワードは 1 つにまとめ、ファイルの間でも同じ <see cref="KeywordMatch"/> を使う。
	/// </remarks>
	public IReadOnlyList<AnnotationImportFile> Match(IEnumerable<ScannedAnnotations> files) {
		var matches = new Dictionary<string, KeywordMatch>(SqliteNoCaseComparer.Instance);
		var results = new List<AnnotationImportFile>();
		foreach (var file in files) {
			var keywords = file.Keywords
				.Select(x => this.GetOrAdd(matches, x))
				// 前に取り込んだときに選ばなかったタグを、次に調べたときにまた付けようとしないように、どれかが付いていれば済んだものとする
				.Where(x => !x.Tags.Any(tag => tag.ExistingTag is { } existing && file.TagIds.Contains(existing.TagId)))
				.Distinct()
				.ToArray();
			if (file.Rate is not null || keywords.Length > 0) {
				results.Add(new(file.File, file.Rate, keywords));
			}
		}
		return results;
	}

	/// <summary>
	/// 名前かエイリアスからタグを探せるように登録します。
	/// </summary>
	/// <param name="text">名前かエイリアス</param>
	/// <param name="tag">タグ</param>
	private void Add(string text, AnnotationTag tag) {
		if (!this._tagsByText.TryGetValue(text, out var tags)) {
			tags = [];
			this._tagsByText.Add(text, tags);
		}
		if (!tags.Contains(tag)) {
			tags.Add(tag);
		}
	}

	/// <summary>
	/// キーワードの対応を取得します。まだなければ、上の階層も含めて作ります。
	/// </summary>
	/// <param name="matches">作成済みの対応</param>
	/// <param name="keyword">キーワード</param>
	/// <returns>対応</returns>
	private KeywordMatch GetOrAdd(Dictionary<string, KeywordMatch> matches, KeywordPath keyword) {
		if (!matches.TryGetValue(keyword.Name, out var match)) {
			match = new KeywordMatch(keyword.Name, this.Find(keyword.Name) is { Count: > 0 } tags ? tags : [new AnnotationTag(keyword.Name, null)]);
			matches.Add(keyword.Name, match);
		}
		// 階層のない書き方のファイルが先にあっても、階層のある書き方が見つかったら親子にする
		if (match.Tags[0] is { ExistingTag: null, Parent: null } newTag && keyword.Parent is { } parentKeyword) {
			var parent = this.GetOrAdd(matches, parentKeyword).Tags[0];
			if (!IsSelfOrDescendant(newTag, parent)) {
				newTag.Parent = parent;
			}
		}
		return match;
	}

	/// <summary>
	/// 親にすると循環するかどうかを調べます。ファイルによって親子が逆に書かれていることがあるため。
	/// </summary>
	/// <param name="tag">子にするタグ</param>
	/// <param name="parent">親にするタグ</param>
	/// <returns><paramref name="parent"/> が自分自身か、その子孫である場合は <c>true</c></returns>
	private static bool IsSelfOrDescendant(AnnotationTag tag, AnnotationTag parent) {
		for (var current = parent; current is not null; current = current.Parent) {
			if (current == tag) {
				return true;
			}
		}
		return false;
	}
}