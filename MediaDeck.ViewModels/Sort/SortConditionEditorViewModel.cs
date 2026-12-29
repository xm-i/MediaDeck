using System.ComponentModel;

using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Sort;

namespace MediaDeck.ViewModels.Sort;

/// <summary>
/// 単一のソート条件セットを編集するための ViewModel クラス。
/// </summary>
public class SortConditionEditorViewModel : ViewModelBase {
	private readonly IStringProvider _stringProvider;
	private readonly CustomPropertiesManager _customProperties;
	private readonly ISynchronizedView<SortItemObject, SortItemEditorViewModel> _sortItemsView;

	/// <summary>
	/// <see cref="SortConditionEditorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">ソート設定オブジェクト。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	/// <param name="candidateSortKeys">共有するソートキー選択候補一覧。カスタムプロパティを変えると、新しい一覧に置き換わる。</param>
	/// <param name="directionOptions">共有するソート方向選択候補一覧（省略時は新規生成）。</param>
	/// <param name="moveUp">上へ移動コールバック。</param>
	/// <param name="moveDown">下へ移動コールバック。</param>
	public SortConditionEditorViewModel(
		SortObject model,
		IStringProvider stringProvider,
		CustomPropertiesManager customProperties,
		BindableReactiveProperty<IReadOnlyList<SortKeyOption>> candidateSortKeys,
		IReadOnlyList<SortDirectionOption>? directionOptions = null,
		Action<SortConditionEditorViewModel>? moveUp = null,
		Action<SortConditionEditorViewModel>? moveDown = null) {
		this.Model = model;
		this._stringProvider = stringProvider;
		this._customProperties = customProperties;

		this.DisplayName = this.Model.DisplayName
			.ToTwoWayBindableReactiveProperty(this.Model.DisplayName.Value ?? string.Empty, this.CompositeDisposable);

		this.CandidateSortKeys = candidateSortKeys;
		this.SelectedSortKey = new BindableReactiveProperty<SortKeyOption?>(this.CandidateSortKeys.Value.FirstOrDefault())
			.AddTo(this.CompositeDisposable);
		// 一覧が置き換わると画面の選択は外れるため、選び直す
		this.CandidateSortKeys
			.Skip(1)
			.Subscribe(options => this.SelectedSortKey.Value = options.FirstOrDefault())
			.AddTo(this.CompositeDisposable);

		this.DirectionOptions = directionOptions ?? CreateDirectionOptions(stringProvider);
		this.SelectedDirectionOption = new BindableReactiveProperty<SortDirectionOption?>(this.DirectionOptions[0])
			.AddTo(this.CompositeDisposable);
		this.Direction = new BindableReactiveProperty<ListSortDirection>(ListSortDirection.Ascending)
			.AddTo(this.CompositeDisposable);

		this.SelectedDirectionOption.Subscribe(option => {
			if (option is not null && this.Direction.Value != option.Direction) {
				this.Direction.Value = option.Direction;
			}
		}).AddTo(this.CompositeDisposable);

		this.Direction.Subscribe(dir => {
			var option = this.DirectionOptions.FirstOrDefault(x => x.Direction == dir);
			if (option is not null && !ReferenceEquals(this.SelectedDirectionOption.Value, option)) {
				this.SelectedDirectionOption.Value = option;
			}
		}).AddTo(this.CompositeDisposable);

		this._sortItemsView = this.Model.SortItemObjects
			.CreateViewWithDisposal(x => new SortItemEditorViewModel(
				x,
				this._stringProvider,
				this._customProperties,
				this.ToggleSortItemDirection,
				this.MoveSortItemUp,
				this.MoveSortItemDown,
				this.RemoveSortItem))
			.AddTo(this.CompositeDisposable);

		this.SortItems = this._sortItemsView
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);

		this.SortItemCount = new BindableReactiveProperty<int>(0).AddTo(this.CompositeDisposable);
		this.HasSortItems = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsEmpty = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.SummaryText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.CanMoveUp = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CanMoveDown = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this.MoveUpCommand = this.CanMoveUp.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.MoveUpCommand.Subscribe(_ => {
			moveUp?.Invoke(this);
		}).AddTo(this.CompositeDisposable);

		this.MoveDownCommand = this.CanMoveDown.ToReactiveCommand().AddTo(this.CompositeDisposable);
		this.MoveDownCommand.Subscribe(_ => {
			moveDown?.Invoke(this);
		}).AddTo(this.CompositeDisposable);

		// 同じキーを 2 回以上並べても 2 つ目以降はソート結果に影響しないため、使用済みのキーは追加できないようにする
		this.AddSortItemCommand = this.SelectedSortKey
			.CombineLatest(
				this.Model.SortItemObjects.ObserveChanged().Select(_ => Unit.Default).Prepend(Unit.Default),
				(key, _) => key is not null && !this.ContainsSortKey(key.Key, key.CustomPropertyId))
			.ToReactiveCommand()
			.AddTo(this.CompositeDisposable);
		this.AddSortItemCommand.Subscribe(_ => {
			if (this.SelectedSortKey.Value is not { } selectedKey) {
				return;
			}
			this.AddSortItemIfNotExists(selectedKey.Key, selectedKey.CustomPropertyId);
		}).AddTo(this.CompositeDisposable);

		this.AddSortItemByKeyCommand = new ReactiveCommand<SortItemKey?>().AddTo(this.CompositeDisposable);
		this.AddSortItemByKeyCommand.Subscribe(x => {
			if (x is not { } sortItemKey) {
				return;
			}
			this.AddSortItemIfNotExists(sortItemKey, null);
		}).AddTo(this.CompositeDisposable);

		this.RemoveSortItemCommand = new ReactiveCommand<SortItemObject>().AddTo(this.CompositeDisposable);
		this.RemoveSortItemCommand.Subscribe(this.RemoveSortItem).AddTo(this.CompositeDisposable);

		this.Model.SortItemObjects.ObserveChanged()
			.Subscribe(_ => {
				this.UpdateSortItemStates();
			})
			.AddTo(this.CompositeDisposable);

		// カスタムプロパティの名前を変えたときに、要約の名前も合わせる
		customProperties.Definitions
			.Skip(1)
			.Subscribe(_ => this.UpdateSortItemStates())
			.AddTo(this.CompositeDisposable);

		this.UpdateSortItemStates();
	}

	/// <summary>
	/// モデルを取得します。
	/// </summary>
	public SortObject Model {
		get;
	}

	/// <summary>
	/// 表示名を取得します。
	/// </summary>
	public BindableReactiveProperty<string> DisplayName {
		get;
	}

	/// <summary>
	/// UI表示用の適用済みソート項目一覧を取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<SortItemEditorViewModel> SortItems {
		get;
	}

	/// <summary>
	/// ソートキー選択候補一覧を取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<SortKeyOption>> CandidateSortKeys {
		get;
	}

	/// <summary>
	/// 選択中のソートキー候補を取得します。
	/// </summary>
	public BindableReactiveProperty<SortKeyOption?> SelectedSortKey {
		get;
	}

	/// <summary>
	/// ソート方向選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<SortDirectionOption> DirectionOptions {
		get;
	}

	/// <summary>
	/// 選択中のソート方向オプションを取得します。
	/// </summary>
	public BindableReactiveProperty<SortDirectionOption?> SelectedDirectionOption {
		get;
	}

	/// <summary>
	/// 設定用ソート方向を取得します。
	/// </summary>
	public BindableReactiveProperty<ListSortDirection> Direction {
		get;
	}

	/// <summary>
	/// 登録されているソート項目の件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> SortItemCount {
		get;
	}

	/// <summary>
	/// ソート項目が1件以上登録されているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasSortItems {
		get;
	}

	/// <summary>
	/// ソート項目が0件であるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmpty {
		get;
	}

	/// <summary>
	/// 条件の概要テキストを取得します。
	/// </summary>
	public BindableReactiveProperty<string> SummaryText {
		get;
	}

	/// <summary>
	/// 選択中のソートキーと方向でソート項目を追加するコマンドを取得します。
	/// </summary>
	public ReactiveCommand AddSortItemCommand {
		get;
	}

	/// <summary>
	/// 指定したソートキーでソート項目を追加するコマンドを取得します。
	/// </summary>
	public ReactiveCommand<SortItemKey?> AddSortItemByKeyCommand {
		get;
	}

	/// <summary>
	/// 指定したソート項目を削除するコマンドを取得します。
	/// </summary>
	public ReactiveCommand<SortItemObject> RemoveSortItemCommand {
		get;
	}

	/// <summary>
	/// 上へ移動可能かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanMoveUp {
		get;
	}

	/// <summary>
	/// 下へ移動可能かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanMoveDown {
		get;
	}

	/// <summary>
	/// 表示順を1つ上へ移動するコマンドを取得します。
	/// </summary>
	public ReactiveCommand MoveUpCommand {
		get;
	}

	/// <summary>
	/// 表示順を1つ下へ移動するコマンドを取得します。
	/// </summary>
	public ReactiveCommand MoveDownCommand {
		get;
	}

	/// <summary>
	/// リスト内のインデックスと総数に基づいて移動可能状態を更新します。
	/// </summary>
	/// <param name="index">0始まりの現在のインデックス。</param>
	/// <param name="totalCount">総項目数。</param>
	public void UpdatePosition(int index, int totalCount) {
		this.CanMoveUp.Value = index > 0;
		this.CanMoveDown.Value = index >= 0 && index < totalCount - 1;
	}

	/// <summary>
	/// 指定したソート項目の昇順/降順を反転します。
	/// </summary>
	/// <param name="item">対象のソート項目。</param>
	public void ToggleSortItemDirection(SortItemObject item) {
		var index = this.FindSortItemIndex(item);
		if (index < 0) {
			return;
		}
		var reversed = item.Direction == ListSortDirection.Ascending
			? ListSortDirection.Descending
			: ListSortDirection.Ascending;
		this.Model.ReplaceSortItemObject(index, item.SortItemKey, reversed, item.CustomPropertyId);
	}

	/// <summary>
	/// 指定したソート項目を1つ上（優先順位を高く）へ移動します。
	/// </summary>
	/// <param name="item">対象のソート項目。</param>
	public void MoveSortItemUp(SortItemObject item) {
		var index = this.FindSortItemIndex(item);
		if (index > 0) {
			this.Model.MoveSortItemObject(index, index - 1);
		}
	}

	/// <summary>
	/// 指定したソート項目を1つ下（優先順位を低く）へ移動します。
	/// </summary>
	/// <param name="item">対象のソート項目。</param>
	public void MoveSortItemDown(SortItemObject item) {
		var index = this.FindSortItemIndex(item);
		if (index >= 0 && index < this.Model.SortItemObjects.Count - 1) {
			this.Model.MoveSortItemObject(index, index + 1);
		}
	}

	/// <summary>
	/// 指定したソート項目を削除します。
	/// </summary>
	/// <param name="item">対象のソート項目。</param>
	public void RemoveSortItem(SortItemObject item) {
		var index = this.FindSortItemIndex(item);
		if (index >= 0) {
			this.Model.SortItemObjects.RemoveAt(index);
		} else {
			this.Model.RemoveSortItemObject(item);
		}
	}

	/// <summary>
	/// ソートキー選択候補一覧を生成します。カスタムプロパティは、作り付けの項目の下に並べます。
	/// </summary>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定（並び順）。</param>
	/// <returns>ソートキー選択候補一覧。</returns>
	public static IReadOnlyList<SortKeyOption> CreateCandidateSortKeys(IStringProvider stringProvider, IReadOnlyList<CustomPropertyDefinition> customProperties) {
		return [
			// ランダムは、作り付けの項目の最後に並べる（列挙値は保存済みの設定のため末尾追加している）
			.. Enum.GetValues<SortItemKey>()
				.Where(k => k != SortItemKey.CustomProperty)
				.OrderBy(k => k == SortItemKey.Random)
				.Select(k => new SortKeyOption(
					k,
					SortDisplayHelper.GetKeyDisplayName(k, stringProvider),
					SortDisplayHelper.GetKeyIconGlyph(k))),
			.. customProperties.Select(x => new SortKeyOption(
				SortItemKey.CustomProperty,
				x.Name,
				CustomPropertyTypeDisplay.GetIconGlyph(x.ValueType),
				x.Id,
				SortDisplayHelper.GetKeyDisplayName(SortItemKey.CustomProperty, stringProvider))),
		];
	}

	/// <summary>
	/// ソート方向選択候補一覧を生成します。
	/// </summary>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <returns>ソート方向選択候補一覧。</returns>
	public static IReadOnlyList<SortDirectionOption> CreateDirectionOptions(IStringProvider stringProvider) {
		return [
			new SortDirectionOption(
				ListSortDirection.Ascending,
				SortDisplayHelper.GetDirectionDisplayName(ListSortDirection.Ascending, stringProvider),
				SortDisplayHelper.GetDirectionIconGlyph(ListSortDirection.Ascending)),
			new SortDirectionOption(
				ListSortDirection.Descending,
				SortDisplayHelper.GetDirectionDisplayName(ListSortDirection.Descending, stringProvider),
				SortDisplayHelper.GetDirectionIconGlyph(ListSortDirection.Descending))
		];
	}

	private int FindSortItemIndex(SortItemObject item) {
		for (var i = 0; i < this.Model.SortItemObjects.Count; i++) {
			if (ReferenceEquals(this.Model.SortItemObjects[i], item)) {
				return i;
			}
		}
		return this.Model.SortItemObjects.IndexOf(item);
	}

	/// <summary>
	/// 指定したキーのソート項目がすでにあるかどうかを判定します。
	/// </summary>
	/// <param name="sortItemKey">ソートキー</param>
	/// <param name="customPropertyId">カスタムプロパティの ID</param>
	/// <returns>すでにある場合は <c>true</c></returns>
	private bool ContainsSortKey(SortItemKey sortItemKey, int? customPropertyId) {
		return this.Model.SortItemObjects.Any(x => x.SortItemKey == sortItemKey && x.CustomPropertyId == customPropertyId);
	}

	/// <summary>
	/// 指定したキーのソート項目がまだなければ、現在の方向で追加します。
	/// </summary>
	/// <param name="sortItemKey">ソートキー</param>
	/// <param name="customPropertyId">カスタムプロパティの ID</param>
	private void AddSortItemIfNotExists(SortItemKey sortItemKey, int? customPropertyId) {
		if (this.ContainsSortKey(sortItemKey, customPropertyId)) {
			return;
		}
		this.Model.AddSortItemObject(sortItemKey, this.Direction.Value, customPropertyId);
	}

	private void UpdateSortItemStates() {
		var totalCount = this.Model.SortItemObjects.Count;
		var fallbackIndex = 0;
		foreach (var vm in this._sortItemsView) {
			var actualIndex = this.FindSortItemIndex(vm.Model);
			vm.UpdatePosition(actualIndex >= 0 ? actualIndex : fallbackIndex, totalCount);
			fallbackIndex++;
		}

		this.SortItemCount.Value = totalCount;
		this.HasSortItems.Value = totalCount > 0;
		this.IsEmpty.Value = totalCount == 0;
		this.SummaryText.Value = SortDisplayHelper.FormatSummary(this.Model.SortItemObjects, this._stringProvider, this._customProperties);
	}
}