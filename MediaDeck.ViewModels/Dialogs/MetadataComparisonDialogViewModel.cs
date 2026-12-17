using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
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
	private IReadOnlyList<MetadataKeyCount> _allKeys = [];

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
		this.KeySuggestions = new BindableReactiveProperty<IReadOnlyList<string>>([]).AddTo(this.CompositeDisposable);
		this.IsLoadingKeys = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this.OperatorItems = [
			new DisplayObject<SearchTypeComparison>(
				$"{this._stringProvider.GetString("FilterCreator_Comparison_Contains")} (Contains)",
				SearchTypeComparison.Contains),
			new DisplayObject<SearchTypeComparison>(
				$"{this._stringProvider.GetString("FilterCreator_Comparison_Equal")} (=)",
				SearchTypeComparison.Equal),
		];
		this.SelectedOperator = new BindableReactiveProperty<DisplayObject<SearchTypeComparison>?>(this.OperatorItems[0])
			.AddTo(this.CompositeDisposable);

		this.KeyText
			.Subscribe(_ => this.UpdateSuggestions())
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>キー入力値を取得します。</summary>
	public BindableReactiveProperty<string> KeyText {
		get;
	}

	/// <summary>検索値入力値を取得します。</summary>
	public BindableReactiveProperty<string> ValueText {
		get;
	}

	/// <summary>AutoSuggestBox に表示するキー候補一覧を取得します。</summary>
	public BindableReactiveProperty<IReadOnlyList<string>> KeySuggestions {
		get;
	}

	/// <summary>キー一覧を読み込み中かどうかを取得します。</summary>
	public BindableReactiveProperty<bool> IsLoadingKeys {
		get;
	}

	/// <summary>選択可能な比較演算子の一覧を取得します。</summary>
	public IReadOnlyList<DisplayObject<SearchTypeComparison>> OperatorItems {
		get;
	}

	/// <summary>現在選択されている比較演算子を取得します。</summary>
	public BindableReactiveProperty<DisplayObject<SearchTypeComparison>?> SelectedOperator {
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
			this.UpdateSuggestions();
		} catch (OperationCanceledException) {
			// ダイアログを閉じた際のキャンセルは無視する
		} catch (Exception ex) {
			this._logger.LogWarning(ex, "メタデータキー一覧の読み込みに失敗しました。");
			if (this.DisposeState == DisposeState.NotDisposed) {
				this._allKeys = [];
				this.UpdateSuggestions();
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
		var value = this.ValueText.Value;
		if (string.IsNullOrWhiteSpace(value)) {
			errorMessage = this._stringProvider.GetString("PropertyComparisonDialog_Error_EnterValue");
			return false;
		}

		this.ConfirmedKey = this.KeyText.Value?.Trim() ?? string.Empty;
		this.ConfirmedOperator = this.SelectedOperator.Value.Value;
		this.ConfirmedValue = value;
		errorMessage = null;
		return true;
	}

	/// <summary>
	/// 現在の入力文字列に基づいてキー候補一覧を更新します。
	/// </summary>
	private void UpdateSuggestions() {
		if (this.KeySuggestions.IsDisposed) {
			return;
		}
		var text = this.KeyText.Value;
		IEnumerable<MetadataKeyCount> filtered = string.IsNullOrWhiteSpace(text)
			? this._allKeys
			: this._allKeys.Where(x => x.Key.Contains(text, StringComparison.OrdinalIgnoreCase));

		this.KeySuggestions.Value = filtered
			.Take(MaxSuggestions)
			.Select(x => x.Key)
			.ToArray();
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing && this.DisposeState == DisposeState.NotDisposed) {
			this._cts.Cancel();
			this._cts.Dispose();
		}
		base.Dispose(disposing);
	}
}