using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.MediaItemTypes.Base.Models;

namespace MediaDeck.MediaItemTypes.Base.ViewModels;

/// <summary>
/// 標準的な（パスと引数）実行設定用の ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class DefaultExecutionProgramConfigViewModel : ViewModelBase, IExecutionProgramConfigViewModel {
	private readonly ExecutionConfigModel _executionConfig;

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

	private BindableReactiveProperty<string>? _args;
	public BindableReactiveProperty<string> Args {
		get {
			return this._args ?? throw this.CreateNotInitializedException();
		}
	}

	private BindableReactiveProperty<string>? _positionArgs;
	/// <summary>
	/// 位置を指定して開くとき（動画の「サムネイルの位置から開く」、PDF・アーカイブの「サムネイルのページから開く」など）に使う起動引数。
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

	public ReactiveCommand RemoveCommand {
		get;
	} = new();

	public DefaultExecutionProgramConfigViewModel(ExecutionConfigModel executionConfig) {
		this._executionConfig = executionConfig;
	}

	public void Initialize(DefaultExecutionProgramObjectModel model) {
		this.MediaType = model.MediaType;
		this._name = model.Name.ToTwoWayBindableReactiveProperty(string.Empty, this.CompositeDisposable).AddTo(this.CompositeDisposable);
		this._isDefault = model.IsDefault.ToTwoWayBindableReactiveProperty(false, this.CompositeDisposable).AddTo(this.CompositeDisposable);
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