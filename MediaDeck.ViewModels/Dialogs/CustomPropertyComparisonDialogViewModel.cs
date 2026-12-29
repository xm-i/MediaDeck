using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Dialogs;

/// <summary>
/// カスタムプロパティの検索条件（演算子と比べる値）を決めるダイアログの ViewModel クラス。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class CustomPropertyComparisonDialogViewModel : ViewModelBase {
	private readonly IStringProvider _stringProvider;

	private CustomPropertyDefinition? _definition;

	/// <summary>
	/// <see cref="CustomPropertyComparisonDialogViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="stringProvider">多言語リソースプロバイダー。</param>
	public CustomPropertyComparisonDialogViewModel(IStringProvider stringProvider) {
		this._stringProvider = stringProvider;
		this.SelectedOperator = new BindableReactiveProperty<DisplayObject<CustomPropertySearchOperator>?>(null).AddTo(this.CompositeDisposable);
		this.InputText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SelectedDate = new BindableReactiveProperty<DateTimeOffset?>(null).AddTo(this.CompositeDisposable);
		this.SelectedChoice = new BindableReactiveProperty<DisplayObject<CustomPropertyValue>?>(null).AddTo(this.CompositeDisposable);
		this.NeedsValue = this.SelectedOperator
			.Select(x => x is not null && CustomPropertySearch.NeedsValue(x.Value))
			.ToBindableReactiveProperty(true)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// カスタムプロパティの名前を取得します。
	/// </summary>
	public string PropertyNameText {
		get;
		private set;
	} = string.Empty;

	/// <summary>
	/// 選べる演算子を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<CustomPropertySearchOperator>> OperatorItems {
		get;
		private set;
	} = [];

	/// <summary>
	/// 選んでいる演算子を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<CustomPropertySearchOperator>?> SelectedOperator {
		get;
	}

	/// <summary>
	/// 比べる値が要る演算子を選んでいるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> NeedsValue {
		get;
	}

	/// <summary>
	/// 比べる値を文字で入力する種類（文字・数値）かどうかを取得します。
	/// </summary>
	public bool IsTextInput {
		get;
		private set;
	}

	/// <summary>
	/// 比べる値をカレンダーで選ぶ種類（日付）かどうかを取得します。
	/// </summary>
	public bool IsDateInput {
		get;
		private set;
	}

	/// <summary>
	/// 比べる値を一覧から選ぶ種類（はい・いいえ、選択肢）かどうかを取得します。
	/// </summary>
	public bool IsChoiceInput {
		get;
		private set;
	}

	/// <summary>
	/// 入力中の文字または数値を取得します。
	/// </summary>
	public BindableReactiveProperty<string> InputText {
		get;
	}

	/// <summary>
	/// 選んでいる日付を取得します。
	/// </summary>
	public BindableReactiveProperty<DateTimeOffset?> SelectedDate {
		get;
	}

	/// <summary>
	/// 選べる値を取得します。
	/// </summary>
	public IReadOnlyList<DisplayObject<CustomPropertyValue>> ChoiceItems {
		get;
		private set;
	} = [];

	/// <summary>
	/// 選んでいる値を取得します。
	/// </summary>
	public BindableReactiveProperty<DisplayObject<CustomPropertyValue>?> SelectedChoice {
		get;
	}

	/// <summary>
	/// 確定した演算子を取得します。
	/// </summary>
	public CustomPropertySearchOperator ConfirmedOperator {
		get;
		private set;
	}

	/// <summary>
	/// 確定した比べる値を取得します。値が要らない演算子では空文字列になります。
	/// </summary>
	public string ConfirmedValue {
		get;
		private set;
	} = string.Empty;

	/// <summary>
	/// 検索するカスタムプロパティを決めて、入力欄を用意します。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定。</param>
	public void Initialize(CustomPropertyDefinition definition) {
		ArgumentNullException.ThrowIfNull(definition);
		this._definition = definition;
		this.PropertyNameText = definition.Name;
		this.OperatorItems = [
			.. CustomPropertySearch.GetOperators(definition.ValueType)
				.Select(x => new DisplayObject<CustomPropertySearchOperator>(this.GetOperatorLabel(x), x)),
		];
		this.SelectedOperator.Value = this.OperatorItems[0];
		this.IsTextInput = definition.ValueType is CustomPropertyValueType.Text or CustomPropertyValueType.Number;
		this.IsDateInput = definition.ValueType == CustomPropertyValueType.Date;
		this.IsChoiceInput = definition.ValueType is CustomPropertyValueType.Boolean or CustomPropertyValueType.Choice;
		this.ChoiceItems = definition.ValueType switch {
			CustomPropertyValueType.Boolean => [this.CreateBooleanItem(true), this.CreateBooleanItem(false)],
			CustomPropertyValueType.Choice => [.. definition.Choices.Select(x => new DisplayObject<CustomPropertyValue>(x.Name, CustomPropertyValue.FromChoice(x.Id)))],
			_ => [],
		};
		this.SelectedChoice.Value = this.ChoiceItems.FirstOrDefault();
	}

	/// <summary>
	/// 入力内容を確定します。
	/// </summary>
	/// <param name="errorMessage">確定できない場合の、画面に出す理由。</param>
	/// <returns>確定できた場合は <see langword="true"/>。</returns>
	public bool TryConfirm(out string? errorMessage) {
		errorMessage = null;
		if (this._definition is not { } definition || this.SelectedOperator.Value is not { } selectedOperator) {
			errorMessage = this._stringProvider.GetString("PropertyComparisonDialog_Error_SelectOperator");
			return false;
		}
		if (!CustomPropertySearch.NeedsValue(selectedOperator.Value)) {
			this.ConfirmedOperator = selectedOperator.Value;
			this.ConfirmedValue = string.Empty;
			return true;
		}
		if (this.CreateValue(definition) is not { } value) {
			errorMessage = this._stringProvider.GetString(definition.ValueType == CustomPropertyValueType.Number && !string.IsNullOrWhiteSpace(this.InputText.Value)
				? "PropertyComparisonDialog_Error_CannotParseValue"
				: "PropertyComparisonDialog_Error_EnterValue");
			return false;
		}
		this.ConfirmedOperator = selectedOperator.Value;
		this.ConfirmedValue = CustomPropertySearch.Serialize(value);
		return true;
	}

	/// <summary>
	/// 入力内容から値を作成します。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定。</param>
	/// <returns>値。入力されていない場合と、読み取れない場合は <see langword="null"/>。</returns>
	private CustomPropertyValue? CreateValue(CustomPropertyDefinition definition) {
		var text = this.InputText.Value?.Trim() ?? string.Empty;
		return definition.ValueType switch {
			CustomPropertyValueType.Number => CustomPropertyValueText.TryParseNumber(text, out var number) ? CustomPropertyValue.FromNumber(number) : null,
			CustomPropertyValueType.Date => this.SelectedDate.Value is { } date ? CustomPropertyValue.FromDate(DateOnly.FromDateTime(date.DateTime)) : null,
			CustomPropertyValueType.Boolean or CustomPropertyValueType.Choice => this.SelectedChoice.Value?.Value,
			_ => text.Length > 0 ? CustomPropertyValue.FromText(text) : null,
		};
	}

	/// <summary>
	/// はい・いいえの選択肢を作成します。
	/// </summary>
	/// <param name="value">はいなら <see langword="true"/>。</param>
	/// <returns>選択肢。</returns>
	private DisplayObject<CustomPropertyValue> CreateBooleanItem(bool value) {
		return new(SearchConditionDisplayHelper.GetBooleanValueDisplayName(value, this._stringProvider), CustomPropertyValue.FromBoolean(value));
	}

	/// <summary>
	/// 演算子の表示名を取得します。
	/// </summary>
	/// <param name="searchOperator">演算子。</param>
	/// <returns>表示名。</returns>
	private string GetOperatorLabel(CustomPropertySearchOperator searchOperator) {
		return searchOperator switch {
			CustomPropertySearchOperator.GreaterThan => $"{this._stringProvider.GetString("FilterCreator_Comparison_GreaterThan")} (>)",
			CustomPropertySearchOperator.GreaterThanOrEqual => $"{this._stringProvider.GetString("FilterCreator_Comparison_GreaterThanOrEqual")} (>=)",
			CustomPropertySearchOperator.LessThanOrEqual => $"{this._stringProvider.GetString("FilterCreator_Comparison_LessThanOrEqual")} (<=)",
			CustomPropertySearchOperator.LessThan => $"{this._stringProvider.GetString("FilterCreator_Comparison_LessThan")} (<)",
			CustomPropertySearchOperator.Contains => this._stringProvider.GetString("FilterCreator_Comparison_Contains"),
			CustomPropertySearchOperator.HasValue => this._stringProvider.GetString("SearchToken_HasValue"),
			CustomPropertySearchOperator.HasNoValue => this._stringProvider.GetString("SearchToken_HasNoValue"),
			_ => $"{this._stringProvider.GetString("FilterCreator_Comparison_Equal")} (=)",
		};
	}
}