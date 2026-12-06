using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.Files.Group;

namespace MediaDeck.ViewModels.Group;

/// <summary>
/// グループ化管理画面の ViewModel クラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class GroupManagerViewModel : ViewModelBase {
	private readonly GroupManager _groupManager;
	private readonly ISynchronizedView<GroupKey, GroupItemOrderViewModel> _groupItemsView;

	/// <summary>
	/// <see cref="GroupManagerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="groupManager">グループマネージャー。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	public GroupManagerViewModel(GroupManager groupManager, IStringProvider stringProvider) {
		this._groupManager = groupManager;

		this.ResetOrderCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ApplyCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.SaveCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);

		this._groupItemsView = this._groupManager.GroupKeyOrder
			.CreateViewWithDisposal(key => new GroupItemOrderViewModel(key, stringProvider, this.MoveItemUp, this.MoveItemDown))
			.AddTo(this.CompositeDisposable);

		this.GroupItems = this._groupItemsView
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);

		this._groupManager.GroupKeyOrder.ObserveChanged()
			.Subscribe(_ => {
				this.UpdateItemPositions();
			})
			.AddTo(this.CompositeDisposable);

		this.ResetOrderCommand.Subscribe(_ => {
			this.ResetOrder();
		}).AddTo(this.CompositeDisposable);

		this.ApplyCommand.Subscribe(_ => {
			this.Save();
		}).AddTo(this.CompositeDisposable);

		this.SaveCommand.Subscribe(_ => {
			this.Save();
			this.Close();
		}).AddTo(this.CompositeDisposable);

		this.UpdateItemPositions();
	}

	/// <summary>
	/// グループ化項目一覧を取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<GroupItemOrderViewModel> GroupItems {
		get;
	}

	/// <summary>
	/// 表示順を既定の順序へ戻すコマンドを取得します。
	/// </summary>
	public ReactiveCommand ResetOrderCommand {
		get;
	}

	/// <summary>
	/// 変更を保存して適用するコマンドを取得します。
	/// </summary>
	public ReactiveCommand ApplyCommand {
		get;
	}

	/// <summary>
	/// 変更を保存して画面を閉じるコマンドを取得します。
	/// </summary>
	public ReactiveCommand SaveCommand {
		get;
	}

	/// <summary>
	/// 指定した位置のグループ化項目を新しい位置へ移動します。
	/// </summary>
	/// <param name="oldIndex">移動元のインデックス。</param>
	/// <param name="newIndex">移動先のインデックス。</param>
	public void MoveItem(int oldIndex, int newIndex) {
		this._groupManager.MoveGroupKey(oldIndex, newIndex);
	}

	/// <summary>
	/// 指定したグループ化項目を1つ上へ移動します。
	/// </summary>
	/// <param name="item">移動対象の項目 ViewModel。</param>
	public void MoveItemUp(GroupItemOrderViewModel item) {
		var index = this._groupManager.GroupKeyOrder.IndexOf(item.Key);
		if (index > 0) {
			this.MoveItem(index, index - 1);
		}
	}

	/// <summary>
	/// 指定したグループ化項目を1つ下へ移動します。
	/// </summary>
	/// <param name="item">移動対象の項目 ViewModel。</param>
	public void MoveItemDown(GroupItemOrderViewModel item) {
		var index = this._groupManager.GroupKeyOrder.IndexOf(item.Key);
		if (index >= 0 && index < this._groupManager.GroupKeyOrder.Count - 1) {
			this.MoveItem(index, index + 1);
		}
	}

	/// <summary>
	/// グループ化項目の表示順を既定の順序へ戻します。
	/// </summary>
	public void ResetOrder() {
		this._groupManager.ResetOrder();
	}

	/// <summary>
	/// 変更を永続化します。
	/// </summary>
	public void Save() {
		this._groupManager.Save();
	}

	private void UpdateItemPositions() {
		var totalCount = this._groupManager.GroupKeyOrder.Count;
		var fallbackIndex = 0;
		foreach (var vm in this._groupItemsView) {
			var actualIndex = this._groupManager.GroupKeyOrder.IndexOf(vm.Key);
			vm.UpdatePosition(actualIndex >= 0 ? actualIndex : fallbackIndex, totalCount);
			fallbackIndex++;
		}
	}
}