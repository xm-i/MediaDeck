using System.Linq.Expressions;
using GenJsonConfig.Attributes;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Tags;

namespace MediaDeck.Core.Models.Files.SearchConditions;

/// <summary>
/// タグによるメディアアイテムの検索条件
/// </summary>
[GenerateJsonConfigDto]
[JsonConfigDerivedType("tag")]
[Inject(InjectServiceLifetime.Transient)]
public class TagSearchCondition : IExcludableSearchCondition {
	private readonly ITagsManager _tagsManager;

	/// <summary>
	/// <see cref="TagSearchCondition"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="tagsManager">タグマネージャー</param>
	public TagSearchCondition(ITagsManager tagsManager) {
		this._tagsManager = tagsManager;
	}

	/// <summary>
	/// 検索対象のタグID
	/// </summary>
	public int TagId {
		get;
		set;
	}

	/// <summary>
	/// 一致するものを除外する条件かどうか
	/// </summary>
	public bool IsExcluded {
		get;
		set;
	}

	/// <summary>
	/// サジェストで一致したエイリアス表示用テキスト
	/// </summary>
	public string? RepresentativeText {
		get;
		set;
	}

	private ITagModel TargetTag {
		get {
			return this._tagsManager.FindTagById(this.TagId)
				?? throw new InvalidOperationException($"Tag with Id {this.TagId} not found.");
		}
	}

	/// <summary>
	/// 対象タグの名前を取得します。タグが見つからない場合は <c>null</c> を返します。
	/// </summary>
	public string? TagName {
		get {
			return this._tagsManager.FindTagById(this.TagId)?.TagName;
		}
	}

	/// <inheritdoc />
	public string DisplayText {
		get {
			try {
				var rep = this.RepresentativeText;
				if (rep != null) {
					rep = $" ({rep})";
				}
				return $"{(this.IsExcluded ? "NOT " : string.Empty)}TagName={this.TargetTag.TagName}{rep}";
			} catch (InvalidOperationException) {
				return $"{(this.IsExcluded ? "NOT " : string.Empty)}TagId={this.TagId}";
			}
		}
	}

	/// <inheritdoc />
	/// <remarks>
	/// 子孫タグ（子・孫…）が付いたメディアアイテムも対象にします。親子関係は取得するたびに現在の状態から計算します。
	/// </remarks>
	public Expression<Func<MediaItem, bool>>? WherePredicate {
		get {
			var tagIds = this._tagsManager.GetSelfAndDescendantTagIds(this.TagId).ToArray();
			if (tagIds.Length <= 1) {
				var tagId = this.TagId;
				return mediaItem => mediaItem.MediaItemTags.Any(x => x.TagId == tagId);
			}
			return mediaItem => mediaItem.MediaItemTags.Any(x => tagIds.Contains(x.TagId));
		}
	}

	/// <inheritdoc />
	public bool IsMatchForSuggest(string searchWord) {
		var result = this.TargetTag.MatchesFilter(searchWord, out var representativeText);
		this.RepresentativeText = representativeText;
		return result;
	}

	/// <summary>
	/// サジェストで入力と比べる名前（タグ名・読み・ローマ字と、別名のそれぞれ）を取得します。
	/// </summary>
	/// <returns>比べる名前。</returns>
	/// <exception cref="InvalidOperationException">タグが見つからない場合。</exception>
	internal IEnumerable<string?> GetSuggestNames() {
		return this.TargetTag.GetSearchNames();
	}

	/// <summary>
	/// 削除されたタグを指す条件を、検索条件リストから取り除きます。残すと、名前のない条件のまま、どのファイルにも一致しなくなるため。
	/// </summary>
	/// <param name="conditions">更新する検索条件リスト</param>
	/// <param name="tagId">削除されたタグの ID</param>
	public static void RemoveDeletedTag(IList<ISearchCondition> conditions, int tagId) {
		for (var i = conditions.Count - 1; i >= 0; i--) {
			if (conditions[i] is TagSearchCondition condition && condition.TagId == tagId) {
				conditions.RemoveAt(i);
			}
		}
	}

	/// <summary>
	/// 統合されて消えるタグを指す条件を、統合先のタグを指す条件に置き換えます。置き換えで同じ条件が重なった場合は 1 つにまとめます。
	/// </summary>
	/// <param name="conditions">更新する検索条件リスト</param>
	/// <param name="sourceTagId">統合されて消えるタグの ID</param>
	/// <param name="targetTagId">統合先のタグの ID</param>
	/// <returns>リストを変更した場合は <c>true</c></returns>
	public static bool ReplaceMergedTag(IList<ISearchCondition> conditions, int sourceTagId, int targetTagId) {
		var changed = false;
		for (var i = 0; i < conditions.Count; i++) {
			if (conditions[i] is TagSearchCondition condition && condition.TagId == sourceTagId) {
				conditions[i] = new TagSearchCondition(condition._tagsManager) { TagId = targetTagId, IsExcluded = condition.IsExcluded };
				changed = true;
			}
		}
		if (changed) {
			SearchConditionRows.RemoveDuplicates(conditions);
		}
		return changed;
	}

	/// <inheritdoc />
	public IExcludableSearchCondition WithExcluded(bool isExcluded) {
		return new TagSearchCondition(this._tagsManager) {
			TagId = this.TagId,
			RepresentativeText = this.RepresentativeText,
			IsExcluded = isExcluded,
		};
	}
}