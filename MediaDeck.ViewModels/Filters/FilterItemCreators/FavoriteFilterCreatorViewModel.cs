using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// お気に入りフィルター作成ViewModel
/// </summary>
public class FavoriteFilterCreatorViewModel : FilterCreatorViewModelBase {
	/// <summary>
	/// <see cref="FavoriteFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public FavoriteFilterCreatorViewModel(ReactiveProperty<FilteringConditionEditorViewModel?> target, IStringProvider stringProvider)
		: base(target, stringProvider, FilterCreatorKind.Favorite, "\uEB51") {
		this.IsFavoriteList = [
			new DisplayObject<bool>(stringProvider.GetString("FilterItem_Favorite_True"), true),
			new DisplayObject<bool>(stringProvider.GetString("FilterItem_Favorite_False"), false)
		];
		this.IsFavorite = new BindableReactiveProperty<DisplayObject<bool>?>(this.IsFavoriteList[0]).AddTo(this.CompositeDisposable);

		this.ObserveInputs(this.IsFavorite.AsUnitObservable());
	}

	/// <summary>
	/// お気に入りか、お気に入り以外かの選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<bool>?> IsFavorite {
		get;
	}

	/// <summary>
	/// お気に入りか、お気に入り以外かの選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<bool>> IsFavoriteList {
		get;
	}

	/// <inheritdoc />
	protected override IFilterItemObject? CreateFilter() {
		return this.IsFavorite.Value is { } isFavorite ? new FavoriteFilterItemObject { IsFavorite = isFavorite.Value } : null;
	}
}