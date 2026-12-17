using System.Linq.Expressions;
using GenJsonConfig.Attributes;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// <see cref="MediaItem.Metadata"/>（JSON 列）のキー・値に対する検索条件を表します。
/// 検索入力欄で <c>meta.</c> のプレフィックス入力時にサジェストされ、
/// ダイアログでキー（空欄なら全キー対象）・演算子・値が確定した後に <see cref="WherePredicate"/> が有効な式ツリーを返します。
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("metadata")]
[Inject(InjectServiceLifetime.Transient)]
public class MetadataSearchCondition : IExcludableSearchCondition {
	/// <summary>
	/// 検索欄のサジェスト用プレフィックス。
	/// </summary>
	public const string Prefix = "meta.";

	private const string LikeEscapeCharacter = "\\";

	/// <summary>
	/// <see cref="MetadataSearchCondition"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public MetadataSearchCondition() {
	}

	/// <summary>
	/// 対象のメタデータキー。空文字列または空白のみの場合はすべてのキーを対象とします。
	/// </summary>
	public string Key {
		get;
		set;
	} = string.Empty;

	/// <summary>
	/// 比較演算子（<see cref="SearchTypeComparison.Equal"/> または <see cref="SearchTypeComparison.Contains"/>）。
	/// </summary>
	public SearchTypeComparison Operator {
		get;
		set;
	} = SearchTypeComparison.Contains;

	/// <summary>
	/// 検索する値。
	/// </summary>
	public string Value {
		get;
		set;
	} = string.Empty;

	/// <summary>
	/// <c>true</c> の場合、サジェスト用のスタブではなくユーザー入力済みの実条件として扱います。
	/// </summary>
	public bool IsConfigured {
		get;
		set;
	}

	/// <summary>
	/// 一致するものを除外する条件かどうか。
	/// </summary>
	public bool IsExcluded {
		get;
		set;
	}

	/// <inheritdoc />
	public string DisplayText {
		get {
			if (!this.IsConfigured) {
				return Prefix;
			}
			var op = this.Operator == SearchTypeComparison.Contains ? "contains" : "=";
			return $"{(this.IsExcluded ? "NOT " : string.Empty)}{Prefix}{this.Key} {op} {this.Value}";
		}
	}

	/// <inheritdoc />
	public Expression<Func<MediaItem, bool>>? WherePredicate {
		get {
			if (!this.IsConfigured || string.IsNullOrEmpty(this.Value)) {
				return null;
			}
			if (this.Operator is not (SearchTypeComparison.Equal or SearchTypeComparison.Contains)) {
				return null;
			}

			var valuePattern = this.Operator == SearchTypeComparison.Contains
				? $"%{EscapeLike(this.Value)}%"
				: EscapeLike(this.Value);

			if (string.IsNullOrWhiteSpace(this.Key)) {
				return m => m.Metadata != null
					&& m.Metadata.Entries.Any(e => EF.Functions.Like(e.Value, valuePattern, LikeEscapeCharacter));
			}

			var keyPattern = EscapeLike(this.Key.Trim());
			return m => m.Metadata != null
				&& m.Metadata.Entries.Any(e => EF.Functions.Like(e.Key, keyPattern, LikeEscapeCharacter)
					&& EF.Functions.Like(e.Value, valuePattern, LikeEscapeCharacter));
		}
	}

	/// <inheritdoc />
	public bool IsMatchForSuggest(string searchWord) {
		if (!this.IsConfigured) {
			return Prefix.Contains(searchWord, StringComparison.OrdinalIgnoreCase)
				|| searchWord.StartsWith(Prefix, StringComparison.OrdinalIgnoreCase);
		}
		return this.DisplayText.Contains(searchWord, StringComparison.OrdinalIgnoreCase);
	}

	/// <inheritdoc />
	public IExcludableSearchCondition WithExcluded(bool isExcluded) {
		return new MetadataSearchCondition {
			Key = this.Key,
			Operator = this.Operator,
			Value = this.Value,
			IsConfigured = this.IsConfigured,
			IsExcluded = isExcluded,
		};
	}

	/// <summary>
	/// SQL の LIKE パターン用に、ワイルドカード文字とエスケープ文字をエスケープします。
	/// </summary>
	/// <param name="value">元の文字列。</param>
	/// <returns>エスケープ済みの文字列。</returns>
	internal static string EscapeLike(string value) {
		return value
			.Replace("\\", "\\\\", StringComparison.Ordinal)
			.Replace("%", "\\%", StringComparison.Ordinal)
			.Replace("_", "\\_", StringComparison.Ordinal);
	}
}