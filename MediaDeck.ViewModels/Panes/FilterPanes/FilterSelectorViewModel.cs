using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Filter;

namespace MediaDeck.ViewModels.Panes.FilterPanes;

/// <summary>
/// フィルターセレクターViewModel
/// </summary>
/// <remarks>
/// どのフィルターを適用しているかは <see cref="FilterSelector.CurrentFilteringConditions"/> だけが持ち、
/// 各行の印・件数・名前はすべてそこから求めます。
/// </remarks>
[Inject(InjectServiceLifetime.Scoped)]
public class FilterSelectorViewModel : ViewModelBase {
	private readonly FilterSelector _model;

	/// <summary>
	/// <see cref="FilterSelectorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">フィルターセレクターモデル。</param>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	public FilterSelectorViewModel(FilterSelector model, IStringProvider stringProvider, CustomPropertiesManager customProperties) {
		this._model = model;

		this.FilteringConditions = model.FilteringConditions
			.CreateViewWithDisposal(x => new FilteringConditionViewModel(
				x,
				model.CurrentFilteringConditions.Select(selected => selected.Contains(x)),
				() => this.ToggleCondition(x),
				stringProvider,
				customProperties))
			.ToNotifyCollectionChangedWithDisposal(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);

		this.IsEmpty = model.FilteringConditions
			.ObserveCountChanged()
			.Select(c => c == 0)
			.ToBindableReactiveProperty(model.FilteringConditions.Count == 0)
			.AddTo(this.CompositeDisposable);

		this.SelectedCount = model.CurrentFilteringConditions
			.Select(selected => selected.Length)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);

		this.HasSelectedConditions = this.SelectedCount
			.Select(count => count > 0)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);

		this.HasMultipleSelectedConditions = this.SelectedCount
			.Select(count => count > 1)
			.ToBindableReactiveProperty()
			.AddTo(this.CompositeDisposable);

		// 適用中の行。一覧を並び替えたときにも、ツールチップの順番を合わせ直す
		var selectedRows = Observable.Merge(
				model.CurrentFilteringConditions.AsUnitObservable(),
				model.FilteringConditions.ObserveChanged().AsUnitObservable())
			.Select(_ => this.FilteringConditions.Where(x => model.CurrentFilteringConditions.Value.Contains(x.Model)).ToArray());

		this.SelectedConditionName = selectedRows
			.Select(rows => rows is [var row] ? row.DisplayName : Observable.Return(string.Empty))
			.Switch()
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);

		this.SelectionStatusText = this.SelectedCount
			.CombineLatest(this.SelectedConditionName, (count, name) =>
				count > 1 ? stringProvider.GetPluralString("Details_Summary_SelectedCountFormat", count) : name)
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);

		var description = stringProvider.GetString("Filter_CompactButton.ToolTipService.ToolTip");
		this.SelectionToolTip = selectedRows
			.Select(rows => rows.Length == 0 ? Observable.Return(description) : ObserveRules(rows))
			.Switch()
			.ToBindableReactiveProperty(description)
			.AddTo(this.CompositeDisposable);

		this.ClearSelectionCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ClearSelectionCommand
			.Where(_ => this.HasSelectedConditions.Value)
			.Subscribe(_ => model.CurrentFilteringConditions.Value = [])
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// フィルタリング条件一覧を取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<FilteringConditionViewModel> FilteringConditions {
		get;
	}

	/// <summary>
	/// フィルター条件が0件であるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmpty {
		get;
	}

	/// <summary>
	/// 適用中のフィルター条件数を取得します。
	/// </summary>
	public BindableReactiveProperty<int> SelectedCount {
		get;
	}

	/// <summary>
	/// 1件以上のフィルター条件が適用中であるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasSelectedConditions {
		get;
	}

	/// <summary>
	/// 2件以上のフィルター条件が適用中であるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasMultipleSelectedConditions {
		get;
	}

	/// <summary>
	/// 適用中のフィルターが1件だけのときの、そのフィルターの表示名を取得します。0件と2件以上のときは空の文字列です。
	/// </summary>
	public BindableReactiveProperty<string> SelectedConditionName {
		get;
	}

	/// <summary>
	/// 適用中のフィルターを、読み上げソフトに伝える文字列を取得します。1件のときは表示名、2件以上のときは件数、0件のときは空の文字列です。
	/// </summary>
	public BindableReactiveProperty<string> SelectionStatusText {
		get;
	}

	/// <summary>
	/// 適用中のフィルターの表示名と全ルールを並べたツールチップを取得します。0件のときはフィルターの説明です。
	/// </summary>
	public BindableReactiveProperty<string> SelectionToolTip {
		get;
	}

	/// <summary>
	/// 選択中のフィルター条件をすべて解除するコマンドを取得します。
	/// </summary>
	public ReactiveCommand ClearSelectionCommand {
		get;
	}

	/// <summary>
	/// 適用中のフィルターの表示名と全ルールを、フィルターごとに改行でつなげます。
	/// </summary>
	/// <param name="rows">適用中の行。</param>
	/// <returns>名前やルールが変わるたびに流れる文字列。</returns>
	private static Observable<string> ObserveRules(FilteringConditionViewModel[] rows) {
		return Observable
			.CombineLatest(rows.Select(x => x.DisplayName.CombineLatest(x.DetailTooltip, (name, rules) => $"{name}{Environment.NewLine}{rules}")))
			.Select(blocks => string.Join(Environment.NewLine, blocks));
	}

	/// <summary>
	/// フィルターの適用と解除を切り替えます。ほかのフィルターはそのまま残します。
	/// </summary>
	/// <param name="condition">対象のフィルター条件。</param>
	private void ToggleCondition(FilteringCondition condition) {
		var selected = this._model.CurrentFilteringConditions.Value;
		this._model.CurrentFilteringConditions.Value = selected.Contains(condition)
			? [.. selected.Where(x => x != condition)]
			: [.. selected, condition];
	}
}