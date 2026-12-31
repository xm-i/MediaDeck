using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// 詳細ペインの、カスタムプロパティの欄の ViewModel。値の入っているプロパティと、いつも入力欄を表示する設定のプロパティだけを並べ、ほかのプロパティは追加してから入力します。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class CustomPropertiesDetailViewModel : ViewModelBase {
	private readonly CustomPropertiesDetailModel _model;
	private readonly CustomPropertyValueEditor _editor;
	private readonly IStringProvider _stringProvider;
	private readonly ObservableList<CustomPropertyDetailItemViewModel> _items = [];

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
	/// <param name="stringProvider">文字列プロバイダー</param>
	public CustomPropertiesDetailViewModel(
		CustomPropertiesDetailModel model,
		CustomPropertiesManager manager,
		CustomPropertyValueEditor editor,
		IStringProvider stringProvider) {
		this._model = model.AddTo(this.CompositeDisposable);
		this._editor = editor;
		this._stringProvider = stringProvider;
		this.IsVisible = manager.Definitions.Select(x => x.Count > 0).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.Candidates = new BindableReactiveProperty<IReadOnlyList<CustomPropertyCandidate>>([]).AddTo(this.CompositeDisposable);
		this.Items = this._items.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		Disposable.Create(this.DisposeItems).AddTo(this.CompositeDisposable);
		model.Detail.Subscribe(this.ShowDetail).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 欄を表示するかどうかを取得します。カスタムプロパティを 1 つも作っていない間は表示しません。
	/// </summary>
	public BindableReactiveProperty<bool> IsVisible {
		get;
	}

	/// <summary>
	/// 表示しているカスタムプロパティを取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<CustomPropertyDetailItemViewModel> Items {
		get;
	}

	/// <summary>
	/// 「プロパティを追加」で選べるカスタムプロパティを取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<CustomPropertyCandidate>> Candidates {
		get;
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
		var shownProperties = detail.Properties.Where(x => x.HasValue || x.AlwaysShowsInput || this._keptIds.Contains(x.Definition.Id)).ToArray();
		var removedItems = this._items.SyncWith(
			shownProperties,
			(vm, x) => vm.Id == x.Definition.Id && vm.ValueType == x.Definition.ValueType && vm.IsArray == x.Definition.IsArray,
			x => new CustomPropertyDetailItemViewModel(x, detail.MediaItemIds, this._editor, this._stringProvider, this.SetKeepsVisible) {
				IsNew = x.Definition.Id == this._addingId,
			},
			(vm, x) => vm.Update(x, detail.MediaItemIds));
		foreach (var item in removedItems) {
			item.Dispose();
		}
		this.Candidates.Value = [
			.. detail.Properties
				.Except(shownProperties)
				.Select(x => new CustomPropertyCandidate(
					x.Definition.Id,
					x.Definition.Name,
					CustomPropertyTypeDisplay.GetSummary(x.Definition, this._stringProvider),
					CustomPropertyTypeDisplay.GetIconGlyph(x.Definition.ValueType))),
		];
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
	/// 入力欄の ViewModel を破棄します。
	/// </summary>
	private void DisposeItems() {
		foreach (var item in this._items) {
			item.Dispose();
		}
	}
}