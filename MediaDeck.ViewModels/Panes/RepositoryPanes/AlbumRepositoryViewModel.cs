using MediaDeck.Common.Extensions;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;

namespace MediaDeck.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// アルバムリポジトリペインの ViewModel。
/// </summary>
[Inject(InjectServiceLifetime.Scoped)]
public class AlbumRepositoryViewModel : RepositoryViewModelBase {
	/// <summary>
	/// <see cref="AlbumRepositoryViewModel"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="albumRepository">アルバムリポジトリ。</param>
	public AlbumRepositoryViewModel(AlbumRepository albumRepository) : base(RepositoryType.Album, "Album", albumRepository) {
		this.AlbumRepository = albumRepository;
		this.RootAlbum = albumRepository.RootAlbum.ObserveOnCurrentSynchronizationContext().ToBindableReactiveProperty(null!).AddTo(this.CompositeDisposable);
		this.IsEmpty = albumRepository.RootAlbum
			.Select(root => root is { ChildAlbums.Count: 0 })
			.ObserveOnCurrentSynchronizationContext()
			.ToBindableReactiveProperty(albumRepository.RootAlbum.Value is { ChildAlbums.Count: 0 })
			.AddTo(this.CompositeDisposable);
		this.SetRepositoryConditionCommand.Merge(this.IncludeSubAlbums.ToUnit())
			.Subscribe(_ => {
				if (this.SelectedAlbum.Value is not { } album) {
					return;
				}
				albumRepository.SetRepositoryCandidate(album, this.IncludeSubAlbums.Value);
			}).AddTo(this.CompositeDisposable);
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
	/// メディアアイテムをアルバムに追加します。追加済みのアイテムは飛ばします。
	/// </summary>
	/// <param name="album">追加先のアルバム。</param>
	/// <param name="mediaItemIds">追加するメディアアイテムの ID。</param>
	/// <returns>非同期タスク。</returns>
	public Task AddItemsAsync(AlbumObject album, IReadOnlyList<long> mediaItemIds) {
		return this.AlbumRepository.AddItemsAsync(album.AlbumPath, mediaItemIds);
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