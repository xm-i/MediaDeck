namespace MediaDeck.Composition.Interfaces.Tags;

/// <summary>
/// タグの統合で変わる、エイリアスと親子関係の内容。
/// </summary>
/// <param name="Source">統合されて消えるタグ</param>
/// <param name="Target">統合先のタグ</param>
/// <param name="Aliases">統合後の統合先のエイリアスの一覧</param>
/// <param name="AddedChildren">新しく統合先の子になるタグ</param>
/// <param name="ReparentedChild">
/// 統合先の子にはせず、消えるタグの親へ付け替えるタグ。消えるタグの子のうち、統合先自身か、統合先の祖先にあたるもの（多くても 1 つ）。
/// 統合先の子にすると親子関係が循環するため。ない場合は <c>null</c>
/// </param>
public sealed record TagMergePlan(
	ITagModel Source,
	ITagModel Target,
	IReadOnlyList<TagMergeAlias> Aliases,
	IReadOnlyList<ITagModel> AddedChildren,
	ITagModel? ReparentedChild) {
	/// <summary>
	/// 統合後の、統合先の親タグ ID。親を持たない場合は <c>null</c>
	/// </summary>
	public int? TargetParentTagId {
		get {
			return this.ReparentedChild == this.Target ? this.Source.ParentTagId : this.Target.ParentTagId;
		}
	}
}

/// <summary>
/// 統合後の統合先のエイリアス。
/// </summary>
/// <param name="Alias">エイリアス</param>
/// <param name="Ruby">読み。ない場合は <c>null</c></param>
/// <param name="Change">統合で変わる内容</param>
public sealed record TagMergeAlias(string Alias, string? Ruby, TagMergeAliasChange Change);

/// <summary>
/// 統合先のエイリアスが、統合でどう変わるか。
/// </summary>
public enum TagMergeAliasChange {
	/// <summary>変わらない</summary>
	None,

	/// <summary>新しく増える</summary>
	Added,

	/// <summary>読みのなかったエイリアスに、読みが付く</summary>
	RubyFilled
}