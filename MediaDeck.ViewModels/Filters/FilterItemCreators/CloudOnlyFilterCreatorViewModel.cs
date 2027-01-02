using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// クラウドのみのファイルのフィルター作成ViewModel
/// </summary>
public class CloudOnlyFilterCreatorViewModel : FilterCreatorViewModelBase {
	/// <summary>
	/// <see cref="CloudOnlyFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	public CloudOnlyFilterCreatorViewModel(ReactiveProperty<FilteringConditionEditorViewModel?> target, IStringProvider stringProvider)
		: base(target, stringProvider, FilterCreatorKind.CloudOnly, "\uE753") {
		this.IsCloudOnlyList = [
			new DisplayObject<bool>(stringProvider.GetString("FilterItem_CloudOnly_True"), true),
			new DisplayObject<bool>(stringProvider.GetString("FilterItem_CloudOnly_False"), false)
		];
		this.IsCloudOnly = new BindableReactiveProperty<DisplayObject<bool>?>(this.IsCloudOnlyList[0]).AddTo(this.CompositeDisposable);

		this.ObserveInputs(this.IsCloudOnly.AsUnitObservable());
	}

	/// <summary>
	/// クラウドのみか、PC にあるかの選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<bool>?> IsCloudOnly {
		get;
	}

	/// <summary>
	/// クラウドのみか、PC にあるかの選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<bool>> IsCloudOnlyList {
		get;
	}

	/// <inheritdoc />
	protected override IFilterItemObject? CreateFilter() {
		return this.IsCloudOnly.Value is { } isCloudOnly ? new CloudOnlyFilterItemObject { IsCloudOnly = isCloudOnly.Value } : null;
	}
}