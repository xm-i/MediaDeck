using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Tables;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Primitives;
using MediaDeck.Core.Services.PropertyValues;
using MediaDeck.ViewModels.Dialogs;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// 撮影機材フィルター作成ViewModel
/// </summary>
public class CameraFilterCreatorViewModel : FilterCreatorViewModelBase {
	private readonly ValueSuggestionController _suggestionController;

	/// <summary>
	/// <see cref="CameraFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="suggestionProvider">登録されている機材の名前を候補に出すためのプロバイダー。</param>
	/// <param name="logger">ロガー。</param>
	public CameraFilterCreatorViewModel(
		ReactiveProperty<FilteringConditionEditorViewModel?> target,
		IStringProvider stringProvider,
		IPropertyValueSuggestionProvider suggestionProvider,
		ILogger<CameraFilterCreatorViewModel> logger)
		: base(target, stringProvider, FilterCreatorKind.Camera, "\uE722") {
		this._suggestionController = new ValueSuggestionController(logger).AddTo(this.CompositeDisposable);
		this.TargetList = [
			new DisplayObject<CameraFilterTarget>(stringProvider.GetString("FilterCreator_Camera_Target_Camera"), CameraFilterTarget.Camera),
			new DisplayObject<CameraFilterTarget>(stringProvider.GetString("FilterCreator_Camera_Target_Lens"), CameraFilterTarget.Lens)
		];
		this.Target = new BindableReactiveProperty<DisplayObject<CameraFilterTarget>?>(this.TargetList[0]).AddTo(this.CompositeDisposable);
		this.Text = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SearchTypeList = this.CreateSearchTypeList();
		this.SearchType = new BindableReactiveProperty<DisplayObject<SearchTypeInclude>?>(this.SearchTypeList[0]).AddTo(this.CompositeDisposable);

		this.ObserveInputs(this.Target.AsUnitObservable(), this.Text.AsUnitObservable(), this.SearchType.AsUnitObservable());

		// 候補は、このカテゴリを開いたときと、調べる機材を変えたときに読み込む
		this.IsSelected
			.CombineLatest(this.Target, (isSelected, selectedTarget) => isSelected ? selectedTarget?.Value : null)
			.Where(x => x is not null)
			.SubscribeAwait(async (selectedTarget, _) => {
				var propertyName = selectedTarget == CameraFilterTarget.Lens ? nameof(MediaItem.LensModel) : nameof(MediaItem.CameraModel);
				await this._suggestionController.LoadAsync((filter, maxCount, ct) => suggestionProvider.GetMediaItemPropertyValuesAsync(propertyName, filter, maxCount, ct));
			}, AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 調べる機材（カメラ・レンズ）の選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<CameraFilterTarget>?> Target {
		get;
	}

	/// <summary>
	/// 調べる機材の選択候補一覧を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<CameraFilterTarget>> TargetList {
		get;
	}

	/// <summary>
	/// 機材の名前に含まれる文字列を取得します。
	/// </summary>
	public BindableReactiveProperty<string> Text {
		get;
	}

	/// <summary>
	/// 入力欄に出す、登録されている機材の名前を取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<string>> Suggestions {
		get {
			return this._suggestionController.Suggestions;
		}
	}

	/// <summary>
	/// 含むものに絞り込むか、含まないものに絞り込むかの選択状態を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<SearchTypeInclude>?> SearchType {
		get;
	}

	/// <summary>
	/// 含む/含まないの選択候補を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<SearchTypeInclude>> SearchTypeList {
		get;
	}

	/// <summary>
	/// 現在進行中の候補読み込みタスクを取得します（テスト用）。
	/// </summary>
	internal Task PendingSuggestionTask {
		get {
			return this._suggestionController.PendingTask;
		}
	}

	/// <summary>
	/// 入力された文字列で候補を絞り込みます。
	/// </summary>
	/// <param name="text">入力された文字列。</param>
	public void UpdateSuggestions(string? text) {
		this._suggestionController.UpdateFilter(text);
	}

	/// <inheritdoc />
	protected override IFilterItemObject? CreateFilter() {
		if (this.Target.Value is not { } target || this.SearchType.Value is not { } searchType || string.IsNullOrWhiteSpace(this.Text.Value)) {
			return null;
		}
		return new CameraFilterItemObject { Target = target.Value, Text = this.Text.Value.Trim(), SearchType = searchType.Value };
	}

	/// <inheritdoc />
	protected override void OnFilterAdded() {
		this.Text.Value = string.Empty;
		this.UpdateSuggestions(string.Empty);
	}
}