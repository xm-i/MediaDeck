using System.Collections.Generic;
using MediaDeck.Common.Base;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Base.ViewModels;

/// <summary>
/// 外部プログラムを追加・編集するダイアログの ViewModel。
/// 入力中の内容は下書きとして持ち、<see cref="Save"/> を呼ぶまで元の設定を変えない。
/// </summary>
/// <param name="executionConfig">実行設定モデル。</param>
/// <param name="filePickerService">ファイル選択サービス。</param>
/// <param name="stringProvider">文字列プロバイダー。</param>
[Inject(InjectServiceLifetime.Transient)]
public class DefaultExecutionProgramConfigViewModel(ExecutionConfigModel executionConfig, IFilePickerService filePickerService, IStringProvider stringProvider)
	: ViewModelBase, IExecutionProgramConfigViewModel {
	private static readonly string[] _executableFileTypes = [".exe", ".bat", ".cmd", ".com", "*"];

	/// <summary>
	/// パスを入れる前のプレビューで、プログラムの代わりに出す名前。
	/// </summary>
	private const string _sampleProgram = "program.exe";

	private DefaultExecutionProgramObjectModel? _model;

	/// <inheritdoc />
	public MediaType MediaType {
		get;
		private set;
	}

	/// <summary>
	/// ダイアログの題名。
	/// </summary>
	public string Title {
		get;
		private set;
	} = string.Empty;

	/// <summary>
	/// 開くアプリの決め方の選択肢（実行ファイルを指定するか、Windows の既定のアプリで開くか）。
	/// </summary>
	public IReadOnlyList<ExecutionTargetOption> Targets {
		get;
		private set;
	} = [];

	/// <summary>
	/// 位置を指定して開くときの引数を設定できるメディア種別かどうか。
	/// </summary>
	public bool SupportsPositionArgs {
		get;
		private set;
	}

	/// <summary>
	/// 通常の起動引数で使えるプレースホルダー。
	/// </summary>
	public IReadOnlyList<ArgumentPlaceholder> ArgsPlaceholders {
		get;
		private set;
	} = [];

	/// <summary>
	/// 位置指定の引数で案内するプレースホルダー。
	/// </summary>
	public IReadOnlyList<ArgumentPlaceholder> PositionArgsPlaceholders {
		get;
		private set;
	} = [];

	/// <summary>
	/// 位置指定の引数が、どの操作で使われるかの説明。
	/// </summary>
	public string PositionArgsDescription {
		get;
		private set;
	} = string.Empty;

	/// <summary>
	/// 代表的なアプリに合わせた引数。
	/// </summary>
	public IReadOnlyList<ArgumentPreset> Presets {
		get;
		private set;
	} = [];

	/// <summary>
	/// 代表的なアプリに合わせた引数があるかどうか。
	/// </summary>
	public bool HasPresets {
		get {
			return this.Presets.Count > 0;
		}
	}

	private BindableReactiveProperty<ExecutionTargetOption?>? _selectedTarget;
	/// <summary>
	/// 選択中の、開くアプリの決め方。画面が選択を外したときは一時的に <c>null</c> になる。
	/// </summary>
	public BindableReactiveProperty<ExecutionTargetOption?> SelectedTarget {
		get {
			return this._selectedTarget ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _usesWindowsDefaultApp;
	/// <summary>
	/// Windows の既定のアプリで開くかどうか。この場合、実行ファイルと起動引数の欄は使わないため、画面に出さない。
	/// </summary>
	public BindableReactiveProperty<bool> UsesWindowsDefaultApp {
		get {
			return this._usesWindowsDefaultApp ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<string>? _path;
	/// <summary>
	/// 実行ファイルのパス。
	/// </summary>
	public BindableReactiveProperty<string> Path {
		get {
			return this._path ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<string>? _name;
	/// <summary>
	/// 表示名。
	/// </summary>
	public BindableReactiveProperty<string> Name {
		get {
			return this._name ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<string>? _args;
	/// <summary>
	/// 通常の起動引数。
	/// </summary>
	public BindableReactiveProperty<string> Args {
		get {
			return this._args ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<string>? _positionArgs;
	/// <summary>
	/// 位置を指定して開くとき（動画の「サムネイルの位置から再生」、PDF・アーカイブの「サムネイルのページから表示」など）に使う起動引数。
	/// </summary>
	public BindableReactiveProperty<string> PositionArgs {
		get {
			return this._positionArgs ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _isDetailsExpanded;
	/// <summary>
	/// 詳細設定（起動引数）を開いているかどうか。引数が設定されている場合だけ、初めから開く。
	/// </summary>
	public BindableReactiveProperty<bool> IsDetailsExpanded {
		get {
			return this._isDetailsExpanded ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _isArgsMissingPath;
	/// <summary>
	/// 起動引数が設定されているのに <c>{path}</c> がないかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsArgsMissingPath {
		get {
			return this._isArgsMissingPath ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _isPositionArgsMissingPath;
	/// <summary>
	/// 位置指定の引数が設定されているのに <c>{path}</c> がないかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsPositionArgsMissingPath {
		get {
			return this._isPositionArgsMissingPath ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _hasHiddenArgsError;
	/// <summary>
	/// 閉じた詳細設定の中に、保存できない原因があるかどうか。閉じたままでは原因が見えないため、外に案内を出す。
	/// </summary>
	public BindableReactiveProperty<bool> HasHiddenArgsError {
		get {
			return this._hasHiddenArgsError ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<string>? _argsPreview;
	/// <summary>
	/// 見本のファイルをふつうに開くときのコマンド。引数に誤りがあるときは空文字列。
	/// </summary>
	public BindableReactiveProperty<string> ArgsPreview {
		get {
			return this._argsPreview ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<string>? _positionArgsPreview;
	/// <summary>
	/// 見本のファイルを、位置を指定して開くときのコマンド。引数が空のときと、誤りがあるときは空文字列。
	/// </summary>
	public BindableReactiveProperty<string> PositionArgsPreview {
		get {
			return this._positionArgsPreview ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _canSave;
	/// <summary>
	/// 保存できる内容になっているかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> CanSave {
		get {
			return this._canSave ?? throw this.CreateNotInitializedException();
		}
	}

	private ReactiveCommand? _browseFileCommand;
	/// <summary>
	/// 実行ファイルを選択するダイアログを開くコマンド。
	/// </summary>
	public ReactiveCommand BrowseFileCommand {
		get {
			return this._browseFileCommand ?? throw this.CreateNotInitializedException();
		}
	}

	/// <summary>
	/// 編集する設定の内容を下書きに読み込みます。まだ登録していない設定を渡すと、追加のダイアログになります。
	/// </summary>
	/// <param name="model">編集する設定。</param>
	public void Initialize(DefaultExecutionProgramObjectModel model) {
		this._model = model;
		this.MediaType = model.MediaType;
		this.SupportsPositionArgs = ExecutionArgumentGuide.SupportsPositionArgs(model.MediaType);
		this.ArgsPlaceholders = ExecutionArgumentGuide.GetPlaceholders(stringProvider);
		this.PositionArgsPlaceholders = ExecutionArgumentGuide.GetPositionPlaceholders(model.MediaType, stringProvider);
		this.PositionArgsDescription = stringProvider.GetString(
			"ExecutionProgramDialog_PositionArgsDescriptionFormat",
			ExecutionArgumentGuide.GetPositionMenuName(model.MediaType, stringProvider));
		this.Presets = ExecutionArgumentGuide.GetPresets(model.MediaType, stringProvider);

		var isNew = !executionConfig.ExecutionPrograms.Contains(model);
		this.Title = stringProvider.GetString(
			isNew ? "ExecutionProgramDialog_AddTitleFormat" : "ExecutionProgramDialog_EditTitleFormat",
			stringProvider.GetString($"Group_MediaType_{model.MediaType}"));

		// 以前の版で保存した設定では、値が null のことがある
		this._path = new BindableReactiveProperty<string>(model.Path.Value ?? string.Empty).AddTo(this.CompositeDisposable);
		this._name = new BindableReactiveProperty<string>(model.Name.Value ?? string.Empty).AddTo(this.CompositeDisposable);
		this._args = new BindableReactiveProperty<string>(model.Args.Value ?? string.Empty).AddTo(this.CompositeDisposable);
		this._positionArgs = new BindableReactiveProperty<string>(model.PositionArgs.Value ?? string.Empty).AddTo(this.CompositeDisposable);
		this._isDetailsExpanded = new BindableReactiveProperty<bool>(
			!string.IsNullOrWhiteSpace(model.Args.Value) || (this.SupportsPositionArgs && model.HasPositionArgs)).AddTo(this.CompositeDisposable);

		// Windows の既定のアプリで開く設定は、パスを空にして保存している
		this.InitializeTargets(usesWindowsDefaultApp: !isNew && !model.HasPath);
		this.InitializeValidation();
		this.InitializePreviews();
		this.InitializeBrowseFileCommand();
	}

	/// <summary>
	/// 代表的なアプリに合わせた引数を、入力欄に入れます。
	/// </summary>
	/// <param name="preset">入れる引数。</param>
	public void ApplyPreset(ArgumentPreset preset) {
		if (preset.Args is { } args) {
			this.Args.Value = args;
		}
		if (preset.PositionArgs is { } positionArgs) {
			this.PositionArgs.Value = positionArgs;
		}
	}

	/// <inheritdoc />
	public void Save() {
		var model = this._model ?? throw this.CreateNotInitializedException();
		SetIfChanged(model.Name, this.Name.Value.Trim());
		if (this.UsesWindowsDefaultApp.Value) {
			// 起動引数は使われず、画面にも出していないため、元の設定のまま変えない
			SetIfChanged(model.Path, string.Empty);
			return;
		}
		SetIfChanged(model.Path, NormalizePath(this.Path.Value));
		SetIfChanged(model.Args, this.Args.Value.Trim());
		if (this.SupportsPositionArgs) {
			SetIfChanged(model.PositionArgs, this.PositionArgs.Value.Trim());
		}
	}

	/// <summary>
	/// 入力欄の選択範囲を、プレースホルダーに置き換えます。前後の文字とくっついて読み取れなくならないように、必要なときだけ空白を挟みます。
	/// <c>--start=</c> のように値が続く書き方の直後では、空白を挟みません。
	/// </summary>
	/// <param name="text">入力欄の文字列。</param>
	/// <param name="selectionStart">選択範囲の先頭（何も選んでいなければカーソルの位置）。</param>
	/// <param name="selectionLength">選択範囲の長さ。</param>
	/// <param name="placeholder">入れるプレースホルダー。</param>
	/// <returns>置き換えたあとの文字列と、入れたプレースホルダーの直後の位置。</returns>
	public static (string Text, int CaretIndex) InsertPlaceholder(string text, int selectionStart, int selectionLength, string placeholder) {
		var start = Math.Clamp(selectionStart, 0, text.Length);
		var end = Math.Clamp(start + selectionLength, start, text.Length);
		var before = text[..start];
		var after = text[end..];
		if (before.Length > 0 && (char.IsLetterOrDigit(before[^1]) || before[^1] == '}')) {
			before += " ";
		}
		var caretIndex = before.Length + placeholder.Length;
		if (after.Length > 0 && (char.IsLetterOrDigit(after[0]) || after[0] is '{' or '-' or '/')) {
			after = " " + after;
		}
		return (before + placeholder + after, caretIndex);
	}

	/// <summary>
	/// 開くアプリの決め方の選択肢を用意します。
	/// </summary>
	/// <param name="usesWindowsDefaultApp">初めに「Windows の既定のアプリ」を選んでおくかどうか。</param>
	private void InitializeTargets(bool usesWindowsDefaultApp) {
		this.Targets = [
			new(false, stringProvider.GetString("ExecutionProgramDialog_TargetFile"), stringProvider.GetString("ExecutionProgramDialog_TargetFileDescription")),
			new(true, stringProvider.GetString("Execution_WindowsDefaultApp"), stringProvider.GetString("ExecutionProgramDialog_TargetWindowsDefaultAppDescription")),
		];
		this._selectedTarget = new BindableReactiveProperty<ExecutionTargetOption?>(this.Targets.First(x => x.UsesWindowsDefaultApp == usesWindowsDefaultApp)).AddTo(this.CompositeDisposable);
		// 画面側の選択が外れて null が届いても、選んでいたものを変えない
		this._usesWindowsDefaultApp = this._selectedTarget
			.Where(x => x is not null)
			.Select(x => x!.UsesWindowsDefaultApp)
			.ToBindableReactiveProperty(usesWindowsDefaultApp)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 保存できるかどうかの判定と、できない理由の表示を、入力に合わせて更新するようにします。
	/// </summary>
	private void InitializeValidation() {
		this._isArgsMissingPath = this.Args
			.Select(ArgumentPlaceholderResolver.IsMissingPathPlaceholder)
			.ToBindableReactiveProperty(ArgumentPlaceholderResolver.IsMissingPathPlaceholder(this.Args.Value))
			.AddTo(this.CompositeDisposable);
		// 位置指定の引数を使わない種別では、前に保存された引数が残っていても、直す欄がないためエラーにしない
		this._isPositionArgsMissingPath = this.PositionArgs
			.Select(x => this.SupportsPositionArgs && ArgumentPlaceholderResolver.IsMissingPathPlaceholder(x))
			.ToBindableReactiveProperty(this.SupportsPositionArgs && ArgumentPlaceholderResolver.IsMissingPathPlaceholder(this.PositionArgs.Value))
			.AddTo(this.CompositeDisposable);
		this._hasHiddenArgsError = this._isArgsMissingPath
			.CombineLatest(this._isPositionArgsMissingPath, this.IsDetailsExpanded, (isArgsInvalid, isPositionArgsInvalid, isExpanded) => (isArgsInvalid || isPositionArgsInvalid) && !isExpanded)
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
		this._canSave = this.Path
			.CombineLatest(
				this._isArgsMissingPath,
				this._isPositionArgsMissingPath,
				this.UsesWindowsDefaultApp,
				(path, isArgsInvalid, isPositionArgsInvalid, usesWindowsDefaultApp) => usesWindowsDefaultApp || (NormalizePath(path).Length > 0 && !isArgsInvalid && !isPositionArgsInvalid))
			.ToBindableReactiveProperty(false)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 実行するコマンドのプレビューを、入力に合わせて更新するようにします。
	/// </summary>
	private void InitializePreviews() {
		var samplePath = ExecutionArgumentGuide.GetSamplePath(this.MediaType);
		this._argsPreview = this.Path
			.CombineLatest(this.Args, (path, args) => ArgumentPlaceholderResolver.IsMissingPathPlaceholder(args)
				? string.Empty
				: CreatePreview(path, ArgumentPlaceholderResolver.Resolve(args, samplePath)))
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);

		var samplePosition = ExecutionArgumentGuide.GetSamplePosition(this.MediaType);
		this._positionArgsPreview = this.Path
			.CombineLatest(this.PositionArgs, (path, args) => samplePosition is not { } position || string.IsNullOrWhiteSpace(args) || ArgumentPlaceholderResolver.IsMissingPathPlaceholder(args)
				? string.Empty
				: CreatePreview(path, ArgumentPlaceholderResolver.Resolve(args, samplePath, position)))
			.ToBindableReactiveProperty(string.Empty)
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 実行ファイルを選ぶコマンドを作ります。表示名が空の場合は、選んだファイルの名前（拡張子なし）を入れます。
	/// </summary>
	private void InitializeBrowseFileCommand() {
		this._browseFileCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this._browseFileCommand.SubscribeAwait(async (_, _) => {
			try {
				var selectedPath = await filePickerService.PickFileAsync(_executableFileTypes);
				if (this.DisposeState != DisposeState.NotDisposed || string.IsNullOrWhiteSpace(selectedPath)) {
					return;
				}

				this.Path.Value = selectedPath;
				if (string.IsNullOrWhiteSpace(this.Name.Value)) {
					this.Name.Value = System.IO.Path.GetFileNameWithoutExtension(selectedPath);
				}
			} catch {
				// ダイアログ呼び出し失敗時にアプリを落とさないよう握りつぶす
			}
		}, AwaitOperation.Drop).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 入力されたパスから、前後の空白と引用符を取り除きます。エクスプローラーの「パスのコピー」は、引用符付きでコピーするためです。
	/// </summary>
	/// <param name="path">入力されたパス。</param>
	/// <returns>整えたパス。</returns>
	private static string NormalizePath(string path) {
		return path.Trim().Trim('"').Trim();
	}

	/// <summary>
	/// 内容が変わったときだけ、設定を書き換えます。未設定（<c>null</c>）と空欄は同じとみなします。
	/// </summary>
	/// <param name="property">書き換える設定。</param>
	/// <param name="value">新しい値。</param>
	private static void SetIfChanged(ReactiveProperty<string> property, string value) {
		if ((property.Value ?? string.Empty) != value) {
			property.Value = value;
		}
	}

	/// <summary>
	/// プログラムのパスと引数を並べて、実行するコマンドの文字列を作ります。
	/// </summary>
	/// <param name="path">入力されたパス。</param>
	/// <param name="arguments">置き換えたあとの起動引数。</param>
	/// <returns>コマンドの文字列。</returns>
	private static string CreatePreview(string path, string arguments) {
		var program = NormalizePath(path);
		if (program.Length == 0) {
			program = _sampleProgram;
		}
		return program.Any(char.IsWhiteSpace) ? $"\"{program}\" {arguments}" : $"{program} {arguments}";
	}

	/// <summary>
	/// <see cref="Initialize"/> の前に使われたときの例外を作ります。
	/// </summary>
	/// <returns>例外。</returns>
	private InvalidOperationException CreateNotInitializedException() {
		return new($"{this.GetType().Name} is not initialized.");
	}
}