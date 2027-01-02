using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Models.Tags;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// タグフィルター作成ViewModel
/// </summary>
public class TagFilterCreatorViewModel : ViewModelBase, IFilterCreatorViewModel {
	private readonly IStringProvider _stringProvider;
	private readonly ITagsManager _tagsManager;

	/// <summary>
	/// <see cref="TagFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel</param>
	/// <param name="stringProvider">文字列リソースプロバイダー</param>
	/// <param name="tagsManager">タグマネージャー</param>
	public TagFilterCreatorViewModel(
		ReactiveProperty<FilteringConditionEditorViewModel?> target,
		IStringProvider stringProvider,
		ITagsManager tagsManager) {
		this._stringProvider = stringProvider;
		this._tagsManager = tagsManager;

		this.IsSelected = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.TagName = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SearchType = new BindableReactiveProperty<DisplayObject<SearchTypeInclude>?>().AddTo(this.CompositeDisposable);
		this.TagSuggestions = new BindableReactiveProperty<IReadOnlyList<TagSuggestionItem>>([])
			.AddTo(this.CompositeDisposable);

		this.SearchTypeList = [
			new DisplayObject<SearchTypeInclude>(this._stringProvider.GetString("FilterCreator_Include"), SearchTypeInclude.Include),
			new DisplayObject<SearchTypeInclude>(this._stringProvider.GetString("FilterCreator_Exclude"), SearchTypeInclude.Exclude)
		];
		this.SearchType.Value = this.SearchTypeList.First();

		this._tagsManager.Tags.ObserveChanged()
			.Subscribe(_ => {
				this.RefreshTagSuggestions();
			})
			.AddTo(this.CompositeDisposable);

		this.ModeList = [
			new DisplayObject<TagFilterMode>(this._stringProvider.GetString("FilterCreator_Tag_Mode_Tag"), TagFilterMode.Tag),
			new DisplayObject<TagFilterMode>(this._stringProvider.GetString("FilterCreator_Tag_Mode_Presence"), TagFilterMode.Presence)
		];
		this.Mode = new BindableReactiveProperty<DisplayObject<TagFilterMode>?>(this.ModeList[0]).AddTo(this.CompositeDisposable);
		this.HasTagsList = [
			new DisplayObject<bool>(this._stringProvider.GetString("FilterItem_TagPresence_True"), true),
			new DisplayObject<bool>(this._stringProvider.GetString("FilterItem_TagPresence_False"), false)
		];
		this.HasTags = new BindableReactiveProperty<DisplayObject<bool>?>(this.HasTagsList[0]).AddTo(this.CompositeDisposable);

		this.IsTagMode = this.Mode
			.Select(x => x?.Value == TagFilterMode.Tag)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsPresenceMode = this.Mode
			.Select(x => x?.Value == TagFilterMode.Presence)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.AddFilterCommand = this.TagName
			.CombineLatest(
				this.SearchType,
				this.Mode,
				this.HasTags,
				this._tagsManager.Tags.ObserveChanged().Select(_ => Unit.Default).Prepend(Unit.Default),
				(_, _, _, _, _) => this.CreateFilter() is not null)
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);

		this.AddFilterCommand.Subscribe(_ => {
			if (this.CreateFilter() is not { } filter) {
				return;
			}
			target.Value?.AddFilter(filter);
			this.TagName.Value = string.Empty;
			this.RefreshTagSuggestions(string.Empty);
		}).AddTo(this.CompositeDisposable);

		this.RefreshTagSuggestions();
	}

	/// <inheritdoc />
	public FilterCreatorKind Kind {
		get {
			return FilterCreatorKind.Tag;
		}
	}

	/// <inheritdoc />
	public string Title {
		get {
			return this._stringProvider.GetString("FilterCreator_Tag_Title");
		}
	}

	/// <inheritdoc />
	public string ShortTitle {
		get {
			return this._stringProvider.GetString("FilterCreator_Tag_ShortTitle");
		}
	}

	/// <inheritdoc />
	public string IconGlyph {
		get {
			return "\uE8EC";
		}
	}

	/// <inheritdoc />
	public string Description {
		get {
			return this._stringProvider.GetString("FilterCreator_Tag_Description");
		}
	}

	/// <inheritdoc />
	public BindableReactiveProperty<bool> IsSelected {
		get;
	}

	/// <summary>
	/// 絞り込みの種類（指定したタグ・タグの有無）の選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<TagFilterMode>?> Mode {
		get;
	}

	/// <summary>
	/// 絞り込みの種類の選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<TagFilterMode>> ModeList {
		get;
	}

	/// <summary>
	/// 指定したタグで絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsTagMode {
		get;
	}

	/// <summary>
	/// タグの有無で絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsPresenceMode {
		get;
	}

	/// <summary>
	/// タグが付いているか否かの選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<bool>?> HasTags {
		get;
	}

	/// <summary>
	/// タグが付いているか否かの選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<bool>> HasTagsList {
		get;
	}

	/// <summary>
	/// タグ名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> TagName {
		get;
	}

	/// <summary>
	/// 検索条件として指定のタグを含むものを検索するか、含まないものを検索するかを選択します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<SearchTypeInclude>?> SearchType {
		get;
	}

	/// <summary>
	/// 含む/含まないの選択候補を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<SearchTypeInclude>> SearchTypeList {
		get;
	}

	/// <summary>
	/// タグ入力欄のサジェスト候補一覧を取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<TagSuggestionItem>> TagSuggestions {
		get;
	}

	/// <inheritdoc />
	public ReactiveCommand AddFilterCommand {
		get;
	}

	/// <summary>
	/// 現在の入力から、追加するフィルター項目を作成します。
	/// </summary>
	/// <returns>フィルター項目。入力が足りない場合や、入力した名前のタグが無い場合は <see langword="null"/>。</returns>
	private IFilterItemObject? CreateFilter() {
		if (this.Mode.Value?.Value == TagFilterMode.Presence) {
			return this.HasTags.Value is { } hasTags ? new TagPresenceFilterItemObject { HasTags = hasTags.Value } : null;
		}
		var tag = this.FindTag(this.TagName.Value);
		if (this.SearchType.Value is not { } searchType || tag is null) {
			return null;
		}
		return new TagFilterItemObject {
			TagId = tag.TagId,
			TagName = tag.TagName,
			SearchType = searchType.Value
		};
	}

	/// <summary>
	/// 入力された名前のタグを探します。大文字と小文字は、タグの名前の重複の判定と同じ規則で区別しません。
	/// </summary>
	/// <param name="name">入力された名前。</param>
	/// <returns>タグ。無い場合は <c>null</c>。</returns>
	private ITagModel? FindTag(string name) {
		var tagName = name.Trim();
		return this._tagsManager.Tags.FirstOrDefault(x => SqliteNoCaseComparer.Instance.Equals(x.TagName, tagName));
	}

	/// <summary>
	/// 指定された文字列または現在の入力文字列に基づいてタグのサジェスト候補を更新します。
	/// </summary>
	/// <param name="queryText">検索文字列（省略時は現在の入力テキスト）。</param>
	public void RefreshTagSuggestions(string? queryText = null) {
		var query = (queryText ?? this.TagName.Value)?.Trim() ?? string.Empty;
		if (string.IsNullOrEmpty(query)) {
			this.TagSuggestions.Value = this._tagsManager.Tags
				.OrderByDescending(t => t.UsageCount.Value)
				.Take(20)
				.Select(t => new TagSuggestionItem(t.TagName, t.UsageCount.Value, null))
				.ToArray();
			return;
		}

		var matches = new List<TagSuggestionItem>();
		foreach (var tag in this._tagsManager.Tags.OrderByDescending(t => t.UsageCount.Value)) {
			if (tag.MatchesFilter(query, out var representativeText)) {
				matches.Add(new TagSuggestionItem(tag.TagName, tag.UsageCount.Value, representativeText));
				if (matches.Count >= 30) {
					break;
				}
			}
		}
		this.TagSuggestions.Value = matches;
	}
}