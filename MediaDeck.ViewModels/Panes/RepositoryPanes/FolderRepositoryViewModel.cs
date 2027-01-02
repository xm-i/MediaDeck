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
		this.SearchConditionManagerViewModel = searchConditionManagerViewModel;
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

		this.IncludeSubDirectories
			.Skip(1)
			.Subscribe(includeSub => {
				if (this.SelectedFolder.Value is not { } folder) {
					return;
				}
				// 選んでいても条件にないフォルダ（ほかの値で検索し直したあとなど）は、切り替えただけでは条件に足さない
				if (this.SearchConditionManagerViewModel?.HasCondition(c =>
						c is FolderSearchCondition f
						&& string.Equals(f.FolderPath, folder.FolderPath, StringComparison.Ordinal)
						&& f.IncludeSubDirectories != includeSub) == false) {
					return;
				}
				folderRepository.UpdateIncludeSubDirectories(folder, includeSub);
			}).AddTo(this.CompositeDisposable);
	}

	/// <summary>
	/// このタブの検索条件の ViewModel を取得します（今の条件に足すときの、追加先の行の選択に使う）。
	/// </summary>
	public SearchConditionManagerViewModel? SearchConditionManagerViewModel {
		get;
	}

	/// <summary>
	/// 指定したフォルダを検索条件として設定します。
	/// </summary>
	/// <param name="folder">対象フォルダ。</param>
	/// <param name="addTo">今の条件に足すときの追加先。<c>null</c> の場合は、今の条件をすべて外してこのフォルダだけで検索します。</param>
	public void ApplyFolderCondition(FolderObject folder, SearchConditionRowTarget? addTo = null) {
		this._folderRepository.SetRepositoryCandidate(folder, this.IncludeSubDirectories.Value, addTo);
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