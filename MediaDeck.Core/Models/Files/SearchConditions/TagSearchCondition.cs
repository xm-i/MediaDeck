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
			return this._tagsManager.Tags.FirstOrDefault(t => t.TagId == this.TagId)
				?? throw new InvalidOperationException($"Tag with Id {this.TagId} not found.");
		}
	}

	/// <summary>
	/// 対象タグの名前を取得します。タグが見つからない場合は <c>null</c> を返します。
	/// </summary>
	public string? TagName {
		get {
			return this._tagsManager.Tags.FirstOrDefault(t => t.TagId == this.TagId)?.TagName;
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

	/// <inheritdoc />
	public IExcludableSearchCondition WithExcluded(bool isExcluded) {
		return new TagSearchCondition(this._tagsManager) {
			TagId = this.TagId,
			RepresentativeText = this.RepresentativeText,
			IsExcluded = isExcluded,
		};
	}
}