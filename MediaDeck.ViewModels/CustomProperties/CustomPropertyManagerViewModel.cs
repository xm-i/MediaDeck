using System.Collections.Specialized;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.NotificationDispatcher;

namespace MediaDeck.ViewModels.CustomProperties;

/// <summary>
/// カスタムプロパティ管理画面の ViewModel クラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class CustomPropertyManagerViewModel : ViewModelBase {
	private readonly CustomPropertiesManager _manager;
	private readonly IStringProvider _stringProvider;
	private readonly IReadOnlyList<CustomPropertyTypeOption> _typeOptions;
	private readonly ObservableList<CustomPropertyEditorViewModel> _items = [];
	private readonly Subject<Func<Task>> _operations;
	private readonly Subject<Unit> _added;

	/// <summary>
	/// <see cref="CustomPropertyManagerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="manager">カスタムプロパティの設定の管理</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	public CustomPropertyManagerViewModel(CustomPropertiesManager manager, IStringProvider stringProvider) {
		this._manager = manager;
		this._stringProvider = stringProvider;
		this._typeOptions = CustomPropertyTypeOption.CreateAll(stringProvider);
		this._added = new Subject<Unit>().AddTo(this.CompositeDisposable);

		this.CurrentItem = new BindableReactiveProperty<CustomPropertyEditorViewModel?>().AddTo(this.CompositeDisposable);
		this.HasCurrentItem = this.CurrentItem.Select(x => x is not null).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.Items = this._items.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		this.Items.CollectionChanged += this.OnItemsCollectionChanged;
		this.ItemCount = this._items.ObserveCountChanged(notifyCurrentCount: true).ToBindableReactiveProperty().AddTo(this.CompositeDisposable);
		this.ShowsEmptyMessage = this.CurrentItem
			.CombineLatest(this.ItemCount, (current, count) => current is null && count == 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this.ShowsSelectMessage = this.CurrentItem
			.CombineLatest(this.ItemCount, (current, count) => current is null && count > 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		Disposable.Create(this.DisposeItems).AddTo(this.CompositeDisposable);

		this._operations = new Subject<Func<Task>>().AddTo(this.CompositeDisposable);
		this._operations
			.SubscribeAwait(async (operation, _) => await operation(), AwaitOperation.Sequential)
			.AddTo(this.CompositeDisposable);

		this.AddCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.AddCommand
			.SubscribeAwait(async (_, _) => await this.AddAsync(), AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);

		manager.Definitions.Subscribe(this.SyncItems).AddTo(this.CompositeDisposable);
		this.CurrentItem.Value = this._items.FirstOrDefault();

		// 選び直したとき、設定を変えたとき、詳細ペインで値を入れたときに件数を数え直す
		this.CurrentItem.ToUnit()
			.Merge(manager.Definitions.Skip(1).ToUnit())
			.Merge(FileNotifications.CustomPropertiesUpdated.ToUnit().ObserveOnCurrentSynchronizationContext())
			.SubscribeAwait(
				async (_, ct) => {
					if (this.CurrentItem.Value is { } item) {
						await item.RefreshUsageAsync(ct);
					}
				},
				AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// プロパティの一覧のコレクション変更通知を View へ先立って伝えるためのイベント。
	/// </summary>
	public event Action? BeforeItemsChanged;

	/// <summary>
	/// カスタムプロパティの一覧を取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<CustomPropertyEditorViewModel> Items {
		get;
	}

	/// <summary>
	/// 設定を表示しているプロパティを取得します。
	/// </summary>
	public BindableReactiveProperty<CustomPropertyEditorViewModel?> CurrentItem {
		get;
	}

	/// <summary>
	/// プロパティを選んでいるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasCurrentItem {
		get;
	}

	/// <summary>
	/// カスタムプロパティの数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> ItemCount {
		get;
	}

	/// <summary>
	/// カスタムプロパティを 1 つも作っていないときの案内を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowsEmptyMessage {
		get;
	}

	/// <summary>
	/// プロパティを選んでいないときの案内を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowsSelectMessage {
		get;
	}

	/// <summary>
	/// カスタムプロパティを追加するコマンドを取得します。
	/// </summary>
	public ReactiveCommand AddCommand {
		get;
	}

	/// <summary>
	/// カスタムプロパティを追加して選んだことの通知を取得します。
	/// </summary>
	public Observable<Unit> Added {
		get {
			return this._added;
		}
	}

	/// <summary>
	/// 追加したばかりのプロパティにすぐ名前を付けられるよう、名前の入力欄を選択するかどうかを取得または設定します。
	/// 画面を表示する前に追加した場合に備えて、入力欄を選択するまで残します。
	/// </summary>
	public bool SelectsName {
		get;
		set;
	}

	/// <summary>
	/// プロパティを並び替えます。
	/// </summary>
	/// <param name="oldIndex">今の位置</param>
	/// <param name="newIndex">新しい位置</param>
	public void MoveItem(int oldIndex, int newIndex) {
		if (oldIndex >= 0 && oldIndex < this._items.Count) {
			var id = this._items[oldIndex].Id;
			this._operations.OnNext(() => this._manager.MoveAsync(id, newIndex));
		}
	}

	/// <summary>
	/// プロパティを削除します。ファイルに入れた値も消えます。
	/// </summary>
	/// <param name="item">削除するプロパティ</param>
	/// <returns>削除が終わると完了するタスク</returns>
	public Task DeleteAsync(CustomPropertyEditorViewModel item) {
		ArgumentNullException.ThrowIfNull(item);
		return this._manager.DeleteAsync(item.Id);
	}

	/// <summary>
	/// まだ保存していない入力があれば保存します。画面を閉じるときに使います。
	/// </summary>
	/// <returns>保存が終わると完了するタスク</returns>
	public async Task CommitAsync() {
		foreach (var item in this._items.ToArray()) {
			await item.CommitAsync();
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			this.Items.CollectionChanged -= this.OnItemsCollectionChanged;
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// 一覧の変更を、View が受け取る前に知らせます。
	/// </summary>
	/// <param name="sender">変更された一覧</param>
	/// <param name="e">イベント引数</param>
	private void OnItemsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
		this.BeforeItemsChanged?.Invoke();
	}

	/// <summary>
	/// カスタムプロパティを、仮の名前で末尾に追加して選びます。
	/// </summary>
	/// <returns>追加が終わると完了するタスク</returns>
	private async Task AddAsync() {
		var name = CustomPropertiesManager.CreateUniqueName(
			this._stringProvider.GetString("CustomPropertyManager_NewPropertyName"),
			this._manager.Definitions.CurrentValue.Select(x => x.Name));
		var added = await this._manager.AddAsync(name, CustomPropertyValueType.Text);
		if (this._items.FirstOrDefault(x => x.Id == added?.Id) is { } item) {
			this.CurrentItem.Value = item;
			this.SelectsName = true;
			this._added.OnNext(Unit.Default);
		}
	}

	/// <summary>
	/// 一覧を、保存されている設定に合わせます。選んでいるプロパティが削除された場合は、隣を選びます。
	/// </summary>
	/// <param name="definitions">保存されている設定</param>
	private void SyncItems(IReadOnlyList<CustomPropertyDefinition> definitions) {
		var current = this.CurrentItem.Value;
		var currentIndex = current is null ? -1 : this._items.IndexOf(current);
		var removedItems = this._items.SyncWith(
			definitions,
			(vm, definition) => vm.Id == definition.Id,
			definition => new CustomPropertyEditorViewModel(definition, this._typeOptions, this._manager, this._stringProvider, this.MoveItemBy),
			(vm, definition) => vm.Update(definition));
		foreach (var (index, item) in this._items.Index()) {
			item.UpdatePosition(index, this._items.Count);
		}
		if (current is not null && removedItems.Contains(current)) {
			this.CurrentItem.Value = this._items.Count == 0 ? null : this._items[Math.Min(currentIndex, this._items.Count - 1)];
		}
		foreach (var item in removedItems) {
			item.Dispose();
		}
	}

	/// <summary>
	/// プロパティを 1 つ動かします。
	/// </summary>
	/// <param name="item">動かすプロパティ</param>
	/// <param name="offset">動かす数（上は -1、下は 1）</param>
	private void MoveItemBy(CustomPropertyEditorViewModel item, int offset) {
		// 続けて押したときに 1 つずつ動くよう、位置は前の移動が終わってから調べる
		this._operations.OnNext(() => this._manager.MoveAsync(item.Id, this._items.IndexOf(item) + offset));
	}

	/// <summary>
	/// 一覧の ViewModel を破棄します。
	/// </summary>
	private void DisposeItems() {
		foreach (var item in this._items) {
			item.Dispose();
		}
	}
}