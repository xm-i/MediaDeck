using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.Core.Models.Tags;

/// <summary>
/// タグを統合したときの、エイリアスと親子関係を決めるクラス。
/// </summary>
public static class TagMergePlanner {
	/// <summary>
	/// <paramref name="source"/> を <paramref name="target"/> に統合したときの内容を決めます。
	/// </summary>
	/// <param name="source">統合されて消えるタグ</param>
	/// <param name="target">統合先のタグ</param>
	/// <param name="tags">今あるすべてのタグ</param>
	/// <returns>統合で変わる内容</returns>
	public static TagMergePlan Create(ITagModel source, ITagModel target, IReadOnlyCollection<ITagModel> tags) {
		ArgumentNullException.ThrowIfNull(source);
		ArgumentNullException.ThrowIfNull(target);
		ArgumentNullException.ThrowIfNull(tags);

		var parentIds = tags.ToDictionary(x => x.TagId, x => x.ParentTagId);
		int[] targetAndAncestorIds = [target.TagId, .. TagHierarchy.GetAncestorIds(id => parentIds.GetValueOrDefault(id), target.TagId)];
		var children = tags.Where(x => x.ParentTagId == source.TagId).ToArray();
		var reparentedChild = children.FirstOrDefault(x => targetAndAncestorIds.Contains(x.TagId));
		return new TagMergePlan(
			source,
			target,
			MergeAliases(source, target),
			[.. children.Where(x => x != reparentedChild)],
			reparentedChild);
	}

	/// <summary>
	/// 消えるタグの名前・読みとエイリアスを、統合先のエイリアスに加えます。
	/// 統合先の名前やエイリアスと同じ（英字の大文字と小文字は区別しない）ものは増やさず、読みがない場合は読みだけを補います。
	/// </summary>
	/// <param name="source">統合されて消えるタグ</param>
	/// <param name="target">統合先のタグ</param>
	/// <returns>統合後の統合先のエイリアス</returns>
	private static List<TagMergeAlias> MergeAliases(ITagModel source, ITagModel target) {
		var result = target.TagAliases
			.Select(x => new TagMergeAlias(x.Alias, NormalizeRuby(x.Ruby), TagMergeAliasChange.None))
			.ToList();
		var sourceNames = source.TagAliases
			.Select(x => (Name: x.Alias, x.Ruby))
			.Prepend((Name: source.TagName, source.Ruby))
			// エイリアスの欄を追加しただけで空のままのものは移さない
			.Where(x => !string.IsNullOrWhiteSpace(x.Name) && !IsSameName(x.Name, target.TagName));
		foreach (var (name, sourceRuby) in sourceNames) {
			var ruby = NormalizeRuby(sourceRuby);
			if (result.Exists(x => IsSameName(x.Alias, name) && (ruby == null || x.Ruby == ruby))) {
				continue;
			}
			var index = result.FindIndex(x => IsSameName(x.Alias, name) && x.Ruby == null);
			if (index < 0) {
				result.Add(new TagMergeAlias(name, ruby, TagMergeAliasChange.Added));
			} else {
				var change = result[index].Change == TagMergeAliasChange.Added ? TagMergeAliasChange.Added : TagMergeAliasChange.RubyFilled;
				result[index] = result[index] with {
					Ruby = ruby,
					Change = change
				};
			}
		}
		return result;
	}

	/// <summary>
	/// 前後の空白と、英字の大文字と小文字の違いを除いて同じ名前かどうかを判定します。
	/// </summary>
	/// <param name="left">名前</param>
	/// <param name="right">比較する名前</param>
	/// <returns>同じ名前とみなす場合は <c>true</c></returns>
	private static bool IsSameName(string left, string right) {
		return SqliteNoCaseComparer.Instance.Equals(left.Trim(), right.Trim());
	}

	/// <summary>
	/// 空の読みを <c>null</c> にそろえます。
	/// </summary>
	/// <param name="ruby">読み</param>
	/// <returns>読み。空の場合は <c>null</c></returns>
	private static string? NormalizeRuby(string? ruby) {
		return string.IsNullOrWhiteSpace(ruby) ? null : ruby;
	}
}