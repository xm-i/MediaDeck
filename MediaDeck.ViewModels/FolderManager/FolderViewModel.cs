using MediaDeck.Common.Base;
using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model.Objects;
using MediaDeck.Core.Models.FolderManager;

namespace MediaDeck.ViewModels.FolderManager;

/// <summary>
/// 登録フォルダー項目のViewModelを表します。
/// </summary>
[Inject(InjectServiceLifetime.Transient)]
public class FolderViewModel : ViewModelBase {
	private readonly FolderModel _folderModel;
	private readonly FolderManagerModel _folderManager;
	private readonly IStringProvider _stringProvider;

	/// <summary>
	/// フォルダーパスを取得します。
	/// </summary>
	public string FolderPath {
		get {
			return this._folderModel.FolderPath;
		}
	}

	/// <summary>
	/// フォルダーがスキャン中であるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsScanning {
		get;
	}

	/// <summary>
	/// 配下フォルダーをグループ化するかどうかを取得または設定します。
	/// </summary>
	public BindableReactiveProperty<bool> IsGroupingRoot {
		get;
	}

	/// <summary>
	/// サブフォルダーの中もスキャンするかどうかを取得または設定します。
	/// </summary>
	public BindableReactiveProperty<bool> IncludeSubfolders {
		get;
	}

	/// <summary>
	/// スキャンから除外するフォルダーの一覧を取得します。
	/// </summary>
	public INotifyCollectionChangedSynchronizedViewList<ExcludedFolderViewModel> ExcludedFolders {
		get;
	}

	/// <summary>
	/// 除外するフォルダーを追加できなかった理由を取得します。追加できた場合は空文字です。
	/// </summary>
	public BindableReactiveProperty<string> ExcludedFolderErrorMessage {
		get;
	}

	/// <summary>
	/// 除外するフォルダーを追加するコマンドを取得します。
	/// </summary>
	public ReactiveCommand<IReadOnlyList<string>> AddExcludedFoldersCommand {
		get;
	}

	/// <summary>
	/// 起動時にこのフォルダーを自動でスキャンするかどうかを取得または設定します。
	/// </summary>
	public BindableReactiveProperty<bool> ScanOnStartup {
		get;
	}

	/// <summary>
	/// スキャン対象の総ファイル件数を取得します。
	/// </summary>
	public BindableReactiveProperty<long> TotalCount {
		get;
	}

	/// <summary>
	/// スキャン処理の残りファイル件数を取得します。
	/// </summary>
	public BindableReactiveProperty<long> RemainingCount {
		get;
	}

	/// <summary>
	/// 処理済みのファイル件数を取得します。
	/// </summary>
	public BindableReactiveProperty<long> ProcessedCount {
		get;
	}

	/// <summary>
	/// <see cref="FolderViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="folderModel">対象のフォルダーモデル</param>
	/// <param name="folderManager">フォルダー管理モデル</param>
	/// <param name="stringProvider">文字列リソース</param>
	public FolderViewModel(FolderModel folderModel, FolderManagerModel folderManager, IStringProvider stringProvider) {
		this._folderModel = folderModel;
		this._folderManager = folderManager;
		this._stringProvider = stringProvider;

		this.IsScanning = folderModel.IsScanning
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(folderModel.IsScanning.Value)
			.AddTo(this.CompositeDisposable);

		this.IsGroupingRoot = new BindableReactiveProperty<bool>(folderModel.IsGroupingRoot)
			.AddTo(this.CompositeDisposable);
		this.IsGroupingRoot.Subscribe(x => folderModel.IsGroupingRoot = x).AddTo(this.CompositeDisposable);

		this.IncludeSubfolders = new BindableReactiveProperty<bool>(folderModel.IncludeSubfolders)
			.AddTo(this.CompositeDisposable);
		this.IncludeSubfolders.Skip(1)
			.Subscribe(x => folderManager.SetIncludeSubfolders(folderModel, x))
			.AddTo(this.CompositeDisposable);

		this.ExcludedFolders = folderModel.ExcludedFolders
			.CreateViewWithDisposal(x => new ExcludedFolderViewModel(folderModel.FolderPath, x, this.RemoveExcludedFolder))
			.ToNotifyCollectionChangedWithDisposal(SynchronizationContextCollectionEventDispatcher.Current)
			.AddTo(this.CompositeDisposable);
		this.ExcludedFolderErrorMessage = new BindableReactiveProperty<string>(string.Empty).AddTo(this.CompositeDisposable);
		this.AddExcludedFoldersCommand = new ReactiveCommand<IReadOnlyList<string>>().AddTo(this.CompositeDisposable);
		this.AddExcludedFoldersCommand.Subscribe(this.AddExcludedFolders).AddTo(this.CompositeDisposable);

		this.ScanOnStartup = new BindableReactiveProperty<bool>(folderModel.ScanOnStartup)
			.AddTo(this.CompositeDisposable);
		this.ScanOnStartup.Skip(1)
			.Subscribe(x => folderManager.SetScanOnStartup(folderModel, x))
			.AddTo(this.CompositeDisposable);

		this.TotalCount = folderModel.TotalCount
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(folderModel.TotalCount.Value)
			.AddTo(this.CompositeDisposable);

		this.RemainingCount = folderModel.RemainingCount
			.ThrottleLast(TimeSpan.FromMilliseconds(50))
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(folderModel.RemainingCount.Value)
			.AddTo(this.CompositeDisposable);

		this.ProcessedCount = folderModel.TotalCount
			.CombineLatest(folderModel.RemainingCount, (total, remaining) => Math.Max(0, total - remaining))
			.ThrottleLast(TimeSpan.FromMilliseconds(50))
			.CombineLatest(folderModel.IsScanning, (processed, isScanning) => isScanning ? processed : folderModel.TotalCount.Value)
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(Math.Max(0, folderModel.TotalCount.Value - folderModel.RemainingCount.Value))
			.AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 除外するフォルダーを追加し、追加できなかったものがある場合は理由を表示します。
	/// </summary>
	/// <param name="folderPaths">除外するフォルダーのパス</param>
	private void AddExcludedFolders(IReadOnlyList<string> folderPaths) {
		var result = this._folderManager.AddExcludedFolders(this._folderModel, folderPaths);
		if (result.NotSubfolders.Count > 0) {
			this.ExcludedFolderErrorMessage.Value = this._stringProvider.GetString(
				"FolderManager_ExcludedFolderNotSubfolder_Message",
				string.Join(Environment.NewLine, result.NotSubfolders));
			return;
		}
		// 一部だけが除外済みの場合は、選んだものがすべて除外された状態になるため、何も伝えなくてよい
		this.ExcludedFolderErrorMessage.Value = result.AddedCount == 0
			? this._stringProvider.GetString("FolderManager_ExcludedFolderAlreadyExcluded_Message")
			: string.Empty;
	}

	/// <summary>
	/// フォルダーの除外をやめます。
	/// </summary>
	/// <param name="folderPath">除外をやめるフォルダーのパス</param>
	private void RemoveExcludedFolder(string folderPath) {
		this._folderManager.RemoveExcludedFolder(this._folderModel, folderPath);
		this.ExcludedFolderErrorMessage.Value = string.Empty;
	}

	/// <summary>
	/// 内部のフォルダーモデルを取得します。
	/// </summary>
	/// <returns>フォルダーモデル</returns>
	public FolderModel GetModel() {
		return this._folderModel;
	}
}