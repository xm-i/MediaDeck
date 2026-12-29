using MediaDeck.Common.Base;
using MediaDeck.Composition.Constants;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.ViewModels.Preferences.Config.DisplayItems;

/// <summary>
/// 項目を表示する場所 1 つ分の、表示する項目と並び順の設定の ViewModel。
/// 変更は、操作するたびに設定へ反映します。
/// </summary>
public abstract class DisplayItemPlaceViewModel : ViewModelBase {
	private readonly IReadOnlyList<string> _builtInItems;
	private readonly bool _allowsCustomProperties;
	private readonly ObservableList<DisplayItemRowViewModel> _items = [];
	private readonly ObservableList<AvailableDisplayItemViewModel> _availableItems = [];

	/// <summary>
	/// 行の内容をまとめて書き換えている間かどうか。1 つの操作で何度も設定に反映しないために使う
	/// </summary>
	private bool _isUpdating;

	/// <summary>
	/// <see cref="DisplayItemPlaceViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="name">場所の名前</param>
	/// <param name="hint">並べ方の説明</param>
	/// <param name="note">項目を選んでも変わらない表示などの補足</param>
	/// <param name="builtInItems">この場所に表示できる、作り付けの項目の ID</param>
	/// <param name="allowsCustomProperties">カスタムプロパティも 1 つずつ表示できる場所かどうか</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="customProperties">カスタムプロパティの設定</param>
	protected DisplayItemPlaceViewModel(
		string name,
		string hint,
		string note,
		IReadOnlyList<string> builtInItems,
		bool allowsCustomProperties,
		IStringProvider stringProvider,
		CustomPropertiesManager customProperties) {
		this._builtInItems = builtInItems;
		this._allowsCustomProperties = allowsCustomProperties;
		this.StringProvider = stringProvider;
		this.CustomProperties = customProperties;
		this.Name = name;
		this.Hint = hint;
		this.Note = note;
		this.Items = this._items.ToNotifyCollectionChanged().AddTo(this.CompositeDisposable);
		this.AvailableItems = this._availableItems.ToNotifyCollectionChanged().AddTo(this.CompositeDisposable);
		this.IsEmpty = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.CanReset = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.ResetCommand = this.CanReset.ToReactiveCommand(false).AddTo(this.CompositeDisposable);
		this.ResetCommand.Subscribe(_ => this.Reset()).AddTo(this.CompositeDisposable);
		Disposable.Create(this.DisposeRows).AddTo(this.CompositeDisposable);

		// 設定画面を開いたままカスタムプロパティを変えたときに、選べる項目と名前を合わせる
		customProperties.Definitions
			.Skip(1)
			.Subscribe(_ => this.Load())
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 場所の名前を取得します。
	/// </summary>
	public string Name {
		get;
	}

	/// <summary>
	/// 並べ方の説明を取得します。
	/// </summary>
	public string Hint {
		get;
	}

	/// <summary>
	/// 項目を選んでも変わらない表示などの補足を取得します。
	/// </summary>
	public string Note {
		get;
	}

	/// <summary>
	/// 表示する項目（上から表示する順）を取得します。
	/// </summary>
	public NotifyCollectionChangedSynchronizedViewList<DisplayItemRowViewModel> Items {
		get;
	}

	/// <summary>
	/// 追加できる項目を取得します。
	/// </summary>
	public NotifyCollectionChangedSynchronizedViewList<AvailableDisplayItemViewModel> AvailableItems {
		get;
	}

	/// <summary>
	/// 表示する項目が 1 つもないかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmpty {
		get;
	}

	/// <summary>
	/// 初期状態に戻せるかどうか（一度でも変えたかどうか）を取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanReset {
		get;
	}

	/// <summary>
	/// 初期状態に戻すコマンドを取得します。
	/// </summary>
	public ReactiveCommand ResetCommand {
		get;
	}

	/// <summary>
	/// 文字列プロバイダーを取得します。
	/// </summary>
	protected IStringProvider StringProvider {
		get;
	}

	/// <summary>
	/// カスタムプロパティの設定を取得します。
	/// </summary>
	protected CustomPropertiesManager CustomProperties {
		get;
	}

	/// <summary>
	/// 項目を並べ替えます。位置が決まっている項目は動かさず、ほかの項目もその手前までしか動かしません。
	/// </summary>
	/// <param name="oldIndex">移動する項目の位置</param>
	/// <param name="newIndex">移動先の位置</param>
	public void MoveItem(int oldIndex, int newIndex) {
		var movableCount = this._items.Count(x => !x.IsPinned);
		newIndex = Math.Min(newIndex, movableCount - 1);
		if (oldIndex < 0 || oldIndex >= movableCount || newIndex < 0 || newIndex == oldIndex) {
			return;
		}
		this.Update(() => this.MoveCore(this._items, oldIndex, newIndex));
	}

	/// <summary>
	/// スクリーンリーダーが読み上げる名前を返します。
	/// </summary>
	/// <returns>表示名</returns>
	public override string ToString() {
		return this.Name;
	}

	/// <summary>
	/// 今の設定から、表示する項目の行を作ります。
	/// </summary>
	/// <returns>表示する項目の行（上から表示する順）</returns>
	protected abstract IEnumerable<DisplayItemRowViewModel> CreateRows();

	/// <summary>
	/// 追加する項目の行を作ります。
	/// </summary>
	/// <param name="itemId">追加する項目の ID</param>
	/// <returns>追加する項目の行</returns>
	protected abstract DisplayItemRowViewModel CreateAddedRow(string itemId);

	/// <summary>
	/// 今の行の内容を設定に反映します。
	/// </summary>
	/// <param name="rows">表示する項目の行（上から表示する順）</param>
	protected abstract void Save(IReadOnlyList<DisplayItemRowViewModel> rows);

	/// <summary>
	/// 設定を、一度も変えていない初期状態に戻します。
	/// </summary>
	protected abstract void ClearSettings();

	/// <summary>
	/// 設定を一度でも変えたかどうかを取得します。
	/// </summary>
	protected abstract bool IsCustomized {
		get;
	}

	/// <summary>
	/// 行を移動します。
	/// </summary>
	/// <param name="rows">表示する項目の行</param>
	/// <param name="oldIndex">移動する行の位置</param>
	/// <param name="newIndex">移動先の位置</param>
	protected virtual void MoveCore(ObservableList<DisplayItemRowViewModel> rows, int oldIndex, int newIndex) {
		rows.Move(oldIndex, newIndex);
	}

	/// <summary>
	/// 行を外します。
	/// </summary>
	/// <param name="rows">表示する項目の行</param>
	/// <param name="index">外す行の位置</param>
	protected virtual void RemoveCore(ObservableList<DisplayItemRowViewModel> rows, int index) {
		rows.RemoveAt(index);
	}

	/// <summary>
	/// 行の並びが変わったあとに、行の位置によって決まる内容を更新します。
	/// </summary>
	/// <param name="rows">表示する項目の行</param>
	protected virtual void OnRowsUpdated(IReadOnlyList<DisplayItemRowViewModel> rows) {
	}

	/// <summary>
	/// 今の設定を読み込んで、行を作り直します。派生クラスのコンストラクタの最後で呼び出します。
	/// </summary>
	protected void Load() {
		this._isUpdating = true;
		try {
			this.DisposeRows();
			foreach (var row in this.CreateRows()) {
				this.Attach(row);
				this._items.Add(row);
			}
			var usedItems = this._items.Select(x => x.ItemId).ToHashSet(StringComparer.Ordinal);
			this._availableItems.AddRange(this.GetAllItems().Where(x => !usedItems.Contains(x)).Select(this.CreateAvailableItem));
			this.OnRowsUpdated(this._items);
			this.RefreshRows();
		} finally {
			this._isUpdating = false;
		}
	}

	/// <summary>
	/// 行の内容だけが変わったときに、設定に反映します。
	/// </summary>
	protected void OnRowChanged() {
		if (!this._isUpdating) {
			this.Update(() => { });
		}
	}

	/// <summary>
	/// 行を書き換えて、設定に反映します。
	/// </summary>
	/// <param name="action">行を書き換える処理</param>
	private void Update(Action action) {
		this._isUpdating = true;
		try {
			action();
			this.OnRowsUpdated(this._items);
		} finally {
			this._isUpdating = false;
		}
		this.Save(this._items);
		this.RefreshRows();
	}

	/// <summary>
	/// 項目を、表示する項目のいちばん下（位置が決まっている項目の手前）に追加します。
	/// </summary>
	/// <param name="item">追加する項目</param>
	private void Add(AvailableDisplayItemViewModel item) {
		this.Update(() => {
			this._availableItems.Remove(item);
			var row = this.CreateAddedRow(item.ItemId);
			this.Attach(row);
			this._items.Insert(row.IsPinned ? this._items.Count : this._items.Count(x => !x.IsPinned), row);
		});
		item.Dispose();
	}

	/// <summary>
	/// 項目を表示する項目から外し、追加できる項目の元の位置に戻します。
	/// </summary>
	/// <param name="row">外す項目</param>
	private void Remove(DisplayItemRowViewModel row) {
		var index = this._items.IndexOf(row);
		if (index < 0) {
			return;
		}
		this.Update(() => {
			this.RemoveCore(this._items, index);
			var order = this.GetAllItems().Index().ToDictionary(x => x.Item, x => x.Index, StringComparer.Ordinal);
			// 設定に残っていた、もうないカスタムプロパティは、外すと選べなくなる
			if (order.TryGetValue(row.ItemId, out var rowOrder)) {
				this._availableItems.Insert(
					this._availableItems.Count(x => order[x.ItemId] < rowOrder),
					this.CreateAvailableItem(row.ItemId));
			}
		});
		row.Dispose();
	}

	/// <summary>
	/// 設定を初期状態に戻します。
	/// </summary>
	private void Reset() {
		this.ClearSettings();
		this.Load();
	}

	/// <summary>
	/// 行の操作を受け取れるようにします。
	/// </summary>
	/// <param name="row">行</param>
	private void Attach(DisplayItemRowViewModel row) {
		row.MoveUpCommand
			.Subscribe(_ => this.MoveItem(this._items.IndexOf(row), this._items.IndexOf(row) - 1))
			.AddTo(this.CompositeDisposable);
		row.MoveDownCommand
			.Subscribe(_ => this.MoveItem(this._items.IndexOf(row), this._items.IndexOf(row) + 1))
			.AddTo(this.CompositeDisposable);
		row.RemoveCommand
			.Subscribe(_ => this.Remove(row))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 追加できる項目の行を作ります。
	/// </summary>
	/// <param name="itemId">項目の ID</param>
	/// <returns>追加できる項目の行</returns>
	private AvailableDisplayItemViewModel CreateAvailableItem(string itemId) {
		return new AvailableDisplayItemViewModel(itemId, this.StringProvider, this.CustomProperties, this.Add);
	}

	/// <summary>
	/// この場所に表示できる項目を取得します。カスタムプロパティは、作り付けの項目の下に並べます。
	/// </summary>
	/// <returns>項目の ID</returns>
	private IReadOnlyList<string> GetAllItems() {
		return this._allowsCustomProperties
			? [.. this._builtInItems, .. this.CustomProperties.Definitions.CurrentValue.Select(x => DisplayItemIds.CreateCustomPropertyItemId(x.Id))]
			: this._builtInItems;
	}

	/// <summary>
	/// 行を動かせるかどうかと、一覧が空かどうかの表示を更新します。
	/// </summary>
	private void RefreshRows() {
		var movableCount = this._items.Count(x => !x.IsPinned);
		foreach (var (index, row) in this._items.Index()) {
			row.CanMoveUp.Value = !row.IsPinned && index > 0;
			row.CanMoveDown.Value = !row.IsPinned && index < movableCount - 1;
		}
		this.IsEmpty.Value = this._items.Count == 0;
		this.CanReset.Value = this.IsCustomized;
	}

	/// <summary>
	/// すべての行を一覧から外して破棄します。
	/// </summary>
	private void DisposeRows() {
		var rows = this._items.ToArray();
		var availableItems = this._availableItems.ToArray();
		this._items.Clear();
		this._availableItems.Clear();
		foreach (var row in rows) {
			row.Dispose();
		}
		foreach (var item in availableItems) {
			item.Dispose();
		}
	}
}