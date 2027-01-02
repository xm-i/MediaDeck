using System.Collections.Specialized;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Services.PropertyValues;
using MediaDeck.ViewModels.Dialogs;
using MediaDeck.ViewModels.Filters.FilterItemCreators;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Filters;

/// <summary>
/// フィルター管理画面の ViewModel クラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class FilterManagerViewModel : ViewModelBase {
	private readonly FilterManager _filterManager;
	private readonly ISynchronizedView<FilteringConditionEditor, FilteringConditionEditorViewModel> _filteringConditionsView;

	/// <summary>
	/// <see cref="FilterManagerViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="filterManager">フィルターマネージャー。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="tagsManager">タグマネージャー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	/// <param name="valueSuggestions">登録されている値を候補に出すためのプロバイダー。</param>
	/// <param name="loggerFactory">ロガーファクトリー。</param>
	public FilterManagerViewModel(
		FilterManager filterManager,
		IStringProvider stringProvider,
		ITagsManager tagsManager,
		CustomPropertiesManager customProperties,
		IPropertyValueSuggestionProvider valueSuggestions,
		ILoggerFactory loggerFactory) {
		this._filterManager = filterManager;

		this.CurrentCondition = new BindableReactiveProperty<FilteringConditionEditorViewModel?>().AddTo(this.CompositeDisposable);
		this.AddFilteringConditionCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RemoveFilteringConditionCommand = new ReactiveCommand<FilteringConditionEditorViewModel>().AddTo(this.CompositeDisposable);
		this.SelectFilterCreatorCommand = new ReactiveCommand<IFilterCreatorViewModel>().AddTo(this.CompositeDisposable);

		this._filteringConditionsView = filterManager.FilteringConditions
			.CreateViewWithDisposal(x => new FilteringConditionEditorViewModel(x, stringProvider, customProperties, this.MoveConditionUp, this.MoveConditionDown))
			.AddTo(this.CompositeDisposable);

		this.FilteringConditions = this._filteringConditionsView
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);
		this.FilteringConditions.CollectionChanged += this.OnFilteringConditionsCollectionChanged;

		this._filterManager.FilteringConditions.ObserveChanged()
			.Subscribe(_ => {
				this.UpdateConditionPositions();
			})
			.AddTo(this.CompositeDisposable);

		this.ConditionCount = filterManager.FilteringConditions
			.ObserveCountChanged()
			.ToBindableReactiveProperty(filterManager.FilteringConditions.Count)
			.AddTo(this.CompositeDisposable);

		this.IsEmpty = this.ConditionCount
			.Select(c => c == 0)
			.ToBindableReactiveProperty(filterManager.FilteringConditions.Count == 0)
			.AddTo(this.CompositeDisposable);

		this.HasCurrentCondition = this.CurrentCondition
			.Select(x => x is not null)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.ShowEmptyMessage = this.CurrentCondition
			.CombineLatest(this.IsEmpty, (current, isEmpty) => current is null && isEmpty)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.ShowSelectConditionMessage = this.CurrentCondition
			.CombineLatest(this.IsEmpty, (current, isEmpty) => current is null && !isEmpty)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.TagFilterCreator = new TagFilterCreatorViewModel(this.CurrentCondition, stringProvider, tagsManager).AddTo(this.CompositeDisposable);
		this.FilePathFilterCreator = new FilePathFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.MediaTypeFilterCreator = new MediaTypeFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.RateFilterCreator = new RateFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.ResolutionFilterCreator = new ResolutionFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.DurationFilterCreator = new DurationFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.LocationFilterCreator = new LocationFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.FolderGroupFilterCreator = new FolderGroupFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.ExistsFilterCreator = new ExistsFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.FavoriteFilterCreator = new FavoriteFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.DateTimeFilterCreator = new DateTimeFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.FileSizeFilterCreator = new FileSizeFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.ExtensionFilterCreator = new ExtensionFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.UsageCountFilterCreator = new UsageCountFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.CameraFilterCreator = new CameraFilterCreatorViewModel(
			this.CurrentCondition,
			stringProvider,
			valueSuggestions,
			loggerFactory.CreateLogger<CameraFilterCreatorViewModel>()).AddTo(this.CompositeDisposable);
		this.DescriptionFilterCreator = new DescriptionFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);
		this.CustomPropertyFilterCreator = new CustomPropertyFilterCreatorViewModel(
			this.CurrentCondition,
			stringProvider,
			customProperties,
			valueSuggestions,
			loggerFactory.CreateLogger<CustomPropertyComparisonDialogViewModel>()).AddTo(this.CompositeDisposable);
		this.CloudOnlyFilterCreator = new CloudOnlyFilterCreatorViewModel(this.CurrentCondition, stringProvider).AddTo(this.CompositeDisposable);

		// 種類が多いため、近いものを並べる（付けた情報、ファイル、中身、日時と使い方、撮影、その他）
		this.FilterCreatorViewModels = [
			this.TagFilterCreator,
			this.FavoriteFilterCreator,
			this.RateFilterCreator,
			this.DescriptionFilterCreator,
			this.CustomPropertyFilterCreator,
			this.FilePathFilterCreator,
			this.ExtensionFilterCreator,
			this.MediaTypeFilterCreator,
			this.FileSizeFilterCreator,
			this.ResolutionFilterCreator,
			this.DurationFilterCreator,
			this.DateTimeFilterCreator,
			this.UsageCountFilterCreator,
			this.LocationFilterCreator,
			this.CameraFilterCreator,
			this.FolderGroupFilterCreator,
			this.ExistsFilterCreator,
			this.CloudOnlyFilterCreator
		];

		this.SelectedFilterCreatorViewModel = new BindableReactiveProperty<IFilterCreatorViewModel>(this.TagFilterCreator)
			.AddTo(this.CompositeDisposable);
		this.SelectedFilterCreatorKind = new BindableReactiveProperty<FilterCreatorKind>(FilterCreatorKind.Tag)
			.AddTo(this.CompositeDisposable);

		this.AddFilteringConditionCommand.Subscribe(_ => {
			this.Add();
		}).AddTo(this.CompositeDisposable);

		this.RemoveFilteringConditionCommand
			.Where(x => x != null)
			.Subscribe(this.Remove)
			.AddTo(this.CompositeDisposable);

		this.SelectFilterCreatorCommand.Subscribe(this.SelectFilterCreator).AddTo(this.CompositeDisposable);

		this.SelectFilterCreator(this.TagFilterCreator);
		this.UpdateConditionPositions();
		this.CurrentCondition.Value = this.FilteringConditions.FirstOrDefault();
	}

	/// <summary>
	/// フィルター条件一覧のコレクション変更通知を View へ先立って伝えるためのイベント。
	/// </summary>
	public event Action<NotifyCollectionChangedAction>? BeforeFilteringConditionsChanged;

	/// <summary>
	/// カレント条件を取得します。
	/// </summary>
	public BindableReactiveProperty<FilteringConditionEditorViewModel?> CurrentCondition {
		get;
	}

	/// <summary>
	/// フィルタリング条件一覧を取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<FilteringConditionEditorViewModel> FilteringConditions {
		get;
	}

	/// <summary>
	/// 登録されているフィルター条件の件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> ConditionCount {
		get;
	}

	/// <summary>
	/// フィルター条件が0件であるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmpty {
		get;
	}

	/// <summary>
	/// フィルター条件が選択されているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasCurrentCondition {
		get;
	}

	/// <summary>
	/// 条件未選択かつ0件の空状態メッセージを表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowEmptyMessage {
		get;
	}

	/// <summary>
	/// 条件未選択かつ1件以上のときの案内メッセージを表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowSelectConditionMessage {
		get;
	}

	/// <summary>
	/// フィルタリング条件追加コマンドを取得します。
	/// </summary>
	public ReactiveCommand AddFilteringConditionCommand {
		get;
	}

	/// <summary>
	/// フィルタリング条件削除コマンドを取得します。
	/// </summary>
	public ReactiveCommand<FilteringConditionEditorViewModel> RemoveFilteringConditionCommand {
		get;
	}

	/// <summary>
	/// フィルター項目作成カテゴリを選択するコマンドを取得します。
	/// </summary>
	public ReactiveCommand<IFilterCreatorViewModel> SelectFilterCreatorCommand {
		get;
	}

	/// <summary>
	/// フィルター条件作成VMリストを取得します。
	/// </summary>
	public IReadOnlyList<IFilterCreatorViewModel> FilterCreatorViewModels {
		get;
	}

	/// <summary>
	/// 選択中フィルター条件作成VMを取得します。
	/// </summary>
	public BindableReactiveProperty<IFilterCreatorViewModel> SelectedFilterCreatorViewModel {
		get;
	}

	/// <summary>
	/// 選択中フィルター条件作成種別を取得します。
	/// </summary>
	public BindableReactiveProperty<FilterCreatorKind> SelectedFilterCreatorKind {
		get;
	}

	/// <summary>
	/// タグフィルター作成VMを取得します。
	/// </summary>
	public TagFilterCreatorViewModel TagFilterCreator {
		get;
	}

	/// <summary>
	/// ファイルパスフィルター作成VMを取得します。
	/// </summary>
	public FilePathFilterCreatorViewModel FilePathFilterCreator {
		get;
	}

	/// <summary>
	/// メディアタイプフィルター作成VMを取得します。
	/// </summary>
	public MediaTypeFilterCreatorViewModel MediaTypeFilterCreator {
		get;
	}

	/// <summary>
	/// 評価フィルター作成VMを取得します。
	/// </summary>
	public RateFilterCreatorViewModel RateFilterCreator {
		get;
	}

	/// <summary>
	/// 解像度フィルター作成VMを取得します。
	/// </summary>
	public ResolutionFilterCreatorViewModel ResolutionFilterCreator {
		get;
	}

	/// <summary>
	/// 再生時間フィルター作成VMを取得します。
	/// </summary>
	public DurationFilterCreatorViewModel DurationFilterCreator {
		get;
	}

	/// <summary>
	/// 座標フィルター作成VMを取得します。
	/// </summary>
	public LocationFilterCreatorViewModel LocationFilterCreator {
		get;
	}

	/// <summary>
	/// フォルダグループフィルター作成VMを取得します。
	/// </summary>
	public FolderGroupFilterCreatorViewModel FolderGroupFilterCreator {
		get;
	}

	/// <summary>
	/// ファイル存在フィルター作成VMを取得します。
	/// </summary>
	public ExistsFilterCreatorViewModel ExistsFilterCreator {
		get;
	}

	/// <summary>
	/// クラウドのみのファイルのフィルター作成VMを取得します。
	/// </summary>
	public CloudOnlyFilterCreatorViewModel CloudOnlyFilterCreator {
		get;
	}

	/// <summary>
	/// お気に入りフィルター作成VMを取得します。
	/// </summary>
	public FavoriteFilterCreatorViewModel FavoriteFilterCreator {
		get;
	}

	/// <summary>
	/// 日時フィルター作成VMを取得します。
	/// </summary>
	public DateTimeFilterCreatorViewModel DateTimeFilterCreator {
		get;
	}

	/// <summary>
	/// ファイルサイズフィルター作成VMを取得します。
	/// </summary>
	public FileSizeFilterCreatorViewModel FileSizeFilterCreator {
		get;
	}

	/// <summary>
	/// 拡張子フィルター作成VMを取得します。
	/// </summary>
	public ExtensionFilterCreatorViewModel ExtensionFilterCreator {
		get;
	}

	/// <summary>
	/// 使用回数フィルター作成VMを取得します。
	/// </summary>
	public UsageCountFilterCreatorViewModel UsageCountFilterCreator {
		get;
	}

	/// <summary>
	/// 撮影機材フィルター作成VMを取得します。
	/// </summary>
	public CameraFilterCreatorViewModel CameraFilterCreator {
		get;
	}

	/// <summary>
	/// 説明フィルター作成VMを取得します。
	/// </summary>
	public DescriptionFilterCreatorViewModel DescriptionFilterCreator {
		get;
	}

	/// <summary>
	/// カスタムプロパティフィルター作成VMを取得します。
	/// </summary>
	public CustomPropertyFilterCreatorViewModel CustomPropertyFilterCreator {
		get;
	}

	/// <summary>
	/// 指定したフィルター項目作成カテゴリを選択状態にします。
	/// </summary>
	/// <param name="creator">選択するフィルター項目作成VM。</param>
	public void SelectFilterCreator(IFilterCreatorViewModel? creator) {
		if (creator is null) {
			return;
		}
		foreach (var item in this.FilterCreatorViewModels) {
			item.IsSelected.Value = ReferenceEquals(item, creator);
		}
		this.SelectedFilterCreatorViewModel.Value = creator;
		this.SelectedFilterCreatorKind.Value = creator.Kind;
	}

	/// <summary>
	/// 新しいフィルター条件を追加して選択状態にします。
	/// </summary>
	public void Add() {
		this._filterManager.AddCondition();
		this.CurrentCondition.Value = this.FilteringConditions.LastOrDefault();
	}

	/// <summary>
	/// 指定したフィルター条件を削除し、選択中の場合は隣接項目へ選択を移します。
	/// </summary>
	/// <param name="filteringConditionViewModel">削除対象のフィルター条件 ViewModel。</param>
	public void Remove(FilteringConditionEditorViewModel filteringConditionViewModel) {
		var list = (IList<FilteringConditionEditorViewModel>)this.FilteringConditions;
		var index = list.IndexOf(filteringConditionViewModel);
		var wasSelected = ReferenceEquals(this.CurrentCondition.Value, filteringConditionViewModel);
		this._filterManager.RemoveCondition(filteringConditionViewModel.Model);

		if (wasSelected) {
			if (list.Count == 0) {
				this.CurrentCondition.Value = null;
			} else {
				var nextIndex = Math.Clamp(index, 0, list.Count - 1);
				this.CurrentCondition.Value = list[nextIndex];
			}
		}
	}

	/// <summary>
	/// 指定した位置のフィルター条件を新しい位置へ移動します。
	/// </summary>
	/// <param name="oldIndex">移動元のインデックス。</param>
	/// <param name="newIndex">移動先のインデックス。</param>
	public void MoveCondition(int oldIndex, int newIndex) {
		if (oldIndex == newIndex ||
			oldIndex < 0 || oldIndex >= this._filterManager.FilteringConditions.Count ||
			newIndex < 0 || newIndex >= this._filterManager.FilteringConditions.Count) {
			return;
		}
		var previousCurrent = this.CurrentCondition.Value;
		this._filterManager.MoveCondition(oldIndex, newIndex);
		if (!ReferenceEquals(this.CurrentCondition.Value, previousCurrent)) {
			this.CurrentCondition.Value = previousCurrent;
		}
	}

	/// <summary>
	/// 指定したフィルター条件を1つ上へ移動します。
	/// </summary>
	/// <param name="condition">移動対象のフィルター条件 ViewModel。</param>
	public void MoveConditionUp(FilteringConditionEditorViewModel condition) {
		var index = this.FindConditionIndex(condition.Model);
		if (index > 0) {
			this.MoveCondition(index, index - 1);
		}
	}

	/// <summary>
	/// 指定したフィルター条件を1つ下へ移動します。
	/// </summary>
	/// <param name="condition">移動対象のフィルター条件 ViewModel。</param>
	public void MoveConditionDown(FilteringConditionEditorViewModel condition) {
		var index = this.FindConditionIndex(condition.Model);
		if (index >= 0 && index < this._filterManager.FilteringConditions.Count - 1) {
			this.MoveCondition(index, index + 1);
		}
	}

	/// <summary>
	/// 変更を永続化します。
	/// </summary>
	public void Save() {
		this._filterManager.Save();
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			this.FilteringConditions.CollectionChanged -= this.OnFilteringConditionsCollectionChanged;
		}
		base.Dispose(disposing);
	}

	private void OnFilteringConditionsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) {
		this.BeforeFilteringConditionsChanged?.Invoke(e.Action);
	}

	private int FindConditionIndex(FilteringConditionEditor model) {
		for (var i = 0; i < this._filterManager.FilteringConditions.Count; i++) {
			if (ReferenceEquals(this._filterManager.FilteringConditions[i], model)) {
				return i;
			}
		}
		return -1;
	}

	private void UpdateConditionPositions() {
		var totalCount = this._filterManager.FilteringConditions.Count;
		var fallbackIndex = 0;
		foreach (var vm in this._filteringConditionsView) {
			var actualIndex = this.FindConditionIndex(vm.Model);
			vm.UpdatePosition(actualIndex >= 0 ? actualIndex : fallbackIndex, totalCount);
			fallbackIndex++;
		}
	}
}