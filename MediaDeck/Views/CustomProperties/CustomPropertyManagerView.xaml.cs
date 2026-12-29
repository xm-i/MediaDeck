using System.Collections.Generic;
using System.Collections.Specialized;
using System.Threading.Tasks;
using MediaDeck.ViewModels.CustomProperties;
using MediaDeck.Views.Helpers;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.System;

namespace MediaDeck.Views.CustomProperties;

/// <summary>
/// カスタムプロパティ管理ビュー。
/// </summary>
public sealed partial class CustomPropertyManagerView {
	private readonly CompositeDisposable _vmSubscriptions = new();
	private readonly CompositeDisposable _reorderDisposables = new();
	private bool _isSyncingSelection;
	private bool _isDialogOpen;

	/// <summary>
	/// <see cref="CustomPropertyManagerView"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public CustomPropertyManagerView() {
		this.InitializeComponent();
		this.Loaded += this.CustomPropertyManagerView_Loaded;
		this.Unloaded += this.CustomPropertyManagerView_Unloaded;
	}

	/// <inheritdoc />
	protected override void OnViewModelChanged(CustomPropertyManagerViewModel? oldViewModel, CustomPropertyManagerViewModel? newViewModel) {
		base.OnViewModelChanged(oldViewModel, newViewModel);
		this._vmSubscriptions.Clear();
		if (this.IsLoaded) {
			this.SubscribeViewModel(newViewModel);
		}
	}

	private void CustomPropertyManagerView_Loaded(object sender, RoutedEventArgs e) {
		this._reorderDisposables.Clear();
		new ListViewReorderHelper<CustomPropertyEditorViewModel>(
			this.ItemListView,
			this.ItemInsertIndicator,
			this.ItemInsertIndicatorTransform,
			() => this.ViewModel?.Items as IList<CustomPropertyEditorViewModel>,
			(oldIndex, newIndex) => this.ViewModel?.MoveItem(oldIndex, newIndex)).AddTo(this._reorderDisposables);
		new ListViewReorderHelper<CustomPropertyChoiceEditorViewModel>(
			this.ChoiceListView,
			this.ChoiceInsertIndicator,
			this.ChoiceInsertIndicatorTransform,
			() => this.ViewModel?.CurrentItem.Value?.Choices as IList<CustomPropertyChoiceEditorViewModel>,
			(oldIndex, newIndex) => this.ViewModel?.CurrentItem.Value?.MoveChoice(oldIndex, newIndex)).AddTo(this._reorderDisposables);

		this.SubscribeViewModel(this.ViewModel);
	}

	private void CustomPropertyManagerView_Unloaded(object sender, RoutedEventArgs e) {
		this._vmSubscriptions.Clear();
		this._reorderDisposables.Clear();
	}

	/// <summary>
	/// 一覧の選択を ViewModel と合わせ続けます。
	/// </summary>
	/// <param name="vm">表示する ViewModel</param>
	private void SubscribeViewModel(CustomPropertyManagerViewModel? vm) {
		this._vmSubscriptions.Clear();
		if (vm is null) {
			return;
		}

		vm.BeforeItemsChanged += this.OnBeforeItemsChanged;
		vm.Items.CollectionChanged += this.OnItemsCollectionChanged;
		Disposable.Create(() => {
			vm.BeforeItemsChanged -= this.OnBeforeItemsChanged;
			vm.Items.CollectionChanged -= this.OnItemsCollectionChanged;
		}).AddTo(this._vmSubscriptions);

		vm.CurrentItem.Subscribe(_ => this.SyncSelectionFromViewModel()).AddTo(this._vmSubscriptions);
		vm.Added.Prepend(R3.Unit.Default).Subscribe(_ => this.DispatcherQueue?.TryEnqueue(this.SelectName)).AddTo(this._vmSubscriptions);
	}

	/// <summary>
	/// 一覧を変えている間に ListView が選択を外しても、ViewModel の選択へ書き戻さないようにします。
	/// </summary>
	private void OnBeforeItemsChanged() {
		this._isSyncingSelection = true;
	}

	private void OnItemsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
		try {
			this.SyncSelectionFromViewModel();
		} finally {
			this._isSyncingSelection = false;
		}
		this.DispatcherQueue?.TryEnqueue(this.SyncSelectionFromViewModel);
	}

	/// <summary>
	/// 一覧の選択を、ViewModel の選択に合わせます。
	/// </summary>
	private void SyncSelectionFromViewModel() {
		if (this.ViewModel is not { } vm) {
			return;
		}
		var target = vm.CurrentItem.Value;
		if ((target is not null && !vm.Items.Contains(target)) || ReferenceEquals(this.ItemListView.SelectedItem, target)) {
			return;
		}
		this._isSyncingSelection = true;
		try {
			this.ItemListView.SelectedItem = target;
		} finally {
			this._isSyncingSelection = false;
		}
	}

	private void ItemListView_SelectionChanged(object sender, SelectionChangedEventArgs e) {
		if (this._isSyncingSelection || this.ViewModel is not { } vm) {
			return;
		}
		if (e.AddedItems.FirstOrDefault() is CustomPropertyEditorViewModel selected) {
			vm.CurrentItem.Value = selected;
		} else if (this.ItemListView.SelectedItem is null) {
			vm.CurrentItem.Value = null;
		}
	}

	/// <summary>
	/// 追加したプロパティにすぐ名前を付けられるよう、名前の入力欄を選択します。
	/// </summary>
	private void SelectName() {
		if (this.ViewModel is not { SelectsName: true } vm) {
			return;
		}
		vm.SelectsName = false;
		this.NameTextBox.Focus(FocusState.Programmatic);
		this.NameTextBox.SelectAll();
	}

	/// <summary>
	/// 追加した選択肢にすぐ名前を付けられるよう、名前の入力欄を選択します。
	/// </summary>
	/// <param name="sender">表示された入力欄</param>
	/// <param name="e">イベント引数</param>
	private void ChoiceTextBox_Loaded(object sender, RoutedEventArgs e) {
		if (sender is TextBox { Tag: CustomPropertyChoiceEditorViewModel { IsNew: true } choice } textBox) {
			choice.IsNew = false;
			textBox.Focus(FocusState.Programmatic);
			textBox.SelectAll();
		}
	}

	/// <summary>
	/// Enter を押したときに、入力欄を離れなくても範囲を保存します。
	/// </summary>
	/// <param name="sender">キーが押された入力欄</param>
	/// <param name="e">イベント引数</param>
	private void LimitTextBox_KeyDown(object sender, KeyRoutedEventArgs e) {
		if (e.Key != VirtualKey.Enter || sender is not TextBox textBox || this.ViewModel?.CurrentItem.Value is not { } item) {
			return;
		}
		e.Handled = true;
		(ReferenceEquals(textBox, this.MinTextBox) ? item.MinText : item.MaxText).Value = textBox.Text;
	}

	private async void DeletePropertyButton_Click(object sender, RoutedEventArgs e) {
		if (this.ViewModel is not { CurrentItem.Value: { } item } vm) {
			return;
		}
		await this.ConfirmAndRunAsync(
			"CustomPropertyManager_DeletePropertyConfirmation_Title",
			item.DisplayName.Value,
			item.CreateDeleteMessageAsync,
			() => vm.DeleteAsync(item),
			"カスタムプロパティの削除");
	}

	private async void DeleteChoiceButton_Click(object sender, RoutedEventArgs e) {
		if (sender is not FrameworkElement { Tag: CustomPropertyChoiceEditorViewModel choice } || this.ViewModel?.CurrentItem.Value is not { } item) {
			return;
		}
		await this.ConfirmAndRunAsync(
			"CustomPropertyManager_DeleteChoiceConfirmation_Title",
			item.GetSavedChoiceName(choice),
			() => item.CreateDeleteChoiceMessageAsync(choice),
			() => item.DeleteChoiceAsync(choice),
			"カスタムプロパティの選択肢の削除");
	}

	/// <summary>
	/// 確認ダイアログを表示し、実行が選ばれたときだけ削除します。
	/// </summary>
	/// <param name="titleKey">タイトルのリソースキー</param>
	/// <param name="name">タイトルに入れる、削除するものの名前</param>
	/// <param name="createMessageAsync">本文を作る関数</param>
	/// <param name="deleteAsync">削除する処理</param>
	/// <param name="operationName">失敗したときに記録する操作の名前</param>
	/// <returns>確認と削除が終わると完了するタスク</returns>
	private async Task ConfirmAndRunAsync(string titleKey, string name, Func<Task<string>> createMessageAsync, Func<Task> deleteAsync, string operationName) {
		if (this._isDialogOpen) {
			return;
		}
		this._isDialogOpen = true;
		await UiActionHelper.RunSafelyAsync(async () => {
			var message = await createMessageAsync();
			if (await ConfirmationDialogHelper.ConfirmAsync(this.XamlRoot, titleKey, [name], _ => message, "DialogButton_Delete")) {
				await deleteAsync();
			}
		}, operationName);
		this._isDialogOpen = false;
	}
}

/// <summary>
/// <see cref="CustomPropertyManagerView"/> の基底クラス。
/// </summary>
public class CustomPropertyManagerViewUserControl : UserControlBase<CustomPropertyManagerViewModel>;