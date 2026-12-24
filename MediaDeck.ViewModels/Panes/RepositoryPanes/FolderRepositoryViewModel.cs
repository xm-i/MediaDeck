using MediaDeck.Common.Extensions;
using MediaDeck.Common.Utilities;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.ViewModels.Panes.ViewerPanes;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// フォルダリポジトリペインの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class FolderRepositoryViewModel : RepositoryViewModelBase {
	private readonly FolderRepository _folderRepository;
	private readonly SearchConditionManagerViewModel? _searchConditionManagerViewModel;

	/// <summary>
	/// <see cref="FolderRepositoryViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="folderRepository">フォルダリポジトリモデル。</param>
	/// <param name="folderManagerConfig">フォルダ管理設定モデル。</param>
	/// <param name="folderGroupContentsSelector">フォルダグループ配下のファイルの表示切り替え。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="searchConditionManagerViewModel">検索条件マネージャ ViewModel。</param>
	public FolderRepositoryViewModel(
		FolderRepository folderRepository,
		FolderManagerConfigModel folderManagerConfig,
		FolderGroupContentsSelector folderGroupContentsSelector,
		IStringProvider stringProvider,
		SearchConditionManagerViewModel? searchConditionManagerViewModel = null) : base(RepositoryType.Folder, stringProvider.GetString("Repository_Tab_Folder"), folderRepository) {
		this._folderRepository = folderRepository;
		this._searchConditionManagerViewModel = searchConditionManagerViewModel;
		this.ShowFolderGroupContents = folderGroupContentsSelector.ShowFolderGroupContents.ToTwoWayBindableReactiveProperty(folderGroupContentsSelector.ShowFolderGroupContents.Value, this.CompositeDisposable);

		this.RootFolder = folderRepository.RootFolder.ObserveOnCurrentSynchronizationContext().ToBindableReactiveProperty(null!).AddTo(this.CompositeDisposable);

		this.IsEmpty = folderRepository.RootFolder
			.Select(root => root is { ChildFolders.Count: 0 })
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(folderRepository.RootFolder.Value is { ChildFolders.Count: 0 })
			.AddTo(this.CompositeDisposable);

		this.HasRegisteredFolders = folderManagerConfig.Folders
			.ObserveCountChanged()
			.Select(count => count > 0)
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(folderManagerConfig.Folders.Count > 0)
			.AddTo(this.CompositeDisposable);

		this.ShowNoRegisteredFoldersGuide = this.IsEmpty
			.CombineLatest(this.HasRegisteredFolders, (isEmpty, hasFolders) => isEmpty && !hasFolders)
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(this.IsEmpty.Value && !this.HasRegisteredFolders.Value)
			.AddTo(this.CompositeDisposable);

		this.ShowNoMediaItemsGuide = this.IsEmpty
			.CombineLatest(this.HasRegisteredFolders, (isEmpty, hasFolders) => isEmpty && hasFolders)
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(this.IsEmpty.Value && this.HasRegisteredFolders.Value)
			.AddTo(this.CompositeDisposable);

		this.SetRepositoryConditionCommand
			.Subscribe(_ => {
				if (this.SelectedFolder.Value is not { } folder) {
					return;
				}
				folderRepository.SetRepositoryCandidate(folder, this.IncludeSubDirectories.Value);
			}).AddTo(this.CompositeDisposable);

		this.IncludeSubDirectories
			.Skip(1)
			.Subscribe(includeSub => {
				if (this.SelectedFolder.Value is not { } folder) {
					return;
				}
				if (this._searchConditionManagerViewModel is { } scm) {
					var hasMatchingCondition = scm.HasCondition(c =>
						c is FolderSearchCondition f
						&& string.Equals(f.FolderPath, folder.FolderPath, StringComparison.Ordinal)
						&& f.IncludeSubDirectories != includeSub);
					if (!hasMatchingCondition && scm.HasMultipleRows) {
						return;
					}
					folderRepository.UpdateIncludeSubDirectories(folder, includeSub, fallbackToFirstRowIfSingleRow: !scm.HasMultipleRows);
					return;
				}
				folderRepository.UpdateIncludeSubDirectories(folder, includeSub, fallbackToFirstRowIfSingleRow: true);
			}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// 検索行が 2 行以上あるかどうかを取得します。
	/// </summary>
	public bool HasMultipleSearchRows {
		get {
			return this._searchConditionManagerViewModel?.HasMultipleRows == true;
		}
	}

	/// <summary>
	/// 複数行時に表示する適用先行の選択肢一覧を取得します。
	/// </summary>
	/// <returns>選択肢一覧。</returns>
	public IReadOnlyList<SearchConditionRowOption> GetSearchRowOptions() {
		return this._searchConditionManagerViewModel?.GetRowTargetOptions() ?? [];
	}

	/// <summary>
	/// 指定したフォルダを、指定された適用先（省略時は 1 行目）の検索条件として設定します。
	/// </summary>
	/// <param name="folder">対象フォルダ。</param>
	/// <param name="target">適用先ターゲット。</param>
	public void ApplyFolderCondition(FolderObject folder, SearchConditionRowTarget? target = null) {
		this._folderRepository.SetRepositoryCandidate(folder, this.IncludeSubDirectories.Value, target);
	}

	/// <summary>
	/// 指定したフォルダがエクスプローラーで開く操作の対象となるパス形式を持つかどうかを判定します。
	/// UI スレッドをブロックしないよう、ファイルシステム I/O は行いません。
	/// </summary>
	/// <param name="folder">判定対象のフォルダ。</param>
	/// <returns>開く操作を有効にできる場合は <c>true</c>。</returns>
	public static bool CanOpenInExplorer(FolderObject? folder) {
		return folder is not null && ShellUtility.NormalizeFolderPathForExplorer(folder.FolderPath) is not null;
	}

	/// <summary>
	/// 指定したフォルダをエクスプローラーで開きます。
	/// </summary>
	/// <param name="folder">開く対象のフォルダ。</param>
	/// <returns>起動に成功した場合は <c>true</c>。</returns>
	public bool OpenInExplorer(FolderObject? folder) {
		if (folder is null) {
			return false;
		}
		return ShellUtility.OpenFolderInExplorer(folder.FolderPath);
	}

	/// <summary>
	/// ルートフォルダを取得します。
	/// </summary>
	public BindableReactiveProperty<FolderObject> RootFolder {
		get;
	}

	/// <summary>
	/// ロード完了後にフォルダツリーが空であるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmpty {
		get;
	}

	/// <summary>
	/// フォルダ管理設定に登録済みのフォルダが存在するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> HasRegisteredFolders {
		get;
	}

	/// <summary>
	/// フォルダ未登録時の誘導メッセージを表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowNoRegisteredFoldersGuide {
		get;
	}

	/// <summary>
	/// フォルダ登録済みかつメディア未登録時の誘導メッセージを表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowNoMediaItemsGuide {
		get;
	}

	/// <summary>
	/// 選択中のフォルダを取得します。
	/// </summary>
	public BindableReactiveProperty<FolderObject?> SelectedFolder {
		get;
	} = new();

	/// <summary>
	/// 選択フォルダをリポジトリ検索条件に設定するコマンドを取得します。
	/// </summary>
	public ReactiveCommand SetRepositoryConditionCommand {
		get;
	} = new();

	/// <summary>
	/// サブディレクトリを含めるかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IncludeSubDirectories {
		get;
	} = new(true);

	/// <summary>
	/// フォルダグループ配下のファイルも検索結果に表示するかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> ShowFolderGroupContents {
		get;
	}
}