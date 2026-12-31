using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Base.ViewModels;

/// <summary>
/// 標準的な（実行方法・パス・引数）実行設定用の ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class DefaultExecutionProgramConfigViewModel : ViewModelBase, IExecutionProgramConfigViewModel {
	private static readonly string[] _executableFileTypes = [".exe", ".bat", ".cmd", ".com", "*"];
	private readonly ExecutionConfigModel _executionConfig;
	private readonly IFilePickerService _filePickerService;

	public MediaType MediaType {
		get;
		private set;
	}

	private BindableReactiveProperty<string>? _name;
	private BindableReactiveProperty<bool>? _isDefault;
	private BindableReactiveProperty<string>? _path;
	public BindableReactiveProperty<string> Path {
		get {
			return this._path ?? throw this.CreateNotInitializedException();
		}
	}

	public BindableReactiveProperty<string> Name {
		get {
			return this._name ?? throw this.CreateNotInitializedException();
		}
	}

	public BindableReactiveProperty<bool> IsDefault {
		get {
			return this._isDefault ?? throw this.CreateNotInitializedException();
		}
	}

	/// <summary>
	/// 選べる実行方法の一覧。
	/// </summary>
	public ExecutionType[] ExecutionTypeConditions { get; } = Enum.GetValues<ExecutionType>();

	private BindableReactiveProperty<ExecutionType>? _executionType;
	/// <summary>
	/// 実行方法。
	/// </summary>
	public BindableReactiveProperty<ExecutionType> ExecutionType {
		get {
			return this._executionType ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _isExternal;
	/// <summary>
	/// 実行方法が「外部プログラムで開く」かどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsExternal {
		get {
			return this._isExternal ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _showsPositionArgs;
	/// <summary>
	/// 位置を指定して開くときの引数の設定欄を出すかどうか。対象のメディア種別で、外部プログラムで開くときだけ出します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowsPositionArgs {
		get {
			return this._showsPositionArgs ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _isInternal;
	/// <summary>
	/// 実行方法が「MediaDeck 内で開く」かどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsInternal {
		get {
			return this._isInternal ?? throw this.CreateNotInitializedException();
		}
	}

	/// <summary>
	/// 設定画面で詳細を展開表示しているかどうか。
	/// </summary>
	public BindableReactiveProperty<bool> IsExpanded {
		get;
	}

	private BindableReactiveProperty<string>? _args;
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

	private BindableReactiveProperty<string>? _positionArgsPlaceholder;
	/// <summary>
	/// 位置を指定して開くときの引数が空のときに薄く表示する見本。通常の起動引数と同じ内容にする。
	/// </summary>
	public BindableReactiveProperty<string> PositionArgsPlaceholder {
		get {
			return this._positionArgsPlaceholder ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _isArgsMissingPath;
	/// <summary>
	/// 起動引数が設定されているのに <c>{path}</c> がないかどうか。画面にエラーを表示するために使う。
	/// </summary>
	public BindableReactiveProperty<bool> IsArgsMissingPath {
		get {
			return this._isArgsMissingPath ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<bool>? _isPositionArgsMissingPath;
	/// <summary>
	/// 位置を指定して開くときの引数が設定されているのに <c>{path}</c> がないかどうか。画面にエラーを表示するために使う。
	/// </summary>
	public BindableReactiveProperty<bool> IsPositionArgsMissingPath {
		get {
			return this._isPositionArgsMissingPath ?? throw this.CreateNotInitializedException();
		}
	}

	/// <summary>
	/// 位置を指定して開くときの引数を設定できるメディア種別かどうか。
	/// 動画（再生位置）と、PDF・アーカイブ（ページ）が対象。
	/// </summary>
	public bool SupportsPositionArgs {
		get {
			return this.MediaType is MediaType.Video or MediaType.Pdf or MediaType.Archive;
		}
	}

	/// <summary>
	/// このプログラム設定を削除するコマンド。
	/// </summary>
	public ReactiveCommand RemoveCommand {
		get;
	}

	/// <summary>
	/// 実行ファイルを選択するダイアログを開くコマンド。
	/// </summary>
	public ReactiveCommand BrowseFileCommand {
		get;
	}

	/// <summary>
	/// <see cref="DefaultExecutionProgramConfigViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="executionConfig">実行設定モデル。</param>
	/// <param name="filePickerService">ファイル選択サービス。</param>
	public DefaultExecutionProgramConfigViewModel(ExecutionConfigModel executionConfig, IFilePickerService filePickerService) {
		this._executionConfig = executionConfig;
		this._filePickerService = filePickerService;
		this.IsExpanded = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.RemoveCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.BrowseFileCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
	}

	public void Initialize(DefaultExecutionProgramObjectModel model) {
		this.MediaType = model.MediaType;
		this._name = model.Name.ToTwoWayBindableReactiveProperty(string.Empty, this.CompositeDisposable).AddTo(this.CompositeDisposable);
		this._isDefault = model.IsDefault.ToTwoWayBindableReactiveProperty(false, this.CompositeDisposable).AddTo(this.CompositeDisposable);
		this._executionType = model.ExecutionType.ToTwoWayBindableReactiveProperty(Composition.Enum.ExecutionType.External, this.CompositeDisposable).AddTo(this.CompositeDisposable);
		this._isExternal = this._executionType
			.Select(x => x == Composition.Enum.ExecutionType.External)
			.ToBindableReactiveProperty(!model.IsInternal)
			.AddTo(this.CompositeDisposable);
		this._isInternal = this._executionType
			.Select(x => x == Composition.Enum.ExecutionType.Internal)
			.ToBindableReactiveProperty(model.IsInternal)
			.AddTo(this.CompositeDisposable);
		this._showsPositionArgs = this._isExternal
			.Select(x => x && this.SupportsPositionArgs)
			.ToBindableReactiveProperty(!model.IsInternal && this.SupportsPositionArgs)
			.AddTo(this.CompositeDisposable);
		this._path = model.Path.ToTwoWayBindableReactiveProperty(string.Empty, this.CompositeDisposable).AddTo(this.CompositeDisposable);
		this._args = model.Args.ToTwoWayBindableReactiveProperty(string.Empty, this.CompositeDisposable).AddTo(this.CompositeDisposable);
		this._positionArgs = model.PositionArgs.ToTwoWayBindableReactiveProperty(string.Empty, this.CompositeDisposable).AddTo(this.CompositeDisposable);
		this._positionArgsPlaceholder = this._args
			.Select(CreatePositionArgsPlaceholder)
			.ToBindableReactiveProperty(CreatePositionArgsPlaceholder(this._args.Value))
			.AddTo(this.CompositeDisposable);
		this._isArgsMissingPath = this._args
			.Select(ArgumentPlaceholderResolver.IsMissingPathPlaceholder)
			.ToBindableReactiveProperty(ArgumentPlaceholderResolver.IsMissingPathPlaceholder(this._args.Value))
			.AddTo(this.CompositeDisposable);
		this._isPositionArgsMissingPath = this._positionArgs
			.Select(ArgumentPlaceholderResolver.IsMissingPathPlaceholder)
			.ToBindableReactiveProperty(ArgumentPlaceholderResolver.IsMissingPathPlaceholder(this._positionArgs.Value))
			.AddTo(this.CompositeDisposable);

		this.RemoveCommand.Subscribe(_ => {
			this._executionConfig.RemoveExecutionProgram(model);
		}).AddTo(this.CompositeDisposable);

		this.BrowseFileCommand.SubscribeAwait(async (_, _) => {
			try {
				var selectedPath = await this._filePickerService.PickFileAsync(_executableFileTypes);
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

		this._isDefault.Subscribe(isDefault => {
			if (isDefault) {
				this._executionConfig.SetDefaultProgram(model);
			}
		}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 通常の起動引数から、位置を指定して開くときの引数の見本を作ります。空の場合はパスだけを渡すことを表す <c>{path}</c> にします。
	/// </summary>
	/// <param name="args">通常の起動引数。</param>
	/// <returns>見本の文字列。</returns>
	public static string CreatePositionArgsPlaceholder(string? args) {
		return string.IsNullOrWhiteSpace(args) ? "{path}" : args;
	}

	private InvalidOperationException CreateNotInitializedException() {
		return new($"{this.GetType().Name} is not initialized.");
	}
}