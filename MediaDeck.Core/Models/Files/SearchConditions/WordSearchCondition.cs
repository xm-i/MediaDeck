using System.Linq.Expressions;
using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.SearchConditions;

[GenerateJsonConfigDto]
[JsonConfigDerivedType("word")]
[Inject(InjectServiceLifetime.Transient)]
public class WordSearchCondition : IExcludableSearchCondition {
	public WordSearchCondition() {
	}

	/// <summary>
	/// 一致するものを除外する条件かどうか
	/// </summary>
	public bool IsExcluded {
		get;
		set;
	}

	public string Word {
		get {
			return field ?? throw new InvalidOperationException($"{nameof(this.Word)} is not initialized.");
		}

		set {
			field = value;
		}
	}

	public string DisplayText {
		get {
			return $"{(this.IsExcluded ? "NOT " : string.Empty)}Word={this.Word}";
		}
	}

	/// <summary>
	/// ファイルパスまたは場所の表示名に単語を含むメディアを絞り込む条件を取得します。
	/// </summary>
	/// <remarks>
	/// SQLite の <c>LIKE</c> は ASCII の大文字小文字しか同一視しないため、両辺を <see cref="MediaDeckDbContext.NormalizeSearchText"/> でそろえてから比べる
	/// （キリル文字・アクセント付き文字の大文字小文字、全角半角、ひらがなカタカナの違いを無視する）。
	/// <c>LIKE</c> と違い、単語中の <c>%</c> や <c>_</c> もそのままの文字として探す。
	/// </remarks>
	public Expression<Func<MediaItem, bool>>? WherePredicate {
		get {
			var normalizedWord = MediaDeckDbContext.NormalizeSearchText(this.Word) ?? string.Empty;
			Expression<Func<MediaItem, bool>> exp1 =
				MediaItem =>
					MediaDeckDbContext.NormalizeSearchText(MediaItem.FilePath)!.Contains(normalizedWord) ||
					MediaDeckDbContext.NormalizeSearchText(MediaItem.Position!.DisplayName)!.Contains(normalizedWord);
			var exp = exp1.Body;
			var visitor = new ParameterVisitor(exp1.Parameters);

			return Expression.Lambda<Func<MediaItem, bool>>(exp,
				visitor.Parameters);
		}
	}

	/// <summary>
	/// 入力中の文字列が単語に含まれるかどうかを、大文字小文字・全角半角・ひらがなカタカナの違いを無視して判定します。
	/// </summary>
	/// <param name="searchWord">入力中の文字列。</param>
	/// <returns>含む場合は <see langword="true"/>。</returns>
	public bool IsMatchForSuggest(string searchWord) {
		return SearchTextNormalizer.Contains(this.Word, searchWord);
	}

	/// <inheritdoc />
	public IExcludableSearchCondition WithExcluded(bool isExcluded) {
		return new WordSearchCondition { Word = this.Word, IsExcluded = isExcluded };
	}
}