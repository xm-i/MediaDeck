using MediaDeck.Common.Base;
using MediaDeck.Composition.Enum;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Interfaces.MediaItemTypes;
using MediaDeck.Composition.Interfaces.MediaItemTypes.Models;
using MediaDeck.Composition.Interfaces.MediaItemTypes.ViewModels;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.ViewModels.Thumbnails;

namespace MediaDeck.ViewModels.Preferences.Config;

/// <summary>
/// メディア種別 1 つ分の、既定の開き方と外部プログラムの一覧を管理する ViewModel。
/// </summary>
public sealed class ExecutionMediaTypeViewModel : ViewModelBase {
	private readonly ExecutionConfigModel _executionConfig;
	private readonly IMediaItemTypeService _mediaItemTypeService;
	private readonly IStringProvider _stringProvider;
	private readonly ObservableList<ExecutionProgramViewModel> _programs = [];
	private readonly ObservableList<ExecutionOpenMethodViewModel> _openMethods = [];
	private readonly ExecutionOpenMethodViewModel _openInMediaDeck;

	/// <summary>
	/// <see cref="ExecutionMediaTypeViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="mediaType">対象のメディア種別。</param>
	/// <param name="executionConfig">実行設定モデル。</param>
	/// <param name="mediaItemTypeService">メディアタイプサービス。</param>
	/// <param name="stringProvider">文字列プロバイダー。</param>
	public ExecutionMediaTypeViewModel(MediaType mediaType, ExecutionConfigModel executionConfig, IMediaItemTypeService mediaItemTypeService, IStringProvider stringProvider) {
		this.MediaType = mediaType;
		this._executionConfig = executionConfig;
		this._mediaItemTypeService = mediaItemTypeService;
		this._stringProvider = stringProvider;
		this.DisplayName = BulkThumbnailMediaTypeHelper.GetDisplayName(mediaType, stringProvider);
		this.IconGlyph = BulkThumbnailMediaTypeHelper.GetIconGlyph(mediaType);
		this.DefaultOpenMethodName = stringProvider.GetString("Execution_DefaultOpenMethodNameFormat", this.DisplayName);
		this.AddProgramName = stringProvider.GetString("Execution_AddProgramNameFormat", this.DisplayName);
		this.IsExpanded = new BindableReactiveProperty<bool>(true).AddTo(this.CompositeDisposable);
		this.HasPrograms = new BindableReactiveProperty<bool>(false).AddTo(this.CompositeDisposable);

		this._openInMediaDeck = new ExecutionOpenMethodViewModel(stringProvider.GetString("Viewer_ContextOpenInMediaDeck")).AddTo(this.CompositeDisposable);
		this._openMethods.Add(this._openInMediaDeck);
		this.Programs = this._programs
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);
		this.OpenMethods = this._openMethods
			.ToNotifyCollectionChanged(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);
		foreach (var program in executionConfig.GetPrograms(mediaType).Where(x => x.ExecutionType.Value == ExecutionType.External)) {
			this.AddRow(program);
		}

		this.SelectedOpenMethod = new BindableReactiveProperty<ExecutionOpenMethodViewModel?>(this._openInMediaDeck).AddTo(this.CompositeDisposable);
		this.RefreshDefault();
		this.SelectedOpenMethod.Subscribe(this.ChangeDefault).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// メディア種別
	/// </summary>
	public MediaType MediaType {
		get;
	}

	/// <summary>
	/// メディア種別の表示名
	/// </summary>
	public string DisplayName {
		get;
	}

	/// <summary>
	/// メディア種別のアイコン（Segoe Fluent Icons のグリフ文字）
	/// </summary>
	public string IconGlyph {
		get;
	}

	/// <summary>
	/// 既定の開き方の選択欄の読み上げ用の名前。種別ごとに同じ欄が並ぶため、種別の名前を入れる
	/// </summary>
	public string DefaultOpenMethodName {
		get;
	}

	/// <summary>
	/// 追加ボタンの読み上げ用の名前。種別ごとに同じボタンが並ぶため、種別の名前を入れる
	/// </summary>
	public string AddProgramName {
		get;
	}

	/// <summary>
	/// 登録済みの外部プログラムの一覧
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<ExecutionProgramViewModel> Programs {
		get;
	}

	/// <summary>
	/// 1 件以上の外部プログラムが登録されているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> HasPrograms {
		get;
	}

	/// <summary>
	/// 既定の開き方の選択肢（MediaDeck の中で開く方法と、登録済みの外部プログラム）
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<ExecutionOpenMethodViewModel> OpenMethods {
		get;
	}

	/// <summary>
	/// 既定の開き方。選択肢から消えた瞬間など、画面が選択を外したときは一時的に <c>null</c> になる
	/// </summary>
	public BindableReactiveProperty<ExecutionOpenMethodViewModel?> SelectedOpenMethod {
		get;
	}

	/// <summary>
	/// 中身を展開表示しているかどうか
	/// </summary>
	public BindableReactiveProperty<bool> IsExpanded {
		get;
	}

	/// <summary>
	/// ダイアログを開き、保存された場合だけ新しい外部プログラムを追加します。
	/// </summary>
	/// <param name="showDialogAsync">ダイアログを表示する処理。保存を押した場合に <c>true</c> を返す。</param>
	/// <returns>非同期タスク。</returns>
	public async Task AddProgramAsync(Func<IExecutionProgramConfigViewModel, Task<bool>> showDialogAsync) {
		var program = this._mediaItemTypeService.CreateExecutionProgramObjectModel(this.MediaType);
		using var dialogViewModel = this._mediaItemTypeService.CreateExecutionConfigViewModel(program);
		if (!await showDialogAsync(dialogViewModel) || this.DisposeState != DisposeState.NotDisposed) {
			return;
		}

		dialogViewModel.Save();
		this._executionConfig.AddProgram(program);
		this.AddRow(program);
		this.RefreshDefault();
	}

	/// <summary>
	/// ダイアログを開き、保存された場合だけ外部プログラムの設定を変えます。
	/// </summary>
	/// <param name="program">対象の外部プログラム。</param>
	/// <param name="showDialogAsync">ダイアログを表示する処理。保存を押した場合に <c>true</c> を返す。</param>
	/// <returns>非同期タスク。</returns>
	public async Task EditProgramAsync(ExecutionProgramViewModel program, Func<IExecutionProgramConfigViewModel, Task<bool>> showDialogAsync) {
		using var dialogViewModel = this._mediaItemTypeService.CreateExecutionConfigViewModel(program.Model);
		if (!await showDialogAsync(dialogViewModel) || this.DisposeState != DisposeState.NotDisposed) {
			return;
		}

		dialogViewModel.Save();
		program.Refresh();
	}

	/// <summary>
	/// 外部プログラムを削除します。既定の開き方だった場合は、MediaDeck の中で開くように戻します。
	/// </summary>
	/// <param name="program">対象の外部プログラム。</param>
	public void RemoveProgram(ExecutionProgramViewModel program) {
		this._executionConfig.RemoveProgram(program.Model);
		// 選択中の項目が先に選択肢から消えると、画面の選択が一度外れるため、既定を切り替えてから消す
		this.RefreshDefault();
		this._openMethods.Remove(program);
		this._programs.Remove(program);
		this.HasPrograms.Value = this._programs.Count > 0;
		program.Dispose();
	}

	/// <summary>
	/// 外部プログラムを一覧と、既定の開き方の選択肢に加えます。
	/// </summary>
	/// <param name="program">外部プログラムの設定。</param>
	private void AddRow(IExecutionProgramObjectModel program) {
		var row = new ExecutionProgramViewModel(program, this, this._mediaItemTypeService.GetMediaItemTypeProvider(this.MediaType), this._stringProvider);
		this._programs.Add(row);
		this._openMethods.Add(row);
		this.HasPrograms.Value = true;
	}

	/// <summary>
	/// 画面で選ばれた既定の開き方を、設定に反映します。
	/// </summary>
	/// <param name="openMethod">選ばれた開き方。</param>
	private void ChangeDefault(ExecutionOpenMethodViewModel? openMethod) {
		// 画面が選択を外しただけのときや、設定を表示に反映しただけのときは、設定を書き換えない
		if (openMethod is null || ReferenceEquals(openMethod, this.GetDefault())) {
			return;
		}
		this._executionConfig.SetDefaultProgram(this.MediaType, (openMethod as ExecutionProgramViewModel)?.Model);
		this.RefreshDefault();
	}

	/// <summary>
	/// 設定での既定の開き方を、選択欄と一覧のバッジに反映します。
	/// </summary>
	private void RefreshDefault() {
		var current = this.GetDefault();
		foreach (var program in this._programs) {
			program.IsDefault.Value = ReferenceEquals(program, current);
		}
		this.SelectedOpenMethod.Value = current;
	}

	/// <summary>
	/// ダブルクリックで実際に使う開き方を返します。既定の印がない以前の設定でも、実際の動作と同じものを返します。
	/// </summary>
	/// <returns>既定の開き方。</returns>
	private ExecutionOpenMethodViewModel GetDefault() {
		var current = this._executionConfig.GetDefaultProgram(this.MediaType);
		return this._programs.FirstOrDefault(x => ReferenceEquals(x.Model, current)) ?? this._openInMediaDeck;
	}

	/// <inheritdoc />
	protected override void Dispose(bool disposing) {
		if (disposing) {
			foreach (var program in this._programs) {
				program.Dispose();
			}
		}
		base.Dispose(disposing);
	}
}