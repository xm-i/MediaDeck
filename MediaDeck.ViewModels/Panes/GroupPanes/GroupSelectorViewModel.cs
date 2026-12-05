using System.ComponentModel;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files.Group;
using MediaDeck.Core.Models.Files.Sort;

namespace MediaDeck.ViewModels.Panes.GroupPanes;

/// <summary>
/// グルーピング条件と並び順方向を選択するペインの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class GroupSelectorViewModel : ViewModelBase {
	/// <summary>
	/// <see cref="GroupSelectorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">グルーピングセレクターモデル。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	public GroupSelectorViewModel(GroupSelector model, IStringProvider stringProvider) {
		this.GroupOptions = GroupKeyHelper.AllKeys
			.Select(key => new GroupOptionViewModel(
				key,
				GroupKeyHelper.GetKeyDisplayName(key, stringProvider),
				GroupKeyHelper.GetKeyIconGlyph(key)))
			.ToArray();

		var defaultOption = this.GroupOptions.First(x => x.Key == GroupKey.None);
		var initialOption = this.GroupOptions.FirstOrDefault(x => x.Key == model.CurrentGroupKey.Value) ?? defaultOption;

		this.CurrentOption = model.CurrentGroupKey.ToTwoWayBindableReactiveProperty(
			key => this.GroupOptions.FirstOrDefault(o => o.Key == key) ?? defaultOption,
			option => option?.Key ?? GroupKey.None,
			initialOption,
			this.CompositeDisposable);

		this.Direction = model.Direction.ToTwoWayBindableReactiveProperty(
			model.Direction.Value,
			this.CompositeDisposable);

		this.IsGroupingEnabled = this.CurrentOption
			.Select(option => option.Key != GroupKey.None)
			.ToBindableReactiveProperty(initialOption.Key != GroupKey.None)
			.AddTo(this.CompositeDisposable);

		this.DirectionDisplayName = this.Direction
			.Select(dir => SortDisplayHelper.GetDirectionDisplayName(dir, stringProvider))
			.ToBindableReactiveProperty(SortDisplayHelper.GetDirectionDisplayName(this.Direction.Value, stringProvider))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 選択可能なグルーピングキーの一覧を取得します。
	/// </summary>
	public IReadOnlyList<GroupOptionViewModel> GroupOptions {
		get;
	}

	/// <summary>
	/// 現在選択されているグルーピングキー選択肢を取得します。
	/// </summary>
	public BindableReactiveProperty<GroupOptionViewModel> CurrentOption {
		get;
	}

	/// <summary>
	/// グルーピングの並び順方向を取得します。
	/// </summary>
	public BindableReactiveProperty<ListSortDirection> Direction {
		get;
	}

	/// <summary>
	/// グルーピングが有効であるか（<see cref="GroupKey.None"/> 以外か）を取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsGroupingEnabled {
		get;
	}

	/// <summary>
	/// 現在の並び順方向の表示名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> DirectionDisplayName {
		get;
	}
}