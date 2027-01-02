using MediaDeck.Common.Base;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.Core.Models.Files.Filter;

/// <summary>
/// フィルタリング条件
/// </summary>
/// <remarks>
/// Add***Filterメソッドでフィルタークリエイターを<see cref="FilterItemObjects"/>に追加し、
/// <see cref="RemoveFilter(IFilterItemObject)"/>メソッドで削除する。
/// </remarks>
public class FilteringCondition : ModelBase {
	/// <summary>
	/// コンストラクタ
	/// </summary>
	/// <param name="filterObject">復元用フィルターオブジェクト</param>
	/// <param name="tagsManager">タグフィルターで子孫タグも含めるためのタグマネージャー。null の場合は指定したタグだけを対象にします</param>
	/// <param name="customProperties">カスタムプロパティの設定。null の場合、カスタムプロパティのフィルターには何も一致しません</param>
	public FilteringCondition(FilterObject filterObject, ITagsManager? tagsManager = null, CustomPropertiesManager? customProperties = null) {
		this.FilterObject = filterObject;
		// 名前は全タブで共有する FilterObject が持つため、ここでは破棄しない
		// （ToReadOnlyReactiveProperty() は元と同じインスタンスを返すため、AddTo すると共有の名前まで破棄される）
		this.DisplayName = filterObject.DisplayName;
		this.FilterItemObjects = this.FilterObject.FilterItemObjects;

		this._filterItems = this.FilterItemObjects.CreateView(x => FilterItemFactory.Create(x, tagsManager, customProperties)).AddTo(this.CompositeDisposable);

		this.FilterItemObjects.ObserveChanged()
			.Subscribe(_ => {
				this._onUpdateFilteringConditions.OnNext(Unit.Default);
			})
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 表示名
	/// </summary>
	public ReadOnlyReactiveProperty<string> DisplayName {
		get;
	}

	/// <summary>
	/// フィルター条件
	/// </summary>
	private readonly ISynchronizedView<IFilterItemObject, FilterItem> _filterItems;

	/// <summary>
	/// フィルター条件クリエイター
	/// </summary>
	public IReadOnlyObservableList<IFilterItemObject> FilterItemObjects {
		get;
	}

	/// <summary>
	/// フィルター条件変更通知Subject
	/// </summary>
	private readonly Subject<Unit> _onUpdateFilteringConditions = new();

	/// <summary>
	/// フィルター条件変更通知
	/// </summary>
	public Observable<Unit> OnUpdateFilteringConditions {
		get {
			return this._onUpdateFilteringConditions.AsObservable();
		}
	}

	/// <summary>
	/// フィルター保存用オブジェクト
	/// </summary>
	public FilterObject FilterObject {
		get;
	}

	/// <summary>
	/// フィルター条件に合致しているか判定する
	/// </summary>
	/// <param name="query">絞り込みクエリを適用するクエリ</param>
	/// <returns>結果</returns>
	public IQueryable<MediaItem> SetFilterConditions(IQueryable<MediaItem> query) {
		foreach (var filter in this._filterItems) {
			query = query.Where(filter.Condition);
		}
		return query;
	}

}