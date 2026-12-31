using System.Globalization;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Tags;

namespace MediaDeck.ViewModels.Tags;

/// <summary>
/// タグを統合する前に並べて見せる、消えるタグの今の内容と、統合先のタグの統合後の内容。
/// </summary>
/// <param name="SourceName">消えるタグの名前</param>
/// <param name="SourceRows">消えるタグの今の内容</param>
/// <param name="TargetName">統合先のタグの名前</param>
/// <param name="TargetRows">統合先のタグの統合後の内容。変わる行には印が付く</param>
/// <param name="Note">見ただけでは分からない変化の説明。ない場合は空文字列</param>
public sealed record TagMergeComparison(
	string SourceName,
	IReadOnlyList<TagMergeRow> SourceRows,
	string TargetName,
	IReadOnlyList<TagMergeRow> TargetRows,
	string Note) {
	/// <summary>
	/// 説明を表示するかどうか
	/// </summary>
	public bool HasNote {
		get {
			return this.Note.Length > 0;
		}
	}

	/// <summary>
	/// 統合で変わる内容から、表示する内容を作ります。
	/// </summary>
	/// <param name="preview">統合で変わる内容</param>
	/// <param name="tagsManager">子タグと親タグの名前を調べるためのタグマネージャー</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <returns>表示する内容</returns>
	public static TagMergeComparison Create(TagMergePreview preview, ITagsManager tagsManager, IStringProvider stringProvider) {
		ArgumentNullException.ThrowIfNull(preview);
		ArgumentNullException.ThrowIfNull(tagsManager);
		ArgumentNullException.ThrowIfNull(stringProvider);
		return new Builder(preview, tagsManager, stringProvider).Build();
	}

	/// <summary>
	/// 表示する内容を組み立てるクラス。
	/// </summary>
	/// <param name="preview">統合で変わる内容</param>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	private sealed class Builder(TagMergePreview preview, ITagsManager tagsManager, IStringProvider stringProvider) {
		private readonly TagMergePlan _plan = preview.Plan;
		private readonly ITagModel _source = preview.Plan.Source;
		private readonly ITagModel _target = preview.Plan.Target;

		/// <summary>
		/// 表示する内容を組み立てます。
		/// </summary>
		/// <returns>表示する内容</returns>
		public TagMergeComparison Build() {
			// 親タグを使っていない組み合わせでは、親タグの行を出さない
			var showsParent = this._source.ParentTagId != null || this._target.ParentTagId != null;
			var note = this._plan.ReparentedChild is { } child && child != this._target
				? stringProvider.GetString("TagMergeDialog_ReparentedChildNote", child.TagName, this._target.TagName)
				: string.Empty;
			return new TagMergeComparison(
				this._source.TagName,
				[.. this.CreateSourceRows(showsParent)],
				this._target.TagName,
				[.. this.CreateTargetRows(showsParent)],
				note);
		}

		/// <summary>
		/// 消えるタグの今の内容の行を作ります。
		/// </summary>
		/// <param name="showsParent">親タグの行を出すかどうか</param>
		/// <returns>行</returns>
		private IEnumerable<TagMergeRow> CreateSourceRows(bool showsParent) {
			yield return this.CreateRow("TagMergeDialog_Ruby", this.ToLine(this._source.Ruby));
			yield return this.CreateRow("TagMergeDialog_Category", this.ToLine(this._source.TagCategory.TagCategoryName));
			if (showsParent) {
				yield return this.CreateRow("TagMergeDialog_ParentTag", this.ToLine(this.FindTagName(this._source.ParentTagId)));
			}
			// 説明は統合先に引き継がれないため、必要なら写せるように選択できるようにする
			yield return this.CreateRow("TagMergeDialog_Detail", this.ToLine(this._source.Detail) with {
				IsSelectable = true
			});
			yield return this.CreateRow("TagMergeDialog_Aliases", this.ToLine(stringProvider.JoinList(this._source.TagAliases
				.Where(x => !string.IsNullOrWhiteSpace(x.Alias))
				.Select(x => this.FormatAlias(x.Alias, x.Ruby)))));
			yield return this.CreateRow("TagMergeDialog_ChildTags", this.ToLine(stringProvider.JoinList(this.GetChildren(this._source).Select(x => x.TagName))));
			yield return this.CreateRow("TagMergeDialog_Files", this.ToLine(this.FormatFileCount(preview.SourceFileCount)));
		}

		/// <summary>
		/// 統合先のタグの統合後の内容の行を作ります。
		/// </summary>
		/// <param name="showsParent">親タグの行を出すかどうか</param>
		/// <returns>行</returns>
		private IEnumerable<TagMergeRow> CreateTargetRows(bool showsParent) {
			yield return this.CreateRow("TagMergeDialog_Ruby", this.ToLine(this._target.Ruby));
			yield return this.CreateRow("TagMergeDialog_Category", this.ToLine(this._target.TagCategory.TagCategoryName));
			if (showsParent) {
				var parentName = this.FindTagName(this._target.ParentTagId);
				yield return this.CreateRow(
					"TagMergeDialog_ParentTag",
					this._plan.TargetParentTagId == this._target.ParentTagId
						? this.ToLine(parentName)
						: this.ToChangedLine(parentName, this.FindTagName(this._plan.TargetParentTagId)));
			}
			yield return this.CreateRow("TagMergeDialog_Detail", this.ToLine(this._target.Detail));
			yield return this.CreateRow("TagMergeDialog_Aliases", [.. this.CreateAliasLines()]);
			yield return this.CreateRow("TagMergeDialog_ChildTags", [.. this.CreateChildLines()]);
			yield return this.CreateRow("TagMergeDialog_Files", [.. this.CreateFileLines()]);
		}

		/// <summary>
		/// 統合後のエイリアスを、変わらないものは 1 行にまとめ、変わるものは 1 つずつの行にします。
		/// </summary>
		/// <returns>表示する行</returns>
		private IEnumerable<TagMergeLine> CreateAliasLines() {
			var aliases = this._plan.Aliases.Where(x => !string.IsNullOrWhiteSpace(x.Alias)).ToArray();
			var unchanged = aliases.Where(x => x.Change == TagMergeAliasChange.None).ToArray();
			if (unchanged.Length > 0) {
				yield return this.ToLine(stringProvider.JoinList(unchanged.Select(x => this.FormatAlias(x.Alias, x.Ruby))));
			}
			foreach (var alias in aliases.Except(unchanged)) {
				var text = this.FormatAlias(alias.Alias, alias.Ruby);
				yield return alias.Change == TagMergeAliasChange.Added ? ToAddedLine(text) : this.ToChangedLine(alias.Alias, text);
			}
			if (aliases.Length == 0) {
				yield return this.ToLine(null);
			}
		}

		/// <summary>
		/// 統合後の子タグを、変わらないものは 1 行にまとめ、変わるものは 1 つずつの行にします。
		/// 消えるタグが統合先の子だった場合は、なくなる子として示します。
		/// </summary>
		/// <returns>表示する行</returns>
		private IEnumerable<TagMergeLine> CreateChildLines() {
			var children = this.GetChildren(this._target).ToArray();
			if (children.Contains(this._source)) {
				yield return new TagMergeLine(this._source.TagName, TagMergeLineKind.Removed);
			}
			var unchanged = children.Where(x => x != this._source).ToArray();
			if (unchanged.Length > 0) {
				yield return this.ToLine(stringProvider.JoinList(unchanged.Select(x => x.TagName)));
			}
			foreach (var child in this._plan.AddedChildren) {
				yield return ToAddedLine(child.TagName);
			}
			if (children.Length == 0 && this._plan.AddedChildren.Count == 0) {
				yield return this.ToLine(null);
			}
		}

		/// <summary>
		/// 統合先のタグが付いたファイルの数の変化の行を作ります。
		/// </summary>
		/// <returns>表示する行</returns>
		private IEnumerable<TagMergeLine> CreateFileLines() {
			var before = this.FormatFileCount(preview.TargetFileCount);
			yield return preview.MergedFileCount == preview.TargetFileCount
				? this.ToLine(before)
				: this.ToChangedLine(before, this.FormatFileCount(preview.MergedFileCount));
			if (preview.SharedFileCount > 0) {
				// 2 つの数を足しても合わない理由を添える
				yield return new TagMergeLine(
					stringProvider.GetPluralString("TagMergeDialog_SharedFilesFormat", preview.SharedFileCount, FormatNumber(preview.SharedFileCount)),
					TagMergeLineKind.Muted);
			}
		}

		/// <summary>
		/// 見出しを付けた行を作ります。変わる内容が 1 つでもあれば、変わる行とします。
		/// </summary>
		/// <param name="labelKey">見出しのリソースキー</param>
		/// <param name="lines">内容</param>
		/// <returns>行</returns>
		private TagMergeRow CreateRow(string labelKey, params IReadOnlyList<TagMergeLine> lines) {
			return new TagMergeRow(
				stringProvider.GetString(labelKey),
				lines,
				lines.Any(x => x.Kind is TagMergeLineKind.Changed or TagMergeLineKind.Removed));
		}

		/// <summary>
		/// 変わらない内容の行を作ります。内容がない場合は「なし」とします。
		/// </summary>
		/// <param name="text">内容</param>
		/// <returns>表示する行</returns>
		private TagMergeLine ToLine(string? text) {
			return string.IsNullOrWhiteSpace(text)
				? new TagMergeLine(stringProvider.GetString("TagMergeDialog_None"), TagMergeLineKind.Muted)
				: new TagMergeLine(text, TagMergeLineKind.Normal);
		}

		/// <summary>
		/// 増える内容の行を作ります。
		/// </summary>
		/// <param name="text">内容</param>
		/// <returns>表示する行</returns>
		private static TagMergeLine ToAddedLine(string text) {
			return new TagMergeLine($"+ {text}", TagMergeLineKind.Changed);
		}

		/// <summary>
		/// 前と後の内容を並べた行を作ります。
		/// </summary>
		/// <param name="before">統合前の内容</param>
		/// <param name="after">統合後の内容。なくなる場合は null</param>
		/// <returns>表示する行</returns>
		private TagMergeLine ToChangedLine(string? before, string? after) {
			return new TagMergeLine(
				stringProvider.GetString("TagMergeDialog_ChangeFormat", this.ToLine(before).Text, this.ToLine(after).Text),
				TagMergeLineKind.Changed);
		}

		/// <summary>
		/// エイリアスに、あれば読みを添えます（「ネコ（読み: ねこ）」）。
		/// </summary>
		/// <param name="alias">エイリアス</param>
		/// <param name="ruby">読み</param>
		/// <returns>表示用の文字列</returns>
		private string FormatAlias(string alias, string? ruby) {
			return string.IsNullOrWhiteSpace(ruby)
				? alias
				: stringProvider.FormatParenthesized(alias, stringProvider.GetString("TagMergeDialog_RubyFormat", ruby));
		}

		private string FormatFileCount(int count) {
			return stringProvider.GetPluralString("Common_ItemCountFormat", count, FormatNumber(count));
		}

		private static string FormatNumber(int value) {
			return value.ToString("N0", CultureInfo.CurrentCulture);
		}

		private IEnumerable<ITagModel> GetChildren(ITagModel tag) {
			return tagsManager.Tags.Where(x => x.ParentTagId == tag.TagId);
		}

		private string? FindTagName(int? tagId) {
			return tagId is { } id ? tagsManager.FindTagById(id)?.TagName : null;
		}
	}
}

/// <summary>
/// タグの統合の表示の 1 行（「エイリアス」など）。
/// </summary>
/// <param name="Label">見出し</param>
/// <param name="Lines">内容</param>
/// <param name="IsChanged">統合で変わるかどうか</param>
public sealed record TagMergeRow(string Label, IReadOnlyList<TagMergeLine> Lines, bool IsChanged);

/// <summary>
/// タグの統合の表示の、1 つの見出しの中の内容。
/// </summary>
/// <param name="Text">内容</param>
/// <param name="Kind">内容の種類</param>
/// <param name="IsSelectable">文字を選択してコピーできるようにするかどうか</param>
public sealed record TagMergeLine(string Text, TagMergeLineKind Kind, bool IsSelectable = false);

/// <summary>
/// タグの統合の表示の、内容の種類。
/// </summary>
public enum TagMergeLineKind {
	/// <summary>変わらない内容</summary>
	Normal,

	/// <summary>「なし」や補足</summary>
	Muted,

	/// <summary>統合で増えるか、変わる内容</summary>
	Changed,

	/// <summary>統合でなくなる内容</summary>
	Removed
}