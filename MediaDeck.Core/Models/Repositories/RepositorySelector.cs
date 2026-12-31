namespace MediaDeck.Core.Models.Repositories;

[Inject(InjectServiceLifetime.Scoped)]
public class RepositorySelector {
	/// <summary>
	/// <see cref="RepositorySelector"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="folderRepository">フォルダリポジトリ。</param>
	/// <param name="albumRepository">アルバムリポジトリ。</param>
	/// <param name="tagRepository">タグリポジトリ。</param>
	/// <param name="addressRepository">場所（住所）リポジトリ。</param>
	/// <param name="viewHistoryRepository">閲覧履歴のリポジトリ。</param>
	public RepositorySelector(
		FolderRepository folderRepository,
		AlbumRepository albumRepository,
		TagRepository tagRepository,
		AddressRepository addressRepository,
		ViewHistoryRepository viewHistoryRepository) {
		this.Repositories = [
			folderRepository,
			albumRepository,
			tagRepository,
			addressRepository,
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