using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Objects;
using MediaDeck.Core.Models.CustomProperties;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Primitives;

namespace MediaDeck.ViewModels.Panes.DetailPanes;

/// <summary>
/// 詳細ペインの、カスタムプロパティ 1 つの入力欄の ViewModel。
/// </summary>
public class CustomPropertyDetailItemViewModel : ViewModelBase {
	private readonly CustomPropertyValueEditor _editor;
	private readonly IStringProvider _stringProvider;
	private readonly Action<int, bool> _setKeepsVisible;
	private readonly Action<CustomPropertyValue, SearchConditionRowTarget?> _search;
	private readonly Func<CustomPropertyValue, ISearchCondition?> _createSearchCondition;
	private readonly Action<string> _copy;
	private CustomPropertyDetail _detail;
	private IReadOnlyList<long> _mediaItemIds;
	private CustomPropertyValue? _searchableValue;
	private Task _lastSaveTask = Task.CompletedTask;

	/// <summary>
	/// 最後に表示した入力欄の内容（<see cref="Text"/> がこれと違えば、保存していない入力がある）
	/// </summary>
	private string _shownText = string.Empty;

	/// <summary>
	/// 値に合わせて入力欄を書き換えている途中かどうか（利用者の操作と区別するため）
	/// </summary>
	private bool _isShowing;

	/// <summary>
	/// <see cref="CustomPropertyDetailItemViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="detail">選択中のファイルの値</param>
	/// <param name="mediaItemIds">選択中のファイルの ID</param>
	/// <param name="editor">値を読み書きするクラス</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="setKeepsVisible">値がなくなっても入力欄を残すかどうかを、カスタムプロパティID とともに伝える処理</param>
	/// <param name="search">指定した値で検索する処理。今の条件に足すときは、追加先の行も渡す</param>
	/// <param name="createSearchCondition">指定した値から検索条件を作る処理</param>
	/// <param name="copy">指定した値をクリップボードにコピーする処理</param>
	public CustomPropertyDetailItemViewModel(
		CustomPropertyDetail detail,
		IReadOnlyList<long> mediaItemIds,
		CustomPropertyValueEditor editor,
		IStringProvider stringProvider,
		Action<int, bool> setKeepsVisible,
		Action<CustomPropertyValue, SearchConditionRowTarget?> search,
		Func<CustomPropertyValue, ISearchCondition?> createSearchCondition,
		Action<string> copy) {
		ArgumentNullException.ThrowIfNull(detail);
		ArgumentNullException.ThrowIfNull(search);
		ArgumentNullException.ThrowIfNull(createSearchCondition);
		ArgumentNullException.ThrowIfNull(copy);
		this._detail = detail;
		this._mediaItemIds = mediaItemIds;
		this._editor = editor;
		this._stringProvider = stringProvider;
		this._setKeepsVisible = setKeepsVisible;
		this._search = search;
		this._createSearchCondition = createSearchCondition;
		this._copy = copy;
		this.Id = detail.Definition.Id;
		this.ValueType = detail.Definition.ValueType;
		this.IsArray = detail.Definition.IsArray;
		this.CanInput = detail.IsAvailable;

		this.Name = new BindableReactiveProperty<string>(detail.Definition.Name).AddTo(this.CompositeDisposable);
		this.PlaceholderText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.Text = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SelectedDate = new BindableReactiveProperty<DateTimeOffset?>().AddTo(this.CompositeDisposable);
		this.IsYes = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsNo = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.Choices = new BindableReactiveProperty<IReadOnlyList<CustomPropertyChoiceDefinition>>([]).AddTo(this.CompositeDisposable);
		this.SelectedChoice = new BindableReactiveProperty<CustomPropertyChoiceDefinition?>().AddTo(this.CompositeDisposable);
		var chipDisposable = new SerialDisposable().AddTo(this.CompositeDisposable);
		this.Chips = new BindableReactiveProperty<CustomPropertyChipViewModel[]>([]).AddTo(this.CompositeDisposable);
		this.Chips.Subscribe(x => chipDisposable.Disposable = new CompositeDisposable(x)).AddTo(this.CompositeDisposable);
		this.HasChips = this.Chips.Select(x => x.Length > 0).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.Breakdown = new BindableReactiveProperty<IReadOnlyList<FilePropertyBreakdownItem>>([]).AddTo(this.CompositeDisposable);
		this.HasBreakdown = this.Breakdown.Select(x => x.Count > 0).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.HasValue = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsSingleValue = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsMixedSingleValue = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.DisplayValue = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.ShowsReadOnlyValue = this.IsSingleValue.Select(x => x && !this.CanInput).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.CanSearch = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.RangeWarning = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HasRangeWarning = this.RangeWarning.Select(x => x.Length > 0).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.HasInputError = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.HasInvalidInput = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.Message = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HasMessage = this.Message.Select(x => x.Length > 0).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.SearchCommand = new ReactiveCommand<SearchConditionRowTarget?>().AddTo(this.CompositeDisposable);
		this.SearchCommand
			.SubscribeAwait(async (addTo, ct) => await this.SearchAsync(addTo, ct), AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);
		this.ClearCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.ClearCommand.Subscribe(_ => this.Clear()).AddTo(this.CompositeDisposable);

		this.Update(detail, mediaItemIds);

		this.Text.Skip(1)
			.Where(_ => !this._isShowing)
			.Subscribe(_ => this.OnTextEdited())
			.AddTo(this.CompositeDisposable);
		this.SelectedDate.Skip(1)
			.Where(_ => !this._isShowing)
			.Subscribe(this.SaveDate)
			.AddTo(this.CompositeDisposable);
		// 候補の一覧が入れ替わると、コンボボックスは選択なしを通知する。値を外す操作は × だけにして、選択なしは無視する
		this.SelectedChoice.Skip(1)
			.Where(x => x is not null && !this._isShowing)
			.Subscribe(x => this.Save(CustomPropertyValue.FromChoice(x!.Id)))
			.AddTo(this.CompositeDisposable);
		this.IsYes.Skip(1)
			.Where(_ => !this._isShowing)
			.Subscribe(x => this.SaveBoolean(true, x))
			.AddTo(this.CompositeDisposable);
		this.IsNo.Skip(1)
			.Where(_ => !this._isShowing)
			.Subscribe(x => this.SaveBoolean(false, x))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// カスタムプロパティIDを取得します。
	/// </summary>
	public int Id {
		get;
	}

	/// <summary>
	/// 値の種類を取得します。
	/// </summary>
	public CustomPropertyValueType ValueType {
		get;
	}

	/// <summary>
	/// 1 つのファイルに複数の値を入れられるかどうかを取得します。
	/// </summary>
	public bool IsArray {
		get;
	}

	/// <summary>
	/// 値を入れられるかどうかを取得します。値を入れられない種類のファイルを選んでいる間は入力欄を出さず、入っている値を外すことだけができます。
	/// </summary>
	public bool CanInput {
		get;
	}

	/// <summary>
	/// 値を入れられない理由を表示するかどうかを取得します。
	/// </summary>
	public bool ShowsUnavailableNote {
		get {
			return !this.CanInput;
		}
	}

	/// <summary>
	/// 文字と数値の入力欄を表示するかどうかを取得します。
	/// </summary>
	public bool ShowsTextInput {
		get {
			return this.CanInput && this.ValueType is CustomPropertyValueType.Text or CustomPropertyValueType.Number;
		}
	}

	/// <summary>
	/// 日付の入力欄を表示するかどうかを取得します。
	/// </summary>
	public bool ShowsDateInput {
		get {
			return this.CanInput && this.ValueType == CustomPropertyValueType.Date;
		}
	}

	/// <summary>
	/// はい・いいえのボタンを表示するかどうかを取得します。
	/// </summary>
	public bool ShowsBooleanInput {
		get {
			return this.CanInput && this.ValueType == CustomPropertyValueType.Boolean;
		}
	}

	/// <summary>
	/// 選択肢の一覧を表示するかどうかを取得します。
	/// </summary>
	public bool ShowsChoiceInput {
		get {
			return this.CanInput && this.ValueType == CustomPropertyValueType.Choice;
		}
	}

	/// <summary>
	/// 名前を取得します。
	/// </summary>
	public BindableReactiveProperty<string> Name {
		get;
	}

	/// <summary>
	/// 入力欄が空のときに出す案内を取得します。
	/// </summary>
	public BindableReactiveProperty<string> PlaceholderText {
		get;
	}

	/// <summary>
	/// 文字と数値の入力欄の内容を取得します。入力のたびに書き換わり、<see cref="Commit"/> で保存します。
	/// </summary>
	public BindableReactiveProperty<string> Text {
		get;
	}

	/// <summary>
	/// 選んだ日付を取得します。
	/// </summary>
	public BindableReactiveProperty<DateTimeOffset?> SelectedDate {
		get;
	}

	/// <summary>
	/// 選択中のファイルがすべて「はい」かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsYes {
		get;
	}

	/// <summary>
	/// 選択中のファイルがすべて「いいえ」かどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsNo {
		get;
	}

	/// <summary>
	/// 「はい」のボタンの文字を取得します。
	/// </summary>
	public string YesText {
		get {
			return SearchConditionDisplayHelper.GetBooleanValueDisplayName(true, this._stringProvider);
		}
	}

	/// <summary>
	/// 「いいえ」のボタンの文字を取得します。
	/// </summary>
	public string NoText {
		get {
			return SearchConditionDisplayHelper.GetBooleanValueDisplayName(false, this._stringProvider);
		}
	}

	/// <summary>
	/// 選べる選択肢を取得します。複数の値を入れられる場合は、すべてのファイルに入っている選択肢を除きます。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<CustomPropertyChoiceDefinition>> Choices {
		get;
	}

	/// <summary>
	/// 選んだ選択肢を取得します。
	/// </summary>
	public BindableReactiveProperty<CustomPropertyChoiceDefinition?> SelectedChoice {
		get;
	}

	/// <summary>
	/// 入っている値を取得します。複数の値を入れられないカスタムプロパティでは空です。
	/// </summary>
	public BindableReactiveProperty<CustomPropertyChipViewModel[]> Chips {
		get;
	}

	/// <summary>
	/// 入っている値の一覧を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasChips {
		get;
	}

	/// <summary>
	/// ファイルによって値が違うときの、値ごとの件数を取得します。
	/// </summary>
	public BindableReactiveProperty<IReadOnlyList<FilePropertyBreakdownItem>> Breakdown {
		get;
	}

	/// <summary>
	/// <see cref="Breakdown"/> を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasBreakdown {
		get;
	}

	/// <summary>
	/// 選択中のファイルに値が 1 つ以上入っているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasValue {
		get;
	}

	/// <summary>
	/// 複数の値を入れられないプロパティで、選択中のファイルすべてに同じ値が入っているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsSingleValue {
		get;
	}

	/// <summary>
	/// 複数の値を入れられないプロパティで、ファイルによって値が異なるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsMixedSingleValue {
		get;
	}

	/// <summary>
	/// 読み取り専用表示用の値を取得します。単一共通値の場合のみ文字列が入り、それ以外は空文字です。
	/// </summary>
	public BindableReactiveProperty<string> DisplayValue {
		get;
	}

	/// <summary>
	/// 編集画面で、入力欄の代わりに <see cref="DisplayValue"/> を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowsReadOnlyValue {
		get;
	}

	/// <summary>
	/// 現在の値で検索できるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> CanSearch {
		get;
	}

	/// <summary>
	/// 保存済みの値が設定範囲の外にあることの説明を取得します。未保存入力のエラーとは独立しています。
	/// </summary>
	public BindableReactiveProperty<string> RangeWarning {
		get;
	}

	/// <summary>
	/// <see cref="RangeWarning"/> を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasRangeWarning {
		get;
	}

	/// <summary>
	/// 確定時（<see cref="Commit"/>）に保存できなかった未保存の入力エラーがあるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasInputError {
		get;
	}

	/// <summary>
	/// 入力中を含め、保存できない数値入力（または未解消の入力エラー）があるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasInvalidInput {
		get;
	}

	/// <summary>
	/// 入力を保存できない理由や、値が範囲の外にあることの説明を取得します。なければ空文字です。
	/// </summary>
	public BindableReactiveProperty<string> Message {
		get;
	}

	/// <summary>
	/// <see cref="Message"/> を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasMessage {
		get;
	}

	/// <summary>
	/// ヘッダー行に検索ボタンを表示するかどうかを取得します。複数の値を入れられるプロパティではチップから検索します。
	/// </summary>
	public bool ShowsSearchButton {
		get {
			return !this.IsArray;
		}
	}

	/// <summary>
	/// 選択中のファイルに共通する値で検索するコマンドを取得します。
	/// 引数は、今の条件に足すときの追加先です。<c>null</c> の場合は、今の条件をすべて外して検索します。
	/// 複数の値を入れられる場合、または値が空・混在している場合は実行できません。
	/// </summary>
	public ReactiveCommand<SearchConditionRowTarget?> SearchCommand {
		get;
	}

	/// <summary>
	/// 選択中のファイルから、このカスタムプロパティの値をすべて外すコマンドを取得します。
	/// いつも入力欄を表示するプロパティで、外す値がないときは実行できません。
	/// </summary>
	public ReactiveCommand ClearCommand {
		get;
	}

	/// <summary>
	/// 「プロパティを追加」で追加したばかりで、入力欄にフォーカスを移して表示するかどうかを取得または設定します。
	/// </summary>
	public bool IsNew {
		get;
		set;
	}

	/// <summary>
	/// 選択中のファイルの値に表示を合わせます。同じファイルを表示している間は、保存していない入力を残します。
	/// </summary>
	/// <param name="detail">選択中のファイルの値</param>
	/// <param name="mediaItemIds">選択中のファイルの ID</param>
	public void Update(CustomPropertyDetail detail, IReadOnlyList<long> mediaItemIds) {
		ArgumentNullException.ThrowIfNull(detail);
		ArgumentNullException.ThrowIfNull(mediaItemIds);
		var keepsInput = this.HasUnsavedText() && mediaItemIds.SequenceEqual(this._mediaItemIds);
		this._detail = detail;
		this._mediaItemIds = mediaItemIds;

		this._isShowing = true;
		try {
			this.Name.Value = detail.Definition.Name;
			this.PlaceholderText.Value = this.CreatePlaceholderText();
			this.ShowInput(keepsInput);
			this.Chips.Value = this.IsArray ? [.. detail.Values.Select(this.CreateChip)] : [];
			this.Breakdown.Value = this.CreateBreakdown();
			this.HasValue.Value = detail.HasValue;
			this.IsSingleValue.Value = !this.IsArray && !detail.IsMixed && detail.HasValue;
			this.IsMixedSingleValue.Value = !this.IsArray && detail.IsMixed;
			this.DisplayValue.Value = this.IsSingleValue.Value && detail.Values is [var singleDisplay]
				? CustomPropertyValueText.Format(detail.Definition, singleDisplay.Value, this._stringProvider)
				: string.Empty;
			this._searchableValue = !this.IsArray && !detail.IsMixed && detail.Values is [var single] ? single.Value : null;
			this.CanSearch.Value = this._searchableValue is not null;
			this.SearchCommand.ChangeCanExecute(this._searchableValue is not null);
			this.ClearCommand.ChangeCanExecute(detail.HasValue || !detail.AlwaysShowsInput);
			var rangeWarning = this.CreateRangeWarning();
			this.RangeWarning.Value = rangeWarning;
			if (!keepsInput) {
				this.HasInputError.Value = false;
				this.Message.Value = rangeWarning;
			}
			this.UpdateValidationState();
		} finally {
			this._isShowing = false;
		}
	}

	/// <summary>
	/// 文字と数値の入力を確定します。保存していない入力があれば、表示しているファイルに保存します。
	/// 保存できない入力の場合は、直せるように入力を残して理由を表示します。
	/// </summary>
	/// <remarks>
	/// 保存は呼び出しから戻る前に受け付けられる。タブやアプリを閉じるときは、このあとで書き込みの完了を待てば残る。
	/// </remarks>
	public void Commit() {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		if (!this.HasUnsavedText()) {
			this.HasInputError.Value = false;
			this.HasInvalidInput.Value = false;
			this.Message.Value = this.CreateRangeWarning();
			return;
		}
		var text = this.Text.Value.Trim();
		if (text.Length == 0) {
			if (!this.IsArray) {
				this.Clear();
			} else {
				this.HasInputError.Value = false;
				this.HasInvalidInput.Value = false;
				this.Message.Value = this.CreateRangeWarning();
			}
			return;
		}
		if (this.CreateValue(text) is not { } value) {
			this.HasInputError.Value = true;
			this.HasInvalidInput.Value = true;
			return;
		}
		// 保存したあとにもう一度確定しても、二重に保存しないようにする
		if (this.IsArray) {
			this.Text.Value = string.Empty;
		}
		this._shownText = this.Text.Value;
		this.Message.Value = string.Empty;
		this.HasInputError.Value = false;
		this.HasInvalidInput.Value = false;
		this.Save(value);
	}

	/// <summary>
	/// テキスト入力が変わったときに、検証状態を更新します。
	/// </summary>
	private void OnTextEdited() {
		var isInvalid = this.IsInvalidUnsavedNumberInput();
		if (!isInvalid) {
			this.HasInputError.Value = false;
		}
		this.HasInvalidInput.Value = this.HasInputError.Value || isInvalid;
	}

	/// <summary>
	/// 現在の <see cref="HasInputError"/> と未保存数値入力から <see cref="HasInvalidInput"/> を更新します。
	/// </summary>
	private void UpdateValidationState() {
		this.HasInvalidInput.Value = this.HasInputError.Value || this.IsInvalidUnsavedNumberInput();
	}

	/// <summary>
	/// 未保存のテキストが、数値として不正または範囲外かどうかを判定します。
	/// </summary>
	/// <returns>不正または範囲外の数値入力がある場合は <c>true</c>。</returns>
	private bool IsInvalidUnsavedNumberInput() {
		if (this.ValueType != CustomPropertyValueType.Number || !this.HasUnsavedText()) {
			return false;
		}
		var text = (this.Text.Value ?? string.Empty).Trim();
		if (text.Length == 0) {
			return false;
		}
		return !CustomPropertyValueText.TryParseNumber(text, out var number)
			|| !this._detail.Definition.IsInRange(number);
	}

	/// <summary>
	/// 保存していない入力があるかどうかを返します。前後の空白の違いは無視します。
	/// </summary>
	/// <returns>保存していない入力がある場合は <c>true</c></returns>
	private bool HasUnsavedText() {
		return this.ShowsTextInput && (this.Text.Value ?? string.Empty).Trim() != this._shownText.Trim();
	}

	/// <summary>
	/// 入力された文字を値にします。値にできない場合は理由を表示します。
	/// </summary>
	/// <param name="text">入力された文字</param>
	/// <returns>値。値にできない場合は <c>null</c></returns>
	private CustomPropertyValue? CreateValue(string text) {
		if (this.ValueType == CustomPropertyValueType.Text) {
			return CustomPropertyValue.FromText(text);
		}
		if (!CustomPropertyValueText.TryParseNumber(text, out var number)) {
			this.Message.Value = this._stringProvider.GetString("Details_CustomProperty_NotNumberError");
			return null;
		}
		if (!this._detail.Definition.IsInRange(number)) {
			this.Message.Value = this._stringProvider.GetString("Details_CustomProperty_RangeError", this.CreateRangeText());
			return null;
		}
		return CustomPropertyValue.FromNumber(number);
	}

	/// <summary>
	/// 値を保存します。複数の値を入れられる場合は足し、そうでない場合は置き換えます。
	/// </summary>
	/// <param name="value">保存する値</param>
	private void Save(CustomPropertyValue value) {
		var task = this.IsArray
			? this._editor.AddAsync(this._mediaItemIds, this.Id, value)
			: this._editor.SetAsync(this._mediaItemIds, this.Id, value);
		this._lastSaveTask = task;
		if (!this.IsArray) {
			this._searchableValue = value;
			this.CanSearch.Value = true;
			this.SearchCommand.ChangeCanExecute(true);
		}
		task.ReportFailure();
	}

	/// <summary>
	/// 選んだ日付を保存します。日付の選択を解除した場合は、値を外します。
	/// </summary>
	/// <param name="date">選んだ日付</param>
	private void SaveDate(DateTimeOffset? date) {
		if (date is { } selected) {
			this.Save(CustomPropertyValue.FromDate(DateOnly.FromDateTime(selected.DateTime)));
		} else if (!this.IsArray) {
			this.Clear();
		}
	}

	/// <summary>
	/// 押したはい・いいえのボタンを保存します。押してあるボタンをもう一度押した場合は、値を外します。
	/// </summary>
	/// <param name="value">押したボタンの値</param>
	/// <param name="isChecked">押した状態になったかどうか</param>
	private void SaveBoolean(bool value, bool isChecked) {
		if (isChecked) {
			this.Save(CustomPropertyValue.FromBoolean(value));
		} else {
			this._setKeepsVisible(this.Id, true);
			this._searchableValue = null;
			this.CanSearch.Value = false;
			this.SearchCommand.ChangeCanExecute(false);
			var task = this._editor.ClearAsync(this._mediaItemIds, this.Id);
			this._lastSaveTask = task;
			task.ReportFailure();
		}
	}

	/// <summary>
	/// 選択中のファイルから値をすべて外し、入力欄を隠します。いつも入力欄を表示するプロパティでは、空の入力欄を残します。
	/// </summary>
	private void Clear() {
		if (this.ShowsTextInput) {
			// 保存していない入力は、値を読み直しても残る。値と一緒に消すため、先に空にする
			this._shownText = string.Empty;
			this.Text.Value = string.Empty;
			this.Message.Value = string.Empty;
		}
		this.HasInputError.Value = false;
		this.HasInvalidInput.Value = false;
		this._setKeepsVisible(this.Id, false);
		this._searchableValue = null;
		this.CanSearch.Value = false;
		this.SearchCommand.ChangeCanExecute(false);
		var task = this._editor.ClearAsync(this._mediaItemIds, this.Id);
		this._lastSaveTask = task;
		task.ReportFailure();
	}

	/// <summary>
	/// 未保存の入力があれば確定し、保存が終わってから現在の値で検索します。
	/// </summary>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外して検索する</param>
	/// <param name="ct">キャンセルトークン</param>
	/// <returns>検索の開始処理を表すタスク</returns>
	private async Task SearchAsync(SearchConditionRowTarget? addTo, CancellationToken ct) {
		if (this.IsArray || this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		this.Commit();
		if (this.HasUnsavedText() || this._searchableValue is not { } value) {
			return;
		}
		if (!this._lastSaveTask.IsCompleted) {
			try {
				await this._lastSaveTask.WaitAsync(ct);
			} catch (Exception) {
				return;
			}
		}
		if (this.DisposeState == DisposeState.NotDisposed) {
			this._search(value, addTo);
		}
	}

	/// <summary>
	/// 入力欄を、選択中のファイルの値に合わせます。複数の値を入れられる場合は、次の値を入れられるよう空にします。
	/// </summary>
	/// <param name="keepsInput">保存していない入力を残すかどうか</param>
	private void ShowInput(bool keepsInput) {
		var value = !this.IsArray && this._detail is { IsMixed: false, Values: [var single] } ? single.Value : null;
		if (this.ShowsTextInput && !keepsInput) {
			this._shownText = value is null ? string.Empty : CustomPropertyValueText.Format(this._detail.Definition, value, this._stringProvider);
			this.Text.Value = this._shownText;
		}
		if (this.ShowsDateInput) {
			// 保存した日付と別の日にならないよう、この PC のその日の時差で渡す
			this.SelectedDate.Value = value?.Date is { } date ? new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local)) : null;
		}
		if (this.ShowsBooleanInput) {
			this.IsYes.Value = value?.Boolean == true;
			this.IsNo.Value = value?.Boolean == false;
		}
		if (this.ShowsChoiceInput) {
			IReadOnlyList<CustomPropertyChoiceDefinition> choices = this.IsArray
				? [.. this._detail.Definition.Choices.Where(x => !this._detail.Values.Any(y => y.Value.ChoiceId == x.Id && y.Count == this._detail.FileCount))]
				: this._detail.Definition.Choices;
			if (!choices.SequenceEqual(this.Choices.Value)) {
				this.Choices.Value = choices;
			}
			this.SelectedChoice.Value = value is null ? null : this.Choices.Value.FirstOrDefault(x => x.Id == value.ChoiceId);
		}
	}

	/// <summary>
	/// 入力欄が空のときに出す案内を作ります。
	/// </summary>
	/// <returns>案内</returns>
	private string CreatePlaceholderText() {
		if (this.IsArray) {
			return this._detail.FileCount > 1
				? this._stringProvider.GetPluralString(
					"Details_CustomProperty_AddToFilesPlaceholder",
					this._detail.FileCount,
					this._detail.FileCount.ToString("N0", CultureInfo.CurrentCulture))
				: this._stringProvider.GetString("Details_CustomProperty_AddPlaceholderFormat", this._detail.Definition.Name);
		}
		if (this._detail.IsMixed) {
			return this._stringProvider.GetString("Details_CustomProperty_MixedPlaceholder");
		}
		return this.ValueType switch {
			CustomPropertyValueType.Date => this._stringProvider.GetString("Details_CustomProperty_DatePlaceholder"),
			CustomPropertyValueType.Choice => this._stringProvider.GetString("Details_CustomProperty_SelectPlaceholderFormat", this._detail.Definition.Name),
			_ => this._stringProvider.GetString("Details_CustomProperty_InputPlaceholderFormat", this._detail.Definition.Name),
		};
	}

	/// <summary>
	/// 入っている値 1 つの ViewModel を作ります。
	/// </summary>
	/// <param name="value">値と、その値が入ったファイルの件数</param>
	/// <returns>値の ViewModel</returns>
	private CustomPropertyChipViewModel CreateChip(ValueCountPair<CustomPropertyValue> value) {
		var text = CustomPropertyValueText.Format(this._detail.Definition, value.Value, this._stringProvider);
		return new CustomPropertyChipViewModel(
			text,
			value.Count,
			this._detail.FileCount,
			this._stringProvider,
			addTo => this._search(value.Value, addTo),
			() => this._copy(text),
			() => {
				// 最後の値を外しても、続けて別の値を入れられるように入力欄を残す
				this._setKeepsVisible(this.Id, true);
				this._editor.RemoveAsync(this._mediaItemIds, this.Id, value.Value).ReportFailure();
			});
	}

	/// <summary>
	/// ファイルによって値が違うときの、値ごとの件数を作ります。値の種類が多い場合は、件数の多いものだけを並べます。
	/// </summary>
	/// <returns>値ごとの件数。複数の値を入れられる場合や、値がそろっている場合は空</returns>
	private List<FilePropertyBreakdownItem> CreateBreakdown() {
		if (this.IsArray || !this._detail.IsMixed) {
			return [];
		}
		var values = this._detail.Values;
		var shownValues = values.Count <= FilePropertyListBuilder.MaxBreakdownKinds + 1
			? values
			: [.. values.OrderByDescending(x => x.Count).Take(FilePropertyListBuilder.MaxBreakdownKinds)];
		var rows = shownValues
			.Select(x => this.CreateBreakdownItem(
				CustomPropertyValueText.Format(this._detail.Definition, x.Value, this._stringProvider),
				x.Count,
				isValue: true,
				() => this._createSearchCondition(x.Value) is { } condition ? [condition] : []))
			.ToList();
		if (shownValues.Count < values.Count) {
			rows.Add(this.CreateBreakdownItem(
				this._stringProvider.GetString("Details_Summary_OtherKindsFormat", (values.Count - shownValues.Count).ToString("N0", CultureInfo.CurrentCulture)),
				values.Sum(x => x.Count) - shownValues.Sum(x => x.Count),
				isValue: false));
		}
		if (this._detail.EmptyFileCount > 0) {
			rows.Add(this.CreateBreakdownItem(this._stringProvider.GetString("Details_CustomProperty_NoValue"), this._detail.EmptyFileCount, isValue: false));
		}
		return rows;
	}

	/// <summary>
	/// 値ごとの件数の 1 行を作ります。
	/// </summary>
	/// <param name="label">値または見出し</param>
	/// <param name="count">件数</param>
	/// <param name="isValue">値の行かどうか</param>
	/// <param name="createSearchConditions">この行の値で検索条件を作る関数</param>
	/// <returns>1 行分の表示</returns>
	private FilePropertyBreakdownItem CreateBreakdownItem(
		string label,
		int count,
		bool isValue,
		Func<IReadOnlyList<ISearchCondition>>? createSearchConditions = null) {
		return new(label, this._stringProvider.GetPluralString("Common_ItemCountFormat", count, count.ToString("N0", CultureInfo.CurrentCulture))) {
			IsValue = isValue,
			CreateSearchConditions = createSearchConditions,
		};
	}

	/// <summary>
	/// 範囲をあとから狭めたために範囲の外になった値があるときの説明を作ります。
	/// </summary>
	/// <returns>説明。範囲の外の値がなければ空文字</returns>
	private string CreateRangeWarning() {
		return this.ValueType == CustomPropertyValueType.Number && this._detail.Values.Any(x => x.Value.Number is { } number && !this._detail.Definition.IsInRange(number))
			? this._stringProvider.GetString("Details_CustomProperty_OutOfRangeWarning", this.CreateRangeText())
			: string.Empty;
	}

	/// <summary>
	/// 入れられる数値の範囲の表示を作ります。
	/// </summary>
	/// <returns>範囲の表示</returns>
	private string CreateRangeText() {
		return this._detail.Definition switch {
			{ MinValue: { } min, MaxValue: { } max } => this._stringProvider.GetString("Details_Summary_RangeFormat", CustomPropertyValueText.FormatNumber(min), CustomPropertyValueText.FormatNumber(max)),
			{ MinValue: { } min } => this._stringProvider.GetString("Details_CustomProperty_MinOnlyFormat", CustomPropertyValueText.FormatNumber(min)),
			{ MaxValue: { } max } => this._stringProvider.GetString("Details_CustomProperty_MaxOnlyFormat", CustomPropertyValueText.FormatNumber(max)),
			_ => string.Empty,
		};
	}
}