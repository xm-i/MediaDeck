using System.Globalization;
using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Core.Models.CustomProperties;

namespace MediaDeck.ViewModels.CustomProperties;

/// <summary>
/// カスタムプロパティ管理画面の、プロパティ 1 つの ViewModel。左の一覧の行と、右の設定の両方に使います。
/// </summary>
public class CustomPropertyEditorViewModel : ViewModelBase {
	private readonly CustomPropertiesManager _manager;
	private readonly IStringProvider _stringProvider;
	private readonly ObservableList<CustomPropertyChoiceEditorViewModel> _choices = [];
	private readonly Subject<Func<Task>> _operations;
	private CustomPropertyDefinition _definition;
	private CustomPropertyUsage? _usage;
	private bool _isShowingSavedValues;
	private bool _isAddingChoice;

	/// <summary>
	/// <see cref="CustomPropertyEditorViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="definition">カスタムプロパティの設定</param>
	/// <param name="typeOptions">値の種類の選択肢。画面で共有する 1 つの一覧を渡す</param>
	/// <param name="manager">カスタムプロパティの設定の管理</param>
	/// <param name="stringProvider">文字列プロバイダー</param>
	/// <param name="move">並び順を 1 つ動かす処理（上は -1、下は 1）</param>
	public CustomPropertyEditorViewModel(
		CustomPropertyDefinition definition,
		IReadOnlyList<CustomPropertyTypeOption> typeOptions,
		CustomPropertiesManager manager,
		IStringProvider stringProvider,
		Action<CustomPropertyEditorViewModel, int> move) {
		ArgumentNullException.ThrowIfNull(definition);
		this._definition = definition;
		this._manager = manager;
		this._stringProvider = stringProvider;
		this.Id = definition.Id;
		this.TypeOptions = typeOptions;

		this.Name = new CustomPropertyNameEditViewModel(
			definition.Name,
			stringProvider,
			x => manager.ValidateName(x, definition.Id),
			x => manager.RenameAsync(definition.Id, x)).AddTo(this.CompositeDisposable);
		this.DisplayName = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SummaryText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IconGlyph = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.SelectedType = new BindableReactiveProperty<CustomPropertyTypeOption?>().AddTo(this.CompositeDisposable);
		this.CanChangeType = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.TypeNote = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.ShowsIsArray = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsArray = new BindableReactiveProperty<bool>(definition.IsArray).AddTo(this.CompositeDisposable);
		this.CanChangeIsArray = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.IsArrayNote = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.ShowsRange = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.MinText = new BindableReactiveProperty<string>(FormatLimit(definition.MinValue)).AddTo(this.CompositeDisposable);
		this.MaxText = new BindableReactiveProperty<string>(FormatLimit(definition.MaxValue)).AddTo(this.CompositeDisposable);
		this.RangeError = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.HasRangeError = this.RangeError.Select(x => x.Length > 0).ToBindableReactiveProperty(false).AddTo(this.CompositeDisposable);
		this.ShowsChoices = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.UsageText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.AvailableMediaTypes = this.CreateMediaTypes(IsAvailable);
		this.InputMediaTypes = this.CreateMediaTypes(AlwaysShowsInput);
		this.Choices = this._choices.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current).AddTo(this.CompositeDisposable);
		Disposable.Create(this.DisposeChoices).AddTo(this.CompositeDisposable);

		this.MoveUpCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.MoveUpCommand.Subscribe(_ => move(this, -1)).AddTo(this.CompositeDisposable);
		this.MoveDownCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.MoveDownCommand.Subscribe(_ => move(this, 1)).AddTo(this.CompositeDisposable);
		this.AddChoiceCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.AddChoiceCommand
			.SubscribeAwait(async (_, _) => await this.AddChoiceAsync(), AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);

		this._operations = new Subject<Func<Task>>().AddTo(this.CompositeDisposable);
		this._operations
			.SubscribeAwait(async (operation, _) => await operation(), AwaitOperation.Sequential)
			.AddTo(this.CompositeDisposable);

		this.Update(definition);

		this.SelectedType
			.Where(x => x is not null && x.ValueType != this._definition.ValueType)
			.Subscribe(x => this._operations.OnNext(() => this.SaveTypeAsync(x!.ValueType)))
			.AddTo(this.CompositeDisposable);
		this.IsArray
			.Where(x => x != this._definition.IsArray)
			.Subscribe(x => this._operations.OnNext(() => this.SaveIsArrayAsync(x)))
			.AddTo(this.CompositeDisposable);
		this.SaveMediaTypesOnChange(this.AvailableMediaTypes, IsAvailable, manager.SetAvailableMediaTypeAsync);
		this.SaveMediaTypesOnChange(this.InputMediaTypes, AlwaysShowsInput, manager.SetInputMediaTypeAsync);
		// 値を入れられない種類では、入力欄をいつも表示する設定は効かないので選べなくする。戻したときのために、選んだ内容は残す
		foreach (var (available, input) in this.AvailableMediaTypes.Zip(this.InputMediaTypes)) {
			available.IsSelected.Subscribe(x => input.IsEnabled.Value = x).AddTo(this.CompositeDisposable);
		}
		this.MinText.Skip(1)
			.Merge(this.MaxText.Skip(1))
			.Where(_ => !this._isShowingSavedValues)
			.Subscribe(_ => this._operations.OnNext(this.SaveRangeAsync))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// カスタムプロパティIDを取得します。
	/// </summary>
	public int Id {
		get;
	}

	/// <summary>
	/// 名前の入力欄を取得します。
	/// </summary>
	public CustomPropertyNameEditViewModel Name {
		get;
	}

	/// <summary>
	/// 一覧に出す、保存されている名前を取得します。
	/// </summary>
	public BindableReactiveProperty<string> DisplayName {
		get;
	}

	/// <summary>
	/// 一覧に出す、値の種類の説明を取得します。
	/// </summary>
	public BindableReactiveProperty<string> SummaryText {
		get;
	}

	/// <summary>
	/// 値の種類のアイコンを取得します。
	/// </summary>
	public BindableReactiveProperty<string> IconGlyph {
		get;
	}

	/// <summary>
	/// 選べる値の種類を取得します。
	/// </summary>
	public IReadOnlyList<CustomPropertyTypeOption> TypeOptions {
		get;
	}

	/// <summary>
	/// 選んでいる値の種類を取得します。
	/// </summary>
	public BindableReactiveProperty<CustomPropertyTypeOption?> SelectedType {
		get;
	}

	/// <summary>
	/// 値の種類を変えられるかどうかを取得します。値の入ったファイルがあるかを調べ終わるまでは変えられません。
	/// </summary>
	public BindableReactiveProperty<bool> CanChangeType {
		get;
	}

	/// <summary>
	/// 値の種類の横に出す説明を取得します。
	/// </summary>
	public BindableReactiveProperty<string> TypeNote {
		get;
	}

	/// <summary>
	/// 複数の値を入れられるかの設定を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowsIsArray {
		get;
	}

	/// <summary>
	/// 1 つのファイルに複数の値を入れられるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsArray {
		get;
	}

	/// <summary>
	/// 複数の値を入れられるかの設定を変えられるかどうかを取得します。2 つ以上の値が入ったファイルがある間は、オフにできません。
	/// </summary>
	public BindableReactiveProperty<bool> CanChangeIsArray {
		get;
	}

	/// <summary>
	/// 複数の値を入れられるかの設定の横に出す説明を取得します。
	/// </summary>
	public BindableReactiveProperty<string> IsArrayNote {
		get;
	}

	/// <summary>
	/// 数値の範囲の設定を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowsRange {
		get;
	}

	/// <summary>
	/// 最小の入力欄の内容を取得します。空の場合は制限しません。
	/// </summary>
	public BindableReactiveProperty<string> MinText {
		get;
	}

	/// <summary>
	/// 最大の入力欄の内容を取得します。空の場合は制限しません。
	/// </summary>
	public BindableReactiveProperty<string> MaxText {
		get;
	}

	/// <summary>
	/// 範囲を保存できない理由を取得します。保存できる場合は空文字です。
	/// </summary>
	public BindableReactiveProperty<string> RangeError {
		get;
	}

	/// <summary>
	/// 保存できない範囲が入力されているかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasRangeError {
		get;
	}

	/// <summary>
	/// 値を入れられるメディアの種類を取得します。
	/// </summary>
	public IReadOnlyList<CustomPropertyMediaTypeViewModel> AvailableMediaTypes {
		get;
	}

	/// <summary>
	/// 値がなくても入力欄を表示するメディアの種類を取得します。値を入れられない種類は選べません。
	/// </summary>
	public IReadOnlyList<CustomPropertyMediaTypeViewModel> InputMediaTypes {
		get;
	}

	/// <summary>
	/// 選択肢の設定を表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowsChoices {
		get;
	}

	/// <summary>
	/// 選択肢を取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<CustomPropertyChoiceEditorViewModel> Choices {
		get;
	}

	/// <summary>
	/// 値の入ったファイルの件数の説明を取得します。まだ数えていない間は空文字です。
	/// </summary>
	public BindableReactiveProperty<string> UsageText {
		get;
	}

	/// <summary>
	/// 一覧で 1 つ上へ移すコマンドを取得します。
	/// </summary>
	public ReactiveCommand MoveUpCommand {
		get;
	}

	/// <summary>
	/// 一覧で 1 つ下へ移すコマンドを取得します。
	/// </summary>
	public ReactiveCommand MoveDownCommand {
		get;
	}

	/// <summary>
	/// 選択肢を追加するコマンドを取得します。
	/// </summary>
	public ReactiveCommand AddChoiceCommand {
		get;
	}

	/// <summary>
	/// 保存されている設定に表示を合わせます。
	/// </summary>
	/// <param name="definition">保存されている設定</param>
	public void Update(CustomPropertyDefinition definition) {
		ArgumentNullException.ThrowIfNull(definition);
		this._definition = definition;
		this.Name.Refresh(definition.Name);
		this.DisplayName.Value = definition.Name;
		this.SummaryText.Value = CustomPropertyTypeDisplay.GetSummary(definition, this._stringProvider);
		this.IconGlyph.Value = CustomPropertyTypeDisplay.GetIconGlyph(definition.ValueType);
		this.ShowsIsArray.Value = CustomPropertyDefinition.CanBeArray(definition.ValueType);
		this.ShowsRange.Value = definition.ValueType == CustomPropertyValueType.Number;
		this.ShowsChoices.Value = definition.ValueType == CustomPropertyValueType.Choice;
		this.ShowSavedValues();

		var removedChoices = this._choices.SyncWith(
			definition.Choices,
			(vm, choice) => vm.Id == choice.Id,
			choice => new CustomPropertyChoiceEditorViewModel(definition.Id, choice, this._manager, this._stringProvider, this.MoveChoiceBy) { IsNew = this._isAddingChoice },
			(vm, choice) => vm.Name.Refresh(choice.Name));
		foreach (var choice in removedChoices) {
			choice.Dispose();
		}
		foreach (var (index, choice) in this._choices.Index()) {
			choice.UpdatePosition(index, this._choices.Count);
		}
		this.ShowUsage();
	}

	/// <summary>
	/// 一覧での位置に合わせて、上下に移せるかどうかを更新します。
	/// </summary>
	/// <param name="index">位置</param>
	/// <param name="count">プロパティの数</param>
	public void UpdatePosition(int index, int count) {
		this.MoveUpCommand.ChangeCanExecute(index > 0);
		this.MoveDownCommand.ChangeCanExecute(index < count - 1);
	}

	/// <summary>
	/// 値の入ったファイルの件数を数え直して表示します。
	/// </summary>
	/// <param name="cancellationToken">キャンセルトークン</param>
	/// <returns>数え終わると完了するタスク</returns>
	public async Task RefreshUsageAsync(CancellationToken cancellationToken = default) {
		var usage = await this._manager.GetUsageAsync(this.Id, cancellationToken);
		// 数えている間に、画面が閉じられたりプロパティが削除されたりすることがある
		if (cancellationToken.IsCancellationRequested || this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		this._usage = usage;
		this.ShowUsage();
	}

	/// <summary>
	/// まだ保存していない入力があれば保存します。
	/// </summary>
	/// <returns>保存が終わると完了するタスク</returns>
	public async Task CommitAsync() {
		await this.Name.CommitAsync();
		foreach (var choice in this._choices.ToArray()) {
			await choice.Name.CommitAsync();
		}
		await this.SaveRangeAsync();
	}

	/// <summary>
	/// 選択肢を並び替えます。
	/// </summary>
	/// <param name="oldIndex">今の位置</param>
	/// <param name="newIndex">新しい位置</param>
	public void MoveChoice(int oldIndex, int newIndex) {
		if (oldIndex >= 0 && oldIndex < this._choices.Count) {
			var choiceId = this._choices[oldIndex].Id;
			this._operations.OnNext(() => this._manager.MoveChoiceAsync(this.Id, choiceId, newIndex));
		}
	}

	/// <summary>
	/// 選択肢を削除します。選んだファイルからも外れます。
	/// </summary>
	/// <param name="choice">削除する選択肢</param>
	/// <returns>削除が終わると完了するタスク</returns>
	public Task DeleteChoiceAsync(CustomPropertyChoiceEditorViewModel choice) {
		ArgumentNullException.ThrowIfNull(choice);
		return this._manager.DeleteChoiceAsync(choice.Id);
	}

	/// <summary>
	/// プロパティを削除してよいかを確認する文章を作ります。値の入ったファイルの件数は、そのつど数え直します。
	/// </summary>
	/// <returns>確認する文章</returns>
	public async Task<string> CreateDeleteMessageAsync() {
		var count = (await this._manager.GetUsageAsync(this.Id)).FileCount;
		return count == 0
			? this._stringProvider.GetString("CustomPropertyManager_DeleteUnusedConfirmation_Content")
			: this._stringProvider.GetPluralString("CustomPropertyManager_DeletePropertyConfirmation_Content", count, count.ToString("N0", CultureInfo.CurrentCulture));
	}

	/// <summary>
	/// 選択肢を削除してよいかを確認する文章を作ります。選んだファイルの件数は、そのつど数え直します。
	/// </summary>
	/// <param name="choice">削除する選択肢</param>
	/// <returns>確認する文章</returns>
	public async Task<string> CreateDeleteChoiceMessageAsync(CustomPropertyChoiceEditorViewModel choice) {
		ArgumentNullException.ThrowIfNull(choice);
		var count = (await this._manager.GetUsageAsync(this.Id)).ChoiceFileCounts.GetValueOrDefault(choice.Id);
		return count == 0
			? this._stringProvider.GetString("CustomPropertyManager_DeleteUnusedConfirmation_Content")
			: this._stringProvider.GetPluralString(
				"CustomPropertyManager_DeleteChoiceConfirmation_Content",
				count,
				count.ToString("N0", CultureInfo.CurrentCulture),
				this.GetSavedChoiceName(choice));
	}

	/// <summary>
	/// 保存されている選択肢の名前を取得します。入力中の名前は、保存されていないことがあります。
	/// </summary>
	/// <param name="choice">選択肢</param>
	/// <returns>選択肢の名前</returns>
	public string GetSavedChoiceName(CustomPropertyChoiceEditorViewModel choice) {
		ArgumentNullException.ThrowIfNull(choice);
		return this._definition.FindChoice(choice.Id)?.Name ?? string.Empty;
	}

	/// <summary>
	/// スクリーンリーダーが読み上げる名前を返します。
	/// </summary>
	/// <returns>プロパティの名前</returns>
	public override string ToString() {
		return this.DisplayName.Value;
	}

	/// <summary>
	/// 範囲の制限を、入力欄に出す文字にします。
	/// </summary>
	/// <param name="limit">制限。制限しない場合は <c>null</c></param>
	/// <returns>入力欄に出す文字</returns>
	private static string FormatLimit(double? limit) {
		return limit is { } value ? CustomPropertyValueText.FormatNumber(value) : string.Empty;
	}

	/// <summary>
	/// 入力欄の文字を、範囲の制限として読みます。
	/// </summary>
	/// <param name="text">入力欄の文字</param>
	/// <param name="limit">読み取った制限。空欄の場合は <c>null</c></param>
	/// <returns>空欄か、数値として読めた場合は <c>true</c></returns>
	private static bool TryParseLimit(string text, out double? limit) {
		limit = null;
		if (string.IsNullOrWhiteSpace(text)) {
			return true;
		}
		if (!CustomPropertyValueText.TryParseNumber(text, out var number)) {
			return false;
		}
		limit = number;
		return true;
	}

	/// <summary>
	/// 選択肢を 1 つ動かします。
	/// </summary>
	/// <param name="choice">動かす選択肢</param>
	/// <param name="offset">動かす数（上は -1、下は 1）</param>
	private void MoveChoiceBy(CustomPropertyChoiceEditorViewModel choice, int offset) {
		// 続けて押したときに 1 つずつ動くよう、位置は前の移動が終わってから調べる
		this._operations.OnNext(() => this._manager.MoveChoiceAsync(this.Id, choice.Id, this._choices.IndexOf(choice) + offset));
	}

	/// <summary>
	/// 選択肢を、仮の名前で末尾に追加します。
	/// </summary>
	/// <returns>追加が終わると完了するタスク</returns>
	private async Task AddChoiceAsync() {
		var name = CustomPropertiesManager.CreateUniqueName(
			this._stringProvider.GetString("CustomPropertyManager_NewChoiceName"),
			this._definition.Choices.Select(x => x.Name));
		this._isAddingChoice = true;
		try {
			await this._manager.AddChoiceAsync(this.Id, name);
		} finally {
			this._isAddingChoice = false;
		}
	}

	/// <summary>
	/// 値を入れられる種類として保存されているかどうかを判定します。
	/// </summary>
	/// <param name="definition">保存されている設定</param>
	/// <param name="mediaType">メディアの種類</param>
	/// <returns>値を入れられる場合は <c>true</c></returns>
	private static bool IsAvailable(CustomPropertyDefinition definition, MediaType mediaType) {
		return !CustomPropertyMediaTypeHelper.Includes(definition.UnavailableMediaTypes, mediaType);
	}

	/// <summary>
	/// 入力欄をいつも表示する種類として保存されているかどうかを判定します。値を入れられない種類でも、保存されている内容をそのまま返します。
	/// </summary>
	/// <param name="definition">保存されている設定</param>
	/// <param name="mediaType">メディアの種類</param>
	/// <returns>選ばれている場合は <c>true</c></returns>
	private static bool AlwaysShowsInput(CustomPropertyDefinition definition, MediaType mediaType) {
		return CustomPropertyMediaTypeHelper.Includes(definition.InputMediaTypes, mediaType);
	}

	/// <summary>
	/// 設定で選べるメディアの種類のチェックを作ります。
	/// </summary>
	/// <param name="isSelected">保存されている設定で選ばれているかどうかを判定する処理</param>
	/// <returns>種類ごとのチェック</returns>
	private CustomPropertyMediaTypeViewModel[] CreateMediaTypes(Func<CustomPropertyDefinition, MediaType, bool> isSelected) {
		return [
			.. CustomPropertyMediaTypeHelper.SelectableTypes.Select(x => new CustomPropertyMediaTypeViewModel(
				x,
				this._stringProvider.GetString($"Group_MediaType_{x}"),
				isSelected(this._definition, x)).AddTo(this.CompositeDisposable)),
		];
	}

	/// <summary>
	/// メディアの種類のチェックを変えたときに保存します。
	/// </summary>
	/// <param name="items">種類ごとのチェック</param>
	/// <param name="isSelected">保存されている設定で選ばれているかどうかを判定する処理</param>
	/// <param name="save">種類を 1 つ保存する処理</param>
	private void SaveMediaTypesOnChange(
		IReadOnlyList<CustomPropertyMediaTypeViewModel> items,
		Func<CustomPropertyDefinition, MediaType, bool> isSelected,
		Func<int, MediaType, bool, Task<bool>> save) {
		foreach (var item in items) {
			item.IsSelected
				.Where(x => x != isSelected(this._definition, item.MediaType))
				.Subscribe(x => this._operations.OnNext(() => save(this.Id, item.MediaType, x)))
				.AddTo(this.CompositeDisposable);
		}
	}

	/// <summary>
	/// 値の種類を保存します。変えられなかった場合は、表示を元に戻します。
	/// </summary>
	/// <param name="valueType">新しい種類</param>
	/// <returns>保存が終わると完了するタスク</returns>
	private async Task SaveTypeAsync(CustomPropertyValueType valueType) {
		if (!await this._manager.SetValueTypeAsync(this.Id, valueType)) {
			this.ShowSavedValues();
			await this.RefreshUsageAsync();
		}
	}

	/// <summary>
	/// 複数の値を入れられるかを保存します。変えられなかった場合は、表示を元に戻します。
	/// </summary>
	/// <param name="isArray">複数の値を入れられるか否か</param>
	/// <returns>保存が終わると完了するタスク</returns>
	private async Task SaveIsArrayAsync(bool isArray) {
		if (!await this._manager.SetIsArrayAsync(this.Id, isArray)) {
			this.ShowSavedValues();
			await this.RefreshUsageAsync();
		}
	}

	/// <summary>
	/// 入力された範囲を保存します。数値でない文字や、最小と最大が逆の場合は保存しません。
	/// </summary>
	/// <returns>保存が終わると完了するタスク</returns>
	private async Task SaveRangeAsync() {
		if (this.DisposeState != DisposeState.NotDisposed) {
			return;
		}
		if (!TryParseLimit(this.MinText.Value, out var minValue) || !TryParseLimit(this.MaxText.Value, out var maxValue)) {
			this.RangeError.Value = this._stringProvider.GetString("CustomPropertyManager_RangeNotNumberError");
			return;
		}
		if (minValue > maxValue) {
			this.RangeError.Value = this._stringProvider.GetString("CustomPropertyManager_RangeReversedError");
			return;
		}
		this.RangeError.Value = string.Empty;
		if (Nullable.Equals(minValue, this._definition.MinValue) && Nullable.Equals(maxValue, this._definition.MaxValue)) {
			this.ShowSavedValues();
			return;
		}
		await this._manager.SetRangeAsync(this.Id, minValue, maxValue);
	}

	/// <summary>
	/// 値の種類、複数の値を入れられるか、値を入れられる種類、入力欄をいつも表示する種類、範囲の表示を、保存されている設定に合わせます。
	/// </summary>
	private void ShowSavedValues() {
		this.SelectedType.Value = this.TypeOptions.First(x => x.ValueType == this._definition.ValueType);
		this.IsArray.Value = this._definition.IsArray;
		foreach (var item in this.AvailableMediaTypes) {
			item.IsSelected.Value = IsAvailable(this._definition, item.MediaType);
		}
		foreach (var item in this.InputMediaTypes) {
			item.IsSelected.Value = AlwaysShowsInput(this._definition, item.MediaType);
		}
		// 保存できない範囲を入力している間は、直せるように入力を残す
		if (!this.HasRangeError.Value) {
			this._isShowingSavedValues = true;
			this.MinText.Value = FormatLimit(this._definition.MinValue);
			this.MaxText.Value = FormatLimit(this._definition.MaxValue);
			this._isShowingSavedValues = false;
		}
	}

	/// <summary>
	/// 値の入ったファイルの件数と、それによって変えられなくなる設定を表示します。
	/// </summary>
	private void ShowUsage() {
		var multipleCount = this._definition.IsArray ? this._usage?.MultipleValueFileCount ?? 0 : 0;
		this.CanChangeType.Value = this._usage is { FileCount: 0 };
		this.CanChangeIsArray.Value = this._usage is not null && multipleCount == 0;
		this.TypeNote.Value = this._usage is { FileCount: > 0 and var fileCount }
			? this._stringProvider.GetPluralString("CustomPropertyManager_TypeLockedNote", fileCount, fileCount.ToString("N0", CultureInfo.CurrentCulture))
			: this._stringProvider.GetString("CustomPropertyManager_TypeNote");
		this.IsArrayNote.Value = multipleCount > 0
			? this._stringProvider.GetPluralString("CustomPropertyManager_IsArrayLockedNote", multipleCount, multipleCount.ToString("N0", CultureInfo.CurrentCulture))
			: this._stringProvider.GetString("CustomPropertyManager_IsArrayNote");
		if (this._usage is not { } usage) {
			return;
		}
		this.UsageText.Value = usage.FileCount == 0
			? this._stringProvider.GetString("CustomPropertyManager_NoUsage")
			: this._stringProvider.GetPluralString("CustomPropertyManager_UsageFormat", usage.FileCount, usage.FileCount.ToString("N0", CultureInfo.CurrentCulture));
		foreach (var choice in this._choices) {
			choice.UpdateCount(usage.ChoiceFileCounts.GetValueOrDefault(choice.Id));
		}
	}

	/// <summary>
	/// 選択肢の ViewModel を破棄します。
	/// </summary>
	private void DisposeChoices() {
		foreach (var choice in this._choices) {
			choice.Dispose();
		}
	}
}