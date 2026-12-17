using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Tables.Metadata;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Primitives;
using MediaDeck.Core.Services.MetadataKeys;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace MediaDeck.ViewModels.Dialogs;

/// <summary>
/// メタデータ検索条件（キー・比較演算子・値）を入力・設定するためのダイアログ ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class MetadataComparisonDialogViewModel : ViewModelBase {
	private const int MaxSuggestions = 50;

	private readonly IStringProvider _stringProvider;
	private readonly IMetadataKeyProvider _metadataKeyProvider;
	private readonly ILogger<MetadataComparisonDialogViewModel> _logger;
	private readonly CancellationTokenSource _cts = new();
	private CancellationTokenSource? _valueLoadCts;
	private IReadOnlyList<MetadataKeyCount> _allKeys = [];
	private IReadOnlyList<MetadataValueCount> _allValues = [];
	private string? _loadedValuesKey;
	// ユーザー直接入力による絞り込み文字列（候補の矢印キー選択では更新しない）
	private string _keyFilterText = string.Empty;
	private string _valueFilterText = string.Empty;

	/// <summary>
	/// <see cref="MetadataComparisonDialogViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	/// <param name="metadataKeyProvider">メタデータキー一覧プロバイダー。</param>
	/// <param name="logger">ロガー（省略可）。</param>
	public MetadataComparisonDialogViewModel(
		IStringProvider stringProvider,
		IMetadataKeyProvider metadataKeyProvider,
		ILogger<MetadataComparisonDialogViewModel>? logger = null) {
		this._stringProvider = stringProvider;
		this._metadataKeyProvider = metadataKeyProvider;
		this._logger = logger ?? NullLogger<MetadataComparisonDialogViewModel>.Instance;

		this.KeyText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.ValueText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.NumberValue = new BindableReactiveProperty<double>(double.NaN).AddTo(this.CompositeDisposable);
		this.DateTimeValue = new BindableReactiveProperty<DateTimeOffset?>(null).AddTo(this.CompositeDisposable);
		this.KeySuggestions = new BindableReactiveProperty<IReadOnlyList<string>>([]).AddTo(this.CompositeDisposable);
		this.ValueSuggestions = new BindableReactiveProperty<IReadOnlyList<string>>([]).AddTo(this.CompositeDisposable);
		this.IsLoadingKeys = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsLoadingValues = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		var initialDescriptor = MetadataKeyCatalog.GetDescriptor(string.Empty);
		var initialOperators = this.BuildOperatorItems(initialDescriptor.SupportedOperators);
		this.OperatorItems = new BindableReactiveProperty<IReadOnlyList<DisplayObject<SearchTypeComparison>>>(initialOperators)
			.AddTo(this.CompositeDisposable);
		this.SelectedOperator = new BindableReactiveProperty<DisplayObject<SearchTypeComparison>?>(initialOperators[0])
			.AddTo(this.CompositeDisposable);

		this.CurrentValueKind = new BindableReactiveProperty<MetadataValueKind>(initialDescriptor.ValueKind)
			.AddTo(this.CompositeDisposable);
		this.IsTextInput = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.IsNumberInput = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsExposureTimeInput = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsDateTimeInput = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.UnitText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HasUnit = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this.KeyText
			.Subscribe(_ => this.OnKeyTextChanged())
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>キー入力値を取得します。</summary>
	public BindableReactiveProperty<string> KeyText {
		get;
	}

	/// <summary>テキスト・シャッター速度の検索値入力値を取得します。</summary>
	public BindableReactiveProperty<string> ValueText {
		get;
	}

	/// <summary>数値入力値を取得します。</summary>
	public BindableReactiveProperty<double> NumberValue {
		get;
	}

	/// <summary>日時入力値を取得します。</summary>
	public BindableReactiveProperty<DateTimeOffset?> DateTimeValue {
		get;
	}

	/// <summary>AutoSuggestBox に表示するキー候補一覧を取得します。</summary>
	public BindableReactiveProperty<IReadOnlyList<string>> KeySuggestions {
		get;
	}

	/// <summary>AutoSuggestBox に表示する値候補一覧を取得します。</summary>
	public BindableReactiveProperty<IReadOnlyList<string>> ValueSuggestions {
		get;
	}

	/// <summary>キー一覧を読み込み中かどうかを取得します。</summary>
	public BindableReactiveProperty<bool> IsLoadingKeys {
		get;
	}

	/// <summary>値候補一覧を読み込み中かどうかを取得します。</summary>
	public BindableReactiveProperty<bool> IsLoadingValues {
		get;
	}

	/// <summary>選択可能な比較演算子の一覧を取得します。</summary>
	public BindableReactiveProperty<IReadOnlyList<DisplayObject<SearchTypeComparison>>> OperatorItems {
		get;
	}

	/// <summary>現在選択されている比較演算子を取得します。</summary>
	public BindableReactiveProperty<DisplayObject<SearchTypeComparison>?> SelectedOperator {
		get;
	}

	/// <summary>現在選択中のキーに対応する値種別を取得します。</summary>
	public BindableReactiveProperty<MetadataValueKind> CurrentValueKind {
		get;
	}

	/// <summary>テキスト入力 UI を表示するかどうかを取得します。</summary>
	public BindableReactiveProperty<bool> IsTextInput {
		get;
	}

	/// <summary>数値入力 UI を表示するかどうかを取得します。</summary>
	public BindableReactiveProperty<bool> IsNumberInput {
		get;
	}

	/// <summary>シャッター速度入力 UI を表示するかどうかを取得します。</summary>
	public BindableReactiveProperty<bool> IsExposureTimeInput {
		get;
	}

	/// <summary>日付選択 UI を表示するかどうかを取得します。</summary>
	public BindableReactiveProperty<bool> IsDateTimeInput {
		get;
	}

	/// <summary>数値入力欄の横に添える単位表記を取得します。</summary>
	public BindableReactiveProperty<string> UnitText {
		get;
	}

	/// <summary>単位表記を表示するかどうかを取得します。</summary>
	public BindableReactiveProperty<bool> HasUnit {
		get;
	}

	/// <summary>確定後のキー名（前後空白除去済み）を取得します。</summary>
	public string ConfirmedKey {
		get;
		private set;
	} = string.Empty;

	/// <summary>確定後の比較演算子を取得します。</summary>
	public SearchTypeComparison ConfirmedOperator {
		get;
		private set;
	}

	/// <summary>確定後の検索値を取得します。</summary>
	public string ConfirmedValue {
		get;
		private set;
	} = string.Empty;

	/// <summary>
	/// データベースからメタデータキー一覧を非同期に読み込み、サジェスト候補を更新します。
	/// </summary>
	/// <returns>読み込みタスク。</returns>
	public async Task LoadKeysAsync() {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		this.IsLoadingKeys.Value = true;
		var token = this._cts.Token;
		try {
			var keys = await this._metadataKeyProvider.GetKeysAsync(token);
			if (token.IsCancellationRequested || this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			this._allKeys = keys;
			this.UpdateKeySuggestions();
			this.RefreshValuesForCurrentKey();
		} catch (OperationCanceledException) {
			// ダイアログを閉じた際のキャンセルは無視する
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "メタデータキー一覧の読み込みに失敗しました。");
			if (this.DisposeState == DisposeState.NotDisposed) {
				this._allKeys = [];
				this.UpdateKeySuggestions();
			}
		} finally {
			if (!this.IsLoadingKeys.IsDisposed) {
				this.IsLoadingKeys.Value = false;
			}
		}
	}

	/// <summary>
	/// 入力値の検証を行い、確定処理を試みます。
	/// </summary>
	/// <param name="errorMessage">検証に失敗した場合のエラーメッセージ。</param>
	/// <returns>入力値が有効で確定できた場合は <c>true</c>、それ以外は <c>false</c>。</returns>
	public bool TryConfirm(out string? errorMessage) {
		if (this.SelectedOperator.Value is null) {
			errorMessage = this._stringProvider.GetString("PropertyComparisonDialog_Error_SelectOperator");
			return false;
		}

		var trimmedKey = this.KeyText.Value?.Trim() ?? string.Empty;
		var op = this.SelectedOperator.Value.Value;

		if (!this.TryBuildValidatedValue(this.CurrentValueKind.Value, out var validatedValue, out errorMessage)) {
			return false;
		}

		var condition = new MetadataSearchCondition {
			Key = trimmedKey,
			Operator = op,
			Value = validatedValue,
			IsConfigured = true,
		};
		if (condition.WherePredicate is null) {
			errorMessage = this._stringProvider.GetString("PropertyComparisonDialog_Error_EnterValue");
			return false;
		}

		this.ConfirmedKey = trimmedKey;
		this.ConfirmedOperator = op;
		this.ConfirmedValue = validatedValue;
		errorMessage = null;
		return true;
	}

	private bool TryBuildValidatedValue(MetadataValueKind kind, out string validatedValue, out string? errorMessage) {
		switch (kind) {
			case MetadataValueKind.Integer: {
					var value = this.NumberValue.Value;
					if (double.IsNaN(value)) {
						validatedValue = string.Empty;
						errorMessage = this._stringProvider.GetString("PropertyComparisonDialog_Error_EnterValue");
						return false;
					}
					if (!double.IsFinite(value) || !double.IsInteger(value)) {
						validatedValue = string.Empty;
						errorMessage = this._stringProvider.GetString("MetadataComparisonDialog_Error_CannotParseInteger");
						return false;
					}
					validatedValue = ((long)value).ToString(CultureInfo.InvariantCulture);
					errorMessage = null;
					return true;
				}
			case MetadataValueKind.Decimal:
			case MetadataValueKind.FNumber: {
					var value = this.NumberValue.Value;
					if (double.IsNaN(value)) {
						validatedValue = string.Empty;
						errorMessage = this._stringProvider.GetString("PropertyComparisonDialog_Error_EnterValue");
						return false;
					}
					if (!double.IsFinite(value) || (kind == MetadataValueKind.FNumber && value <= 0)) {
						validatedValue = string.Empty;
						errorMessage = this._stringProvider.GetString("MetadataComparisonDialog_Error_CannotParseNumber");
						return false;
					}
					validatedValue = value.ToString(CultureInfo.InvariantCulture);
					errorMessage = null;
					return true;
				}
			case MetadataValueKind.ExposureTime: {
					var raw = this.ValueText.Value?.Trim() ?? string.Empty;
					if (string.IsNullOrEmpty(raw)) {
						validatedValue = string.Empty;
						errorMessage = this._stringProvider.GetString("PropertyComparisonDialog_Error_EnterValue");
						return false;
					}
					if (MetadataValueParser.TryParseNumber(raw, MetadataValueKind.ExposureTime) is null) {
						validatedValue = string.Empty;
						errorMessage = this._stringProvider.GetString("MetadataComparisonDialog_Error_CannotParseExposureTime");
						return false;
					}
					validatedValue = raw;
					errorMessage = null;
					return true;
				}
			case MetadataValueKind.DateTime: {
					if (this.DateTimeValue.Value is not { } date) {
						validatedValue = string.Empty;
						errorMessage = this._stringProvider.GetString("MetadataComparisonDialog_Error_CannotParseDate");
						return false;
					}
					validatedValue = date.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
					errorMessage = null;
					return true;
				}
			default: {
					var raw = this.ValueText.Value ?? string.Empty;
					if (string.IsNullOrWhiteSpace(raw)) {
						validatedValue = string.Empty;
						errorMessage = this._stringProvider.GetString("PropertyComparisonDialog_Error_EnterValue");
						return false;
					}
					validatedValue = raw;
					errorMessage = null;
					return true;
				}
		}
	}

	/// <summary>
	/// ユーザー入力によるキーの絞り込み文字列を更新し、キー候補を再計算します。
	/// 候補の矢印キー選択によるテキスト変更では呼び出さないこと。
	/// </summary>
	/// <param name="text">ユーザーが入力したキー検索文字列。</param>
	public void UpdateKeyFilter(string? text) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		this._keyFilterText = text ?? string.Empty;
		this.UpdateKeySuggestions();
	}

	/// <summary>
	/// ユーザー入力による値の絞り込み文字列を更新し、値候補を再計算します。
	/// 候補の矢印キー選択によるテキスト変更では呼び出さないこと。
	/// </summary>
	/// <param name="text">ユーザーが入力した値検索文字列。</param>
	public void UpdateValueFilter(string? text) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		this._valueFilterText = text ?? string.Empty;
		this.UpdateValueSuggestions();
	}

	private void OnKeyTextChanged() {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		this.UpdateDescriptorState();
		this.RefreshValuesForCurrentKey();
	}

	private void UpdateDescriptorState() {
		var descriptor = MetadataKeyCatalog.GetDescriptor(this.KeyText.Value);
		var kindChanged = this.CurrentValueKind.Value != descriptor.ValueKind;

		this.CurrentValueKind.Value = descriptor.ValueKind;
		this.IsTextInput.Value = descriptor.ValueKind == MetadataValueKind.Text;
		this.IsNumberInput.Value = descriptor.ValueKind is MetadataValueKind.Integer or MetadataValueKind.Decimal or MetadataValueKind.FNumber;
		this.IsExposureTimeInput.Value = descriptor.ValueKind == MetadataValueKind.ExposureTime;
		this.IsDateTimeInput.Value = descriptor.ValueKind == MetadataValueKind.DateTime;

		var unit = descriptor.Unit ?? string.Empty;
		this.UnitText.Value = unit;
		this.HasUnit.Value = !string.IsNullOrEmpty(unit);

		if (kindChanged) {
			var previousOp = this.SelectedOperator.Value?.Value;
			var items = this.BuildOperatorItems(descriptor.SupportedOperators);
			this.OperatorItems.Value = items;
			this.SelectedOperator.Value = items.FirstOrDefault(x => x.Value == previousOp) ?? items[0];
		}
	}

	private void RefreshValuesForCurrentKey() {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}

		var trimmedKey = this.KeyText.Value?.Trim() ?? string.Empty;
		var descriptor = MetadataKeyCatalog.GetDescriptor(trimmedKey);
		var isExactKnownKey = trimmedKey.Length > 0
			&& this._allKeys.Any(x => string.Equals(x.Key, trimmedKey, StringComparison.OrdinalIgnoreCase));

		if (descriptor.ValueKind != MetadataValueKind.Text || !isExactKnownKey) {
			this.CancelValueLoad();
			this._allValues = [];
			this._loadedValuesKey = null;
			this.ValueSuggestions.Value = [];
			this.IsLoadingValues.Value = false;
			return;
		}

		if (string.Equals(this._loadedValuesKey, trimmedKey, StringComparison.OrdinalIgnoreCase)) {
			return;
		}

		this.CancelValueLoad();
		_ = this.LoadValuesAsync(trimmedKey);
	}

	private async Task LoadValuesAsync(string key) {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}

		var loadCts = CancellationTokenSource.CreateLinkedTokenSource(this._cts.Token);
		this._valueLoadCts = loadCts;
		var token = loadCts.Token;

		this.IsLoadingValues.Value = true;
		try {
			var values = await this._metadataKeyProvider.GetValuesAsync(key, token);
			if (token.IsCancellationRequested || this.DisposeState != DisposeState.NotDisposed) {
				return;
			}
			this._allValues = values;
			this._loadedValuesKey = key;
			this.UpdateValueSuggestions();
		} catch (OperationCanceledException) {
			// キー変更またはダイアログ終了時のキャンセルは無視する
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "メタデータ値候補の読み込みに失敗しました。Key={Key}", key);
			if (!token.IsCancellationRequested && this.DisposeState == DisposeState.NotDisposed) {
				this._allValues = [];
				this._loadedValuesKey = null;
				this.UpdateValueSuggestions();
			}
		} finally {
			if (ReferenceEquals(this._valueLoadCts, loadCts)) {
				this._valueLoadCts = null;
			}
			loadCts.Dispose();
			if (!this.IsLoadingValues.IsDisposed && this._valueLoadCts is null) {
				this.IsLoadingValues.Value = false;
			}
		}
	}

	private void CancelValueLoad() {
		var current = this._valueLoadCts;
		if (current is not null) {
			this._valueLoadCts = null;
			current.Cancel();
		}
	}

	private void UpdateKeySuggestions() {
		if (this.KeySuggestions.IsDisposed) {
			return;
		}
		var text = this._keyFilterText;
		IEnumerable<MetadataKeyCount> filtered = string.IsNullOrWhiteSpace(text)
			? this._allKeys
			: this._allKeys.Where(x => x.Key.Contains(text, StringComparison.OrdinalIgnoreCase));

		this.KeySuggestions.Value = filtered
			.Take(MaxSuggestions)
			.Select(x => x.Key)
			.ToArray();
	}

	private void UpdateValueSuggestions() {
		if (this.ValueSuggestions.IsDisposed) {
			return;
		}
		var text = this._valueFilterText;
		IEnumerable<MetadataValueCount> filtered = string.IsNullOrWhiteSpace(text)
			? this._allValues
			: this._allValues.Where(x => x.Value.Contains(text, StringComparison.OrdinalIgnoreCase));

		this.ValueSuggestions.Value = filtered
			.Take(MaxSuggestions)
			.Select(x => x.Value)
			.ToArray();
	}

	private DisplayObject<SearchTypeComparison>[] BuildOperatorItems(IReadOnlyList<SearchTypeComparison> operators) {
		return operators
			.Select(op => new DisplayObject<SearchTypeComparison>(this.GetOperatorLabel(op), op))
			.ToArray();
	}

	private string GetOperatorLabel(SearchTypeComparison op) {
		return op switch {
			SearchTypeComparison.GreaterThan => $"{this._stringProvider.GetString("FilterCreator_Comparison_GreaterThan")} (>)",
			SearchTypeComparison.GreaterThanOrEqual => $"{this._stringProvider.GetString("FilterCreator_Comparison_GreaterThanOrEqual")} (>=)",
			SearchTypeComparison.Equal => $"{this._stringProvider.GetString("FilterCreator_Comparison_Equal")} (=)",
			SearchTypeComparison.LessThanOrEqual => $"{this._stringProvider.GetString("FilterCreator_Comparison_LessThanOrEqual")} (<=)",
			SearchTypeComparison.LessThan => $"{this._stringProvider.GetString("FilterCreator_Comparison_LessThan")} (<)",
			SearchTypeComparison.Contains => $"{this._stringProvider.GetString("FilterCreator_Comparison_Contains")} (Contains)",
			_ => op.ToString(),
		};
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing && this.DisposeState == DisposeState.NotDisposed) {
			this.CancelValueLoad();
			this._cts.Cancel();
			this._cts.Dispose();
		}
		base.Dispose(disposing);
	}
}