using System.Linq.Expressions;
using GenJsonConfig.Attributes;
using MediaDeck.Common.Utilities;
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
	/// <c>LIKE</c> のパターンで、ワイルドカードをそのままの文字として扱うためのエスケープ文字
	/// </summary>
	private const string LikeEscapeCharacter = "\\";

	/// <summary>
	/// ファイルパスまたは場所の表示名に単語を含むメディアを絞り込む条件を取得します。
	/// </summary>
	/// <remarks>
	/// 行ごとにアプリの関数を呼ばないよう、SQLite の <c>LIKE</c> だけで比べる。
	/// そのため大文字小文字は ASCII（英字）だけを同一視し、キリル文字・アクセント付き文字の大文字小文字、全角半角、ひらがなカタカナは区別する。
	/// 単語中の <c>%</c> や <c>_</c> は、ワイルドカードではなくそのままの文字として探す。
	/// </remarks>
	public Expression<Func<MediaItem, bool>>? WherePredicate {
		get {
			var pattern = $"%{EscapeLikePattern(this.Word)}%";
			Expression<Func<MediaItem, bool>> exp1 =
				MediaItem =>
					EF.Functions.Like(MediaItem.FilePath, pattern, LikeEscapeCharacter) ||
					EF.Functions.Like(MediaItem.Position!.DisplayName!, pattern, LikeEscapeCharacter);
			var exp = exp1.Body;
			var visitor = new ParameterVisitor(exp1.Parameters);

			return Expression.Lambda<Func<MediaItem, bool>>(exp,
				visitor.Parameters);
		}
	}

	/// <summary>
	/// <c>LIKE</c> のワイルドカード（<c>%</c>、<c>_</c>）とエスケープ文字を、そのままの文字として扱うようにエスケープします。
	/// </summary>
	/// <param name="word">単語。</param>
	/// <returns>エスケープした単語。</returns>
	private static string EscapeLikePattern(string word) {
		return word
			.Replace(LikeEscapeCharacter, LikeEscapeCharacter + LikeEscapeCharacter, StringComparison.Ordinal)
			.Replace("%", LikeEscapeCharacter + "%", StringComparison.Ordinal)
			.Replace("_", LikeEscapeCharacter + "_", StringComparison.Ordinal);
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