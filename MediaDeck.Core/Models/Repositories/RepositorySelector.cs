namespace MediaDeck.Core.Models.Repositories;

[Inject(InjectServiceLifetime.Scoped)]
public class RepositorySelector {
	/// <summary>
	/// <see cref="RepositorySelector"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="folderRepository">フォルダリポジトリ。</param>
	/// <param name="albumRepository">アルバムリポジトリ。</param>
	/// <param name="tagRepository">タグリポジトリ。</param>
	/// <param name="viewHistoryRepository">閲覧履歴のリポジトリ。</param>
	public RepositorySelector(FolderRepository folderRepository, AlbumRepository albumRepository, TagRepository tagRepository, ViewHistoryRepository viewHistoryRepository) {
		this.Repositories = [
			folderRepository,
			albumRepository,
			tagRepository,
			viewHistoryRepository
		];
		this.SelectedRepository.Value = folderRepository;
	}

	public RepositoryBase[] Repositories {
		get;
	}

	public ReactiveProperty<RepositoryBase> SelectedRepository {
		get;
	} = new();
}