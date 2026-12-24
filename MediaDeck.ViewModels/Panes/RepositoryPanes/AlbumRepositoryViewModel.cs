using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.ViewModels.Panes.ViewerPanes;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// アルバムリポジトリペインの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class AlbumRepositoryViewModel : RepositoryViewModelBase {
	private readonly MediaContentLibrary _mediaContentLibrary;
	private readonly SearchConditionManagerViewModel? _searchConditionManagerViewModel;

	/// <summary>
	/// <see cref="AlbumRepositoryViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="albumRepository">アルバムリポジトリ。</param>
	/// <param name="mediaContentLibrary">このタブのメディアコンテンツライブラリ（スマートアルバムに保存する検索条件の取得元）。</param>
	/// <param name="stringProvider">文字列リソースプロバイダー。</param>
	/// <param name="searchConditionManagerViewModel">検索条件マネージャ ViewModel。</param>
	public AlbumRepositoryViewModel(
		AlbumRepository albumRepository,
		MediaContentLibrary mediaContentLibrary,
		IStringProvider stringProvider,
		SearchConditionManagerViewModel? searchConditionManagerViewModel = null) : base(RepositoryType.Album, stringProvider.GetString("Repository_Tab_Album"), albumRepository) {
		this.AlbumRepository = albumRepository;
		this._mediaContentLibrary = mediaContentLibrary;
		this._searchConditionManagerViewModel = searchConditionManagerViewModel;
		this.RootAlbum = albumRepository.RootAlbum.ObserveOnCurrentSynchronizationContext().ToBindableReactiveProperty(null!).AddTo(this.CompositeDisposable);
		this.IsEmpty = albumRepository.RootAlbum
			.Select(root => root is { ChildAlbums.Count: 0 })
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(albumRepository.RootAlbum.Value is { ChildAlbums.Count: 0 })
			.AddTo(this.CompositeDisposable);
		this.SetRepositoryConditionCommand
			.SubscribeAwait(async (_, _) => {
				if (this.SelectedAlbum.Value is not { } album) {
					return;
				}
				if (album.IsSmart) {
					// スマートアルバムは、保存した検索条件でこのタブの検索条件を置き換える
					await albumRepository.OpenSmartAlbumAsync(album.AlbumPath);
					return;
				}
				albumRepository.SetRepositoryCandidate(album, this.IncludeSubAlbums.Value);
			}, AwaitOperation.Drop)
			.AddTo(this.CompositeDisposable);
		this.IncludeSubAlbums
			.Skip(1)
			.Subscribe(includeSub => {
				// 「サブアルバムを含む」の切り替えは通常のアルバムだけに反映する（スマートアルバムを開き直すと編集中の条件が消えるため）
				if (this.SelectedAlbum.Value is not { IsSmart: false } album) {
					return;
				}
				if (this._searchConditionManagerViewModel is { } scm) {
					var hasMatchingCondition = scm.HasCondition(c =>
						c is AlbumSearchCondition a
						&& string.Equals(a.AlbumPath, album.AlbumPath, StringComparison.Ordinal)
						&& a.IncludeSubAlbums != includeSub);
					if (!hasMatchingCondition && scm.HasMultipleRows) {
						return;
					}
					albumRepository.UpdateIncludeSubAlbums(album, includeSub, fallbackToFirstRowIfSingleRow: !scm.HasMultipleRows);
					return;
				}
				albumRepository.UpdateIncludeSubAlbums(album, includeSub, fallbackToFirstRowIfSingleRow: true);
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
	/// 指定したアルバムを、指定された適用先（省略時は 1 行目）の検索条件として設定します。
	/// </summary>
	/// <param name="album">対象アルバム。</param>
	/// <param name="target">適用先ターゲット。</param>
	public void ApplyAlbumCondition(AlbumObject album, SearchConditionRowTarget? target = null) {
		this.AlbumRepository.SetRepositoryCandidate(album, this.IncludeSubAlbums.Value, target);
	}

	/// <summary>
	/// アルバムリポジトリモデルを取得します。
	/// </summary>
	public AlbumRepository AlbumRepository {
		get;
	}

	/// <summary>
	/// ルートアルバムオブジェクトを取得します。
	/// </summary>
	public BindableReactiveProperty<AlbumObject> RootAlbum {
		get;
	}

	/// <summary>
	/// アルバムが1件も存在しないかどうかを取得します。
	/// </summary>
	public BindableReactiveProperty<bool> IsEmpty {
		get;
	}

	/// <summary>
	/// 選択中のアルバムを取得または設定します。
	/// </summary>
	public BindableReactiveProperty<AlbumObject?> SelectedAlbum {
		get;
	} = new();

	/// <summary>
	/// 選択中のアルバムを検索条件に設定するコマンドを取得します。
	/// </summary>
	public ReactiveCommand SetRepositoryConditionCommand {
		get;
	} = new();

	/// <summary>
	/// サブアルバムを検索条件に含めるかどうかを取得または設定します。
	/// </summary>
	public BindableReactiveProperty<bool> IncludeSubAlbums {
		get;
	} = new(true);

	/// <summary>
	/// 指定されたパスのアルバムを作成します。
	/// </summary>
	/// <param name="path">作成するアルバムのパス。</param>
	public Task CreateAlbumAsync(string path) {
		return this.AlbumRepository.GetOrCreateAsync(path);
	}

	/// <summary>
	/// 指定されたアルバムへドラッグされたメディアアイテムをドロップできるかどうかを判定します。
	/// </summary>
	/// <param name="album">判定対象のアルバム。</param>
	/// <returns>通常のアルバムであれば <c>true</c>、スマートアルバムまたは <c>null</c> の場合は <c>false</c>。</returns>
	public static bool CanDropMediaItems(AlbumObject? album) {
		return album is { IsSmart: false };
	}

	/// <summary>
	/// ドラッグホバー時に、指定されたアルバムを自動で展開すべきかどうかを判定します。
	/// </summary>
	/// <param name="album">判定対象のアルバム。</param>
	/// <returns>子アルバムを持ち、かつ現在折りたたまれている場合は <c>true</c>。</returns>
	public static bool ShouldAutoExpandOnDrag(AlbumObject? album) {
		return album is { ChildAlbums.Count: > 0, IsExpanded: false };
	}

	/// <summary>
	/// メディアアイテムをアルバムに追加します。追加済みのアイテムは飛ばします。
	/// スマートアルバムや空の ID 一覧の場合は何もしません。
	/// </summary>
	/// <param name="album">追加先のアルバム。</param>
	/// <param name="mediaItemIds">追加するメディアアイテムの ID。</param>
	/// <returns>非同期タスク。</returns>
	public Task AddItemsAsync(AlbumObject album, IReadOnlyList<long> mediaItemIds) {
		if (!CanDropMediaItems(album) || mediaItemIds.Count == 0) {
			return Task.CompletedTask;
		}
		return this.AlbumRepository.AddItemsAsync(album.AlbumPath, mediaItemIds);
	}

	/// <summary>
	/// このタブの今の検索条件を、指定したパスのスマートアルバムとして保存します。
	/// </summary>
	/// <param name="path">スマートアルバムのパス。</param>
	/// <returns>保存処理の結果。</returns>
	public async Task<SmartAlbumSaveResult> SaveCurrentSearchAsSmartAlbumAsync(string path) {
		if (this._searchConditionManagerViewModel is { } scm) {
			return await scm.SaveCurrentSearchAsSmartAlbumAsync(path);
		}
		var snapshot = SearchConditionRows.CreateSaveableSnapshot(this._mediaContentLibrary.SearchConditions);
		if (snapshot.Count == 0) {
			return SmartAlbumSaveResult.NoConditions;
		}
		var created = await this.AlbumRepository.CreateSmartAlbumAsync(path, snapshot);
		return created ? SmartAlbumSaveResult.Created : SmartAlbumSaveResult.DuplicatePath;
	}

	/// <summary>
	/// スマートアルバムの検索条件を、このタブの今の検索条件で置き換えます。
	/// </summary>
	/// <param name="album">対象のスマートアルバム。</param>
	/// <returns>置き換えた場合は <c>true</c>。</returns>
	public Task<bool> UpdateSmartAlbumConditionsAsync(AlbumObject album) {
		var snapshot = SearchConditionRows.CreateSaveableSnapshot(this._mediaContentLibrary.SearchConditions);
		if (snapshot.Count == 0) {
			return Task.FromResult(false);
		}
		return this.AlbumRepository.UpdateSmartAlbumConditionsAsync(album.AlbumPath, snapshot);
	}

	/// <summary>
	/// このタブに、スマートアルバムとして保存できる検索条件（OR 区切りおよび未確定スタブ以外）があるかどうかを取得します。
	/// </summary>
	public bool HasSearchConditionsToSave {
		get {
			return SearchConditionRows.HasSaveableConditions(this._mediaContentLibrary.SearchConditions);
		}
	}

	/// <summary>
	/// 指定された単アルバムを削除します。子アルバムを持つ場合は削除しません。
	/// </summary>
	/// <param name="album">削除するアルバムオブジェクト。</param>
	public async Task DeleteAlbumAsync(AlbumObject album) {
		if (!album.CanDelete) {
			return;
		}
		var deleted = await this.AlbumRepository.DeleteAlbumAsync(album.AlbumPath);
		if (deleted && ReferenceEquals(this.SelectedAlbum.Value, album)) {
			this.SelectedAlbum.Value = null;
		}
	}

	/// <summary>
	/// 指定されたアルバムを新しいパスにリネームします。
	/// </summary>
	/// <param name="album">リネーム対象のアルバムオブジェクト。</param>
	/// <param name="newPath">変更後のアルバムパス。</param>
	/// <returns>リネーム処理の結果。</returns>
	public async Task<AlbumRenameResult> RenameAlbumAsync(AlbumObject album, string newPath) {
		var result = await this.AlbumRepository.RenameAlbumAsync(album.AlbumPath, newPath);
		if (result == AlbumRenameResult.Success && ReferenceEquals(this.SelectedAlbum.Value, album)) {
			this.SelectedAlbum.Value = null;
		}
		return result;
	}
}