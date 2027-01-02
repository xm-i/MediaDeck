using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.Filter.FilterItemObjects;
using MediaDeck.Core.Primitives;
using MediaDeck.Core.Services.PropertyValues;
using MediaDeck.ViewModels.Dialogs;
using Microsoft.Extensions.Logging;

namespace MediaDeck.ViewModels.Filters.FilterItemCreators;

/// <summary>
/// カスタムプロパティフィルター作成ViewModel
/// </summary>
public class CustomPropertyFilterCreatorViewModel : FilterCreatorViewModelBase {
	private readonly IPropertyValueSuggestionProvider _suggestionProvider;
	private readonly ILogger<CustomPropertyComparisonDialogViewModel> _logger;
	private readonly SerialDisposable _inputLifetime = new();

	/// <summary>
	/// <see cref="CustomPropertyFilterCreatorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="target">追加先のフィルター条件編集 ViewModel。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="customProperties">カスタムプロパティの設定。</param>
	/// <param name="suggestionProvider">登録されている値を候補に出すためのプロバイダー。</param>
	/// <param name="logger">ロガー。</param>
	public CustomPropertyFilterCreatorViewModel(
		ReactiveProperty<FilteringConditionEditorViewModel?> target,
		IStringProvider stringProvider,
		CustomPropertiesManager customProperties,
		IPropertyValueSuggestionProvider suggestionProvider,
		ILogger<CustomPropertyComparisonDialogViewModel> logger)
		: base(target, stringProvider, FilterCreatorKind.CustomProperty, "\uE9E9") {
		this._suggestionProvider = suggestionProvider;
		this._logger = logger;
		this._inputLifetime.AddTo(this.CompositeDisposable);

		this.Properties = new BindableReactiveProperty<IReadOnlyList<DisplayObject<CustomPropertyDefinition>>>([]).AddTo(this.CompositeDisposable);
		this.SelectedProperty = new BindableReactiveProperty<DisplayObject<CustomPropertyDefinition>?>(null).AddTo(this.CompositeDisposable);
		this.Input = new BindableReactiveProperty<CustomPropertyComparisonDialogViewModel?>(null).AddTo(this.CompositeDisposable);
		this.HasProperties = this.Properties
			.Select(x => x.Count > 0)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);

		this.SelectedProperty
			.Subscribe(x => this.ReplaceInput(x?.Value))
			.AddTo(this.CompositeDisposable);
		customProperties.Definitions
			.Subscribe(definitions => {
				var selectedId = this.SelectedProperty.Value?.Value.Id;
				this.Properties.Value = [.. definitions.Select(x => new DisplayObject<CustomPropertyDefinition>(x.Name, x))];
				// 一覧が置き換わると画面の選択は外れるため、選び直す
				this.SelectedProperty.Value = this.Properties.Value.FirstOrDefault(x => x.Value.Id == selectedId) ?? this.Properties.Value.FirstOrDefault();
			})
			.AddTo(this.CompositeDisposable);

		this.ObserveInputs(this.Input
			.Select(x => x is null
				? Observable.Return(Unit.Default)
				: Observable.Merge(
					x.SelectedOperator.AsUnitObservable(),
					x.InputText.AsUnitObservable(),
					x.SelectedDate.AsUnitObservable(),
					x.SelectedChoice.AsUnitObservable()))
			.Switch());

		// 値の候補は、このカテゴリを開いたときと、プロパティを選び直したときに読み込む
		this.IsSelected
			.CombineLatest(this.Input, (isSelected, input) => isSelected ? input : null)
			.Where(x => x is not null)
			.SubscribeAwait(async (input, _) => await input!.LoadValueSuggestionsAsync(), AwaitOperation.Switch)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 絞り込みに使えるカスタムプロパティを取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<DisplayObject<CustomPropertyDefinition>>> Properties {
		get;
	}

	/// <summary>
	/// カスタムプロパティが 1 つ以上あるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasProperties {
		get;
	}

	/// <summary>
	/// 選んでいるカスタムプロパティを取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<CustomPropertyDefinition>?> SelectedProperty {
		get;
	}

	/// <summary>
	/// 演算子と比べる値の入力欄を取得します。値の種類によって入力のしかたが変わるため、プロパティを選び直すたびに作り直します。
	/// </summary>
	public BindableReactiveProperty<CustomPropertyComparisonDialogViewModel?> Input {
		get;
	}

	/// <inheritdoc />
	protected override IFilterItemObject? CreateFilter() {
		if (this.SelectedProperty.Value is not { } property || this.Input.Value is not { } input || !input.TryConfirm(out _)) {
			return null;
		}
		return new CustomPropertyFilterItemObject {
			CustomPropertyId = property.Value.Id,
			Operator = input.ConfirmedOperator,
			Value = input.ConfirmedValue
		};
	}

	/// <inheritdoc />
	protected override void OnFilterAdded() {
		if (this.Input.Value is { } input) {
			input.InputText.Value = string.Empty;
			input.UpdateValueFilter(string.Empty);
		}
	}

	/// <summary>
	/// 演算子と比べる値の入力欄を、選んだカスタムプロパティのものに置き換えます。
	/// </summary>
	/// <param name="definition">選んだカスタムプロパティの設定。選んでいない場合は <see langword="null"/>。</param>
	private void ReplaceInput(CustomPropertyDefinition? definition) {
		if (definition is null) {
			this.Input.Value = null;
			this._inputLifetime.Disposable = null;
			return;
		}
		var input = new CustomPropertyComparisonDialogViewModel(this.StringProvider, this._suggestionProvider, this._logger);
		input.Initialize(definition);
		this.Input.Value = input;
		// 一覧が置き換わると画面の選択は外れるため、選び直す
		input.SelectedOperator.Value = input.OperatorItems[0];
		input.SelectedChoice.Value = input.ChoiceItems.FirstOrDefault();
		this._inputLifetime.Disposable = input;
	}
}