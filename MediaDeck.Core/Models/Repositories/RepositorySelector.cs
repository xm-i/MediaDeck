namespace MediaDeck.Core.Models.Repositories;

[Inject(InjectServiceLifetime.Scoped)]
public class RepositorySelector {
	public RepositorySelector(FolderRepository folderRepository, AlbumRepository albumRepository, TagRepository tagRepository) {
		this.Repositories = [
			folderRepository,
			albumRepository,
			tagRepository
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