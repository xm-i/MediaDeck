using System.Runtime.CompilerServices;
using MediaDeck.Core.Models.Repositories;
using Shouldly;

namespace MediaDeck.Core.Tests.Models.Repositories;

/// <summary>
/// <see cref="RepositorySelector"/> のテストクラスです。
/// </summary>
public class RepositorySelectorTest {
	/// <summary>
	/// コンストラクタがプロパティを正しく初期化することを確認します。
	/// </summary>
	[Fact]
	public void Constructor_InitializesPropertiesCorrectly() {
		// Arrange
		// FolderRepositoryは依存関係が多くコンストラクタが重いため、RuntimeHelpersを使用して未初期化インスタンスを生成します。
		// RepositorySelectorはインスタンスを保持するだけなので、これで十分です。
		var dummyFolderRepository = RuntimeHelpers.GetUninitializedObject(typeof(FolderRepository)) as FolderRepository;
		var dummyAlbumRepository = RuntimeHelpers.GetUninitializedObject(typeof(AlbumRepository)) as AlbumRepository;
		var dummyTagRepository = RuntimeHelpers.GetUninitializedObject(typeof(TagRepository)) as TagRepository;
		var dummyAddressRepository = RuntimeHelpers.GetUninitializedObject(typeof(AddressRepository)) as AddressRepository;
		var dummyViewHistoryRepository = RuntimeHelpers.GetUninitializedObject(typeof(ViewHistoryRepository)) as ViewHistoryRepository;

		// Act
		var selector = new RepositorySelector(dummyFolderRepository!, dummyAlbumRepository!, dummyTagRepository!, dummyAddressRepository!, dummyViewHistoryRepository!);

		// Assert
		selector.Repositories.ShouldNotBeNull();
		selector.Repositories.Length.ShouldBe(5);
		selector.Repositories[0].ShouldBeSameAs(dummyFolderRepository);
		selector.Repositories[1].ShouldBeSameAs(dummyAlbumRepository);
		selector.Repositories[2].ShouldBeSameAs(dummyTagRepository);
		selector.Repositories[3].ShouldBeSameAs(dummyAddressRepository);
		selector.Repositories[4].ShouldBeSameAs(dummyViewHistoryRepository);

		selector.SelectedRepository.ShouldNotBeNull();
		selector.SelectedRepository.Value.ShouldBeSameAs(dummyFolderRepository);
	}
}