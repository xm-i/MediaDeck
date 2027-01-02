using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// 登録済みの外部プログラム 1 行分の ViewModel。
/// </summary>
public sealed class ExecutionProgramViewModel : ExecutionOpenMethodViewModel {
	private readonly ExecutionMediaTypeViewModel _mediaType;
	private readonly IMediaItemTypeProvider _provider;
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// <see cref="ExecutionProgramViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="model">外部プログラムの設定。</param>
	/// <param name="mediaType">この行を並べるメディア種別の ViewModel。</param>
	/// <param name="provider">メディア種別の処理。位置を指定して開けるかどうかの判定に使う。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public ExecutionProgramViewModel(IExecutionProgramObjectModel model, ExecutionMediaTypeViewModel mediaType, IMediaItemTypeProvider provider, IStringProvider stringProvider)
		: base(string.Empty) {
		this.Model = model;
		this._mediaType = mediaType;
		this._provider = provider;
		this._stringProvider = stringProvider;
		this.StartPositionToolTip = stringProvider.GetString(
			"Execution_PositionBadgeToolTipFormat",
			stringProvider.GetString(mediaType.MediaType == MediaType.Video ? "Viewer_ContextPlayFromThumbnail" : "Viewer_ContextShowFromThumbnailPage"));
		this.PathText = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.IsDefault = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.SupportsStartPosition = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);
		this.RemoveCommand = new ReactiveCommand().AddTo(this.CompositeDisposable);
		this.RemoveCommand.Subscribe(_ => mediaType.RemoveProgram(this)).AddTo(this.CompositeDisposable);
		this.Refresh();
	}

	/// <summary>
	/// 外部プログラムの設定
	/// </summary>
	public IExecutionProgramObjectModel Model {
		get;
	}

	/// <summary>
	/// 実行ファイルのパス。パスのない設定では、Windows の関連付けで開くことの説明
	/// </summary>
	public BindableReactiveProperty<string> PathText {
		get;
	}

	/// <summary>
	/// 既定の開き方かどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsDefault {
		get;
	}

	/// <summary>
	/// 位置を指定して開く操作（「サムネイルの位置から再生」など）で使えるかどうか
	/// </summary>
	public BindableReactiveProperty<bool> SupportsStartPosition {
		get;
	}

	/// <summary>
	/// 位置を指定して開く操作で使えることの説明
	/// </summary>
	public string StartPositionToolTip {
		get;
	}

	/// <summary>
	/// この外部プログラムを削除するコマンド
	/// </summary>
	public ReactiveCommand RemoveCommand {
		get;
	}

	/// <summary>
	/// ダイアログを開き、保存された場合だけ設定を変えます。
	/// </summary>
	/// <param name="showDialogAsync">ダイアログを表示する処理。保存を押した場合に <c>true</c> を返す。</param>
	/// <returns>非同期タスク。</returns>
	public Task EditAsync(Func<IExecutionProgramConfigViewModel, Task<bool>> showDialogAsync) {
		return this._mediaType.EditProgramAsync(this, showDialogAsync);
	}

	/// <summary>
	/// 設定の内容を表示に反映します。
	/// </summary>
	public void Refresh() {
		// 名前のない「Windows の既定のアプリ」の設定（パスが空）は、右クリックメニューと同じ名前で出す
		var name = this.Model.GetDisplayName();
		this.DisplayName.Value = string.IsNullOrWhiteSpace(name) ? this._stringProvider.GetString("Execution_WindowsDefaultApp") : name;
		this.PathText.Value = string.IsNullOrWhiteSpace(this.Model.Path.Value) ? this._stringProvider.GetString("Execution_AssociatedAppPath") : this.Model.Path.Value;
		this.SupportsStartPosition.Value = this._provider.CanPassStartPosition(this.Model);
	}
}