using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Primitives;
using MediaDeck.ViewModels.Panes.ViewerPanes;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// 詳細ペインの、カスタムプロパティの欄の ViewModel。値の入っているプロパティと、いつも入力欄を表示する設定のプロパティだけを並べ、ほかのプロパティは追加してから入力します。
/// 選択中のファイルの種類で使えないプロパティは、値が入っている場合だけ並べ、追加の候補には出しません。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class CustomPropertiesDetailViewModel : ViewModelBase {
	private readonly CustomPropertiesDetailModel _model;
	private readonly CustomPropertiesManager _manager;
	private readonly CustomPropertyValueEditor _editor;
	private readonly ISearchConditionNotificationDispatcher _searchConditionNotificationDispatcher;
	private readonly IClipboardService _clipboardService;
	private readonly IStringProvider _stringProvider;
	private readonly ObservableList<CustomPropertyDetailItemViewModel> _items = [];
	private readonly ObservableList<CustomPropertyDetailItemViewModel> _displayItems = [];
	private readonly SerialDisposable _itemValidationDisposable = new();

	/// <summary>
	/// 選択を変えるまでの間だけ、値が入っていなくても入力欄を表示する、カスタムプロパティの ID。選択が変わると空に戻す
	/// </summary>
	private readonly HashSet<int> _keptIds = [];

	/// <summary>
	/// 表示するように求められた、選択中のファイルの ID
	/// </summary>
	private long[] _requestedIds = [];

	/// <summary>
	/// 値を表示しているファイルの ID。読み込みが終わるまでは <see cref="_requestedIds"/> と違うことがある
	/// </summary>
	private IReadOnlyList<long> _shownIds = [];

	/// <summary>
	/// 「プロパティを追加」で追加している途中のカスタムプロパティの ID
	/// </summary>
	private int? _addingId;

	/// <summary>
	/// <see cref="CustomPropertiesDetailViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">選択中のファイルの値を読み込むモデル</param>
	/// <param name="manager">カスタムプロパティの設定の管理</param>
	/// <param name="editor">値を読み書きするクラス</param>
	/// <param name="searchConditionNotificationDispatcher">検索条件通知ディスパッチャー</param>
	/// <param name="clipboardService">クリップボードサービス</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="searchConditionManagerViewModel">このタブの検索条件の ViewModel</param>
	public CustomPropertiesDetailViewModel(
		CustomPropertiesDetailModel model,
		CustomPropertiesManager manager,
		CustomPropertyValueEditor editor,
		ISearchConditionNotificationDispatcher searchConditionNotificationDispatcher,
		IClipboardService clipboardService,
		IStringProvider stringProvider,
		SearchConditionManagerViewModel? searchConditionManagerViewModel = null) {
		this._model = model.AddTo(this.CompositeDisposable);
		this.SearchConditionManagerViewModel = searchConditionManagerViewModel;
		this._manager = manager;
		this._editor = editor;
		this._searchConditionNotificationDispatcher = searchConditionNotificationDispatcher;
		this._clipboardService = clipboardService;
		this._stringProvider = stringProvider;
		this.IsVisible = manager.Definitions.Select(x => x.Count > 0).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.Candidates = new BindableReactiveProperty<IReadOnlyList<CustomPropertyCandidate>>([]).AddTo(this.CompositeDisposable);
		this.HasCandidates = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.HasItems = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.HasDisplayItems = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.HasInputError = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.HasInvalidInput = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this._itemValidationDisposable.AddTo(this.CompositeDisposable);
		this.Items = this._items.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		this.DisplayItems = this._displayItems.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		Disposable.Create(this.DisposeItems).AddTo(this.CompositeDisposable);
		model.Detail.Subscribe(this.ShowDetail).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// このタブの検索条件の ViewModel を取得します（今の条件に足すときの、追加先の行の選択に使う）。
	/// </summary>
	public SearchConditionManagerViewModel? SearchConditionManagerViewModel {
		get;
	}

	/// <summary>
	/// 欄を表示するかどうかを取得します。カスタムプロパティを 1 つも作っていない間は表示しません。
	/// </summary>
	public BindableReactiveProperty<bool> IsVisible {
		get;
	}

	/// <summary>
	/// 編集用に表示しているカスタムプロパティを取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<CustomPropertyDetailItemViewModel> Items {
		get;
	}

	/// <summary>
	/// <see cref="Items"/> が 1 件以上あるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasItems {
		get;
	}

	/// <summary>
	/// 読み取り専用表示用に、値が入っているカスタムプロパティだけを取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<CustomPropertyDetailItemViewModel> DisplayItems {
		get;
	}

	/// <summary>
	/// <see cref="DisplayItems"/> が 1 件以上あるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasDisplayItems {
		get;
	}

	/// <summary>
	/// 「プロパティを追加」で選べるカスタムプロパティを取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<CustomPropertyCandidate>> Candidates {
		get;
	}

	/// <summary>
	/// <see cref="Candidates"/> が 1 件以上あるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasCandidates {
		get;
	}

	/// <summary>
	/// いずれかの項目に、確定時に保存できなかった未保存の入力エラーがあるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasInputError {
		get;
	}

	/// <summary>
	/// いずれかの項目に、入力中を含めて保存できない数値入力（または未解消の入力エラー）があるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasInvalidInput {
		get;
	}

	/// <summary>
	/// 「新しいプロパティを作る...」の表示文字列を取得します。
	/// </summary>
	public string CreateNewPropertyText {
		get {
			return this._stringProvider.GetString("Details_CustomProperty_CreateNew");
		}
	}

	/// <summary>
	/// 選択中のファイルを変えます。保存していない入力があれば、表示を切り替える前に元のファイルへ保存します。
	/// </summary>
	/// <param name="files">選択中のファイル</param>
	public void SetTargetFiles(IReadOnlyList<IMediaItemModel> files) {
		ArgumentNullException.ThrowIfNull(files);
		long[] ids = [.. files.Select(x => x.Id)];
		// 再検索などで同じファイルが選び直された場合は、入力中の内容を残して編集を続ける
		if (!ids.SequenceEqual(this._requestedIds)) {
			this.CommitEdits();
		}
		this._requestedIds = ids;
		this._model.Refresh(files);
	}

	/// <summary>
	/// カスタムプロパティの入力欄を追加し、入力欄にフォーカスを移します。値は、入力するまで保存しません。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	public void AddProperty(int customPropertyId) {
		this._keptIds.Add(customPropertyId);
		this._addingId = customPropertyId;
		try {
			this.ShowDetail(this._model.Detail.CurrentValue);
		} finally {
			this._addingId = null;
		}
	}

	/// <summary>
	/// 保存していない入力があれば、表示しているファイルに保存します。
	/// </summary>
	public void CommitEdits() {
		foreach (var item in this._items.ToArray()) {
			item.Commit();
		}
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing && this.DisposeState == DisposeState.NotDisposed) {
			this.CommitEdits();
		}
		base.Dispose(disposing);
	}

	/// <summary>
	/// 読み込んだ値を表示します。
	/// </summary>
	/// <param name="detail">選択中のファイルの値</param>
	private void ShowDetail(CustomPropertiesDetail detail) {
		if (!detail.MediaItemIds.SequenceEqual(this._shownIds)) {
			this._shownIds = detail.MediaItemIds;
			this._keptIds.Clear();
		}
		var shownProperties = detail.Properties
			.Where(x => x.HasValue || x.AlwaysShowsInput || (x.IsAvailable && this._keptIds.Contains(x.Definition.Id)))
			.ToArray();
		var removedItems = this._items.SyncWith(
			shownProperties,
			(vm, x) => vm.Id == x.Definition.Id && vm.ValueType == x.Definition.ValueType && vm.IsArray == x.Definition.IsArray && vm.CanInput == x.IsAvailable,
			x => new CustomPropertyDetailItemViewModel(
				x,
				detail.MediaItemIds,
				this._editor,
				this._stringProvider,
				this.SetKeepsVisible,
				(value, addTo) => this.SearchByValue(x.Definition.Id, value, addTo),
				value => this.CreateSearchCondition(x.Definition.Id, value),
				this.CopyValue) {
				IsNew = x.Definition.Id == this._addingId,
			},
			(vm, x) => vm.Update(x, detail.MediaItemIds));
		foreach (var item in removedItems) {
			item.Dispose();
		}
		this.SubscribeItemValidation();
		var valuedItems = this._items.Where(x => x.HasValue.Value).ToArray();
		this._displayItems.SyncWith(
			valuedItems,
			(current, target) => ReferenceEquals(current, target),
			x => x,
			(_, _) => { });
		this.HasDisplayItems.Value = valuedItems.Length > 0;
		this.HasItems.Value = this._items.Count > 0;
		this.Candidates.Value = [
			.. detail.Properties
				.Except(shownProperties)
				.Where(x => x.IsAvailable)
				.Select(x => new CustomPropertyCandidate(
					x.Definition.Id,
					x.Definition.Name,
					CustomPropertyTypeDisplay.GetSummary(x.Definition, this._stringProvider),
					CustomPropertyTypeDisplay.GetIconGlyph(x.Definition.ValueType))),
		];
		this.HasCandidates.Value = this.Candidates.Value.Count > 0;
	}

	/// <summary>
	/// 指定した内訳行の値で検索します。
	/// </summary>
	/// <param name="item">対象の内訳行。</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外して検索する。</param>
	public void SearchByBreakdownItem(FilePropertyBreakdownItem item, SearchConditionRowTarget? addTo = null) {
		ArgumentNullException.ThrowIfNull(item);
		if (item.CreateSearchConditions?.Invoke() is not { Count: > 0 } nextConditions) {
			return;
		}
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(conditions =>
			SearchConditionRows.ApplyValue(conditions, addTo, () => [.. nextConditions.Select(x => x.Copy())]));
	}

	/// <summary>
	/// 指定したカスタムプロパティの値と一致するファイルを検索します。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="value">検索する値</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外して検索する</param>
	private void SearchByValue(int customPropertyId, CustomPropertyValue value, SearchConditionRowTarget? addTo) {
		if (this.CreateSearchCondition(customPropertyId, value) is not { } condition) {
			return;
		}
		this._searchConditionNotificationDispatcher.UpdateRequest.OnNext(conditions =>
			SearchConditionRows.ApplyValue(conditions, addTo, () => [condition.Copy()]));
	}

	/// <summary>
	/// 指定したカスタムプロパティの値に対する一致検索条件を作ります。削除済みなどで利用できない場合は <see langword="null"/> を返します。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="value">検索する値</param>
	/// <returns>利用可能な検索条件。利用できない場合は <see langword="null"/>。</returns>
	private CustomPropertySearchCondition? CreateSearchCondition(int customPropertyId, CustomPropertyValue value) {
		var condition = new CustomPropertySearchCondition(this._manager) {
			CustomPropertyId = customPropertyId,
			Operator = CustomPropertySearchOperator.Equal,
			Value = CustomPropertySearch.Serialize(value),
			IsConfigured = true,
		};
		return condition.IsAvailable() ? condition : null;
	}

	/// <summary>
	/// 指定した値をクリップボードにコピーします。
	/// </summary>
	/// <param name="text">コピーする文字</param>
	private void CopyValue(string text) {
		if (!string.IsNullOrEmpty(text)) {
			this._clipboardService.SetText(text);
		}
	}

	/// <summary>
	/// 値がなくなっても入力欄を残すかどうかを設定します。次に値を読み込んだときに反映します。
	/// </summary>
	/// <param name="customPropertyId">カスタムプロパティID</param>
	/// <param name="keepsVisible">入力欄を残すかどうか</param>
	private void SetKeepsVisible(int customPropertyId, bool keepsVisible) {
		if (keepsVisible) {
			this._keptIds.Add(customPropertyId);
		} else {
			this._keptIds.Remove(customPropertyId);
		}
	}

	/// <summary>
	/// 全編集項目の入力エラー・不正入力状態を購読して集約プロパティを更新します。
	/// </summary>
	private void SubscribeItemValidation() {
		var disposables = new CompositeDisposable();
		foreach (var item in this._items) {
			item.HasInputError.Subscribe(_ => this.UpdateValidationStates()).AddTo(disposables);
			item.HasInvalidInput.Subscribe(_ => this.UpdateValidationStates()).AddTo(disposables);
		}
		this._itemValidationDisposable.Disposable = disposables;
		this.UpdateValidationStates();
	}

	/// <summary>
	/// 現在の全編集項目から入力エラー・不正入力状態を集約します。
	/// </summary>
	private void UpdateValidationStates() {
		this.HasInputError.Value = this._items.Any(x => x.HasInputError.Value);
		this.HasInvalidInput.Value = this._items.Any(x => x.HasInvalidInput.Value);
	}

	/// <summary>
	/// 入力欄の ViewModel を破棄します。
	/// </summary>
	private void DisposeItems() {
		this._itemValidationDisposable.Disposable = null;
		// _displayItems は _items と同じインスタンスを保持しているため、先に空にして二重破棄を避ける
		this._displayItems.Clear();
		foreach (var item in this._items) {
			item.Dispose();
		}
	}
}