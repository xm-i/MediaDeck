using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// フィルター作成 ViewModel の共通部分（カテゴリの表示と、入力内容からフィルター項目を作って追加する処理）。
/// </summary>
public abstract class FilterCreatorViewModelBase : ViewModelBase, IFilterCreatorViewModel {
	private readonly ReactiveProperty<bool> _canAdd;

	/// <summary>
	/// <see cref="FilterCreatorViewModelBase"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="kind">フィルター作成種別。文言のリソースキー（<c>FilterCreator_{種別}_*</c>）にも使う。</param>
	/// <param name="iconGlyph">Segoe Fluent Icons のグリフ文字列。</param>
	protected FilterCreatorViewModelBase(
		ReactiveProperty<FilteringConditionEditorViewModel?> target,
		IStringProvider stringProvider,
		FilterCreatorKind kind,
		string iconGlyph) {
		this.StringProvider = stringProvider;
		this.Kind = kind;
		this.IconGlyph = iconGlyph;
		this.Title = stringProvider.GetString($"FilterCreator_{kind}_Title");
		this.ShortTitle = stringProvider.GetString($"FilterCreator_{kind}_ShortTitle");
		this.Description = stringProvider.GetString($"FilterCreator_{kind}_Description");
		this.IsSelected = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this._canAdd = new ReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.AddFilterCommand = this._canAdd.ToReactiveCommand(false).AddTo(this.CompositeDisposable);
		this.AddFilterCommand.Subscribe(_ => {
			if (this.CreateFilter() is not { } filter || target.Value is not { } condition) {
				return;
			}
			condition.AddFilter(filter);
			this.OnFilterAdded();
		}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 文字列リソースプロバイダーを取得します。
	/// </summary>
	protected IStringProvider StringProvider {
		get;
	}

	/// <inheritdoc />
	public FilterCreatorKind Kind {
		get;
	}

	/// <inheritdoc />
	public string Title {
		get;
	}

	/// <inheritdoc />
	public string ShortTitle {
		get;
	}

	/// <inheritdoc />
	public string IconGlyph {
		get;
	}

	/// <inheritdoc />
	public string Description {
		get;
	}

	/// <inheritdoc />
	public BindableReactiveProperty<bool> IsSelected {
		get;
	}

	/// <inheritdoc />
	public ReactiveCommand AddFilterCommand {
		get;
	}

	/// <summary>
	/// 入力が変わるたびに、追加できるかどうかを調べ直すようにします。派生クラスのコンストラクターの最後に呼び出します。
	/// </summary>
	/// <param name="inputs">入力の変更を知らせる Observable。</param>
	protected void ObserveInputs(params Observable<Unit>[] inputs) {
		Observable.Merge(inputs)
			.Subscribe(_ => this._canAdd.Value = this.CreateFilter() is not null)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 現在の入力から、追加するフィルター項目を作成します。
	/// </summary>
	/// <returns>フィルター項目。入力が足りない場合や正しくない場合は <see langword="null"/>。</returns>
	protected abstract IFilterItemObject? CreateFilter();

	/// <summary>
	/// フィルター項目を追加したあとの処理を行います。
	/// </summary>
	protected virtual void OnFilterAdded() {
	}

	/// <summary>
	/// 「含む」「含まない」の選択候補を作成します。
	/// </summary>
	/// <returns>選択候補。</returns>
	protected IReadOnlyList<DisplayObject<SearchTypeInclude>> CreateSearchTypeList() {
		return [
			new DisplayObject<SearchTypeInclude>(this.StringProvider.GetString("FilterCreator_Include"), SearchTypeInclude.Include),
			new DisplayObject<SearchTypeInclude>(this.StringProvider.GetString("FilterCreator_Exclude"), SearchTypeInclude.Exclude)
		];
	}
}