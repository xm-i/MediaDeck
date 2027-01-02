using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 説明フィルター作成ViewModel
/// </summary>
public class DescriptionFilterCreatorViewModel : FilterCreatorViewModelBase {
	/// <summary>
	/// <see cref="DescriptionFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public DescriptionFilterCreatorViewModel(ReactiveProperty<FilteringConditionEditorViewModel?> target, IStringProvider stringProvider)
		: base(target, stringProvider, FilterCreatorKind.Description, "\uE8E4") {
		this.ModeList = [
			new DisplayObject<DescriptionFilterMode>(stringProvider.GetString("FilterCreator_Description_Mode_Text"), DescriptionFilterMode.Text),
			new DisplayObject<DescriptionFilterMode>(stringProvider.GetString("FilterCreator_Description_Mode_Presence"), DescriptionFilterMode.Presence)
		];
		this.Mode = new BindableReactiveProperty<DisplayObject<DescriptionFilterMode>?>(this.ModeList[0]).AddTo(this.CompositeDisposable);
		this.Text = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SearchTypeList = this.CreateSearchTypeList();
		this.SearchType = new BindableReactiveProperty<DisplayObject<SearchTypeInclude>?>(this.SearchTypeList[0]).AddTo(this.CompositeDisposable);
		this.PresenceList = [
			new DisplayObject<SearchTypeInclude>(stringProvider.GetString("FilterItem_Description_HasValue"), SearchTypeInclude.Include),
			new DisplayObject<SearchTypeInclude>(stringProvider.GetString("FilterItem_Description_HasNoValue"), SearchTypeInclude.Exclude)
		];
		this.Presence = new BindableReactiveProperty<DisplayObject<SearchTypeInclude>?>(this.PresenceList[0]).AddTo(this.CompositeDisposable);

		this.IsTextMode = this.Mode
			.Select(x => x?.Value == DescriptionFilterMode.Text)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.IsPresenceMode = this.Mode
			.Select(x => x?.Value == DescriptionFilterMode.Presence)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.ObserveInputs(
			this.Mode.AsUnitObservable(),
			this.Text.AsUnitObservable(),
			this.SearchType.AsUnitObservable(),
			this.Presence.AsUnitObservable());
	}

	/// <summary>
	/// 絞り込みの種類（文字列・説明の有無）の選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<DescriptionFilterMode>?> Mode {
		get;
	}

	/// <summary>
	/// 絞り込みの種類の選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<DescriptionFilterMode>> ModeList {
		get;
	}

	/// <summary>
	/// 説明に含まれる文字列で絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsTextMode {
		get;
	}

	/// <summary>
	/// 説明の有無で絞り込む種類が選ばれているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsPresenceMode {
		get;
	}

	/// <summary>
	/// 説明に含まれる文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> Text {
		get;
	}

	/// <summary>
	/// 含むものに絞り込むか、含まないものに絞り込むかの選択状態を取得します。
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
	/// 説明が入っているものに絞り込むか、入っていないものに絞り込むかの選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<SearchTypeInclude>?> Presence {
		get;
	}

	/// <summary>
	/// 説明の有無の選択候補を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<SearchTypeInclude>> PresenceList {
		get;
	}

	/// <inheritdoc />
	protected override IFilterItemObject? CreateFilter() {
		switch (this.Mode.Value?.Value) {
			case DescriptionFilterMode.Text when this.SearchType.Value is { } searchType && !string.IsNullOrWhiteSpace(this.Text.Value):
				return new DescriptionFilterItemObject { Text = this.Text.Value.Trim(), SearchType = searchType.Value };
			case DescriptionFilterMode.Presence when this.Presence.Value is { } presence:
				return new DescriptionFilterItemObject { SearchType = presence.Value };
			default:
				return null;
		}
	}

	/// <inheritdoc />
	protected override void OnFilterAdded() {
		this.Text.Value = string.Empty;
	}
}