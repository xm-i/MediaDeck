using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Services;
using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.Core.Stores.State;
using Microsoft.EntityFrameworkCore;
using Moq;

namespace MediaDeck.Core.Tests.Models.Files;

/// <summary>
/// <see cref="SearchConditionManager"/> のテストで使う、アルバムと最近使った条件の取得元。
/// </summary>
internal sealed class SearchSuggestionTestSources : IDisposable {
	/// <summary>
	/// <see cref="SearchSuggestionTestSources"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	/// <param name="dbFactory">テスト用データベースファクトリ</param>
	/// <param name="tagsManager">タグマネージャー</param>
	/// <param name="tabState">タブ状態モデル</param>
	/// <param name="uiDispatcher">UI スレッドディスパッチャー（省略時は何もしない）</param>
	public SearchSuggestionTestSources(
		IDbContextFactory<MediaDeckDbContext> dbFactory,
		ITagsManager tagsManager,
		TabStateModel tabState,
		IUiDispatcher? uiDispatcher = null) {
		this.AlbumRepository = new AlbumRepository(
			dbFactory,
			Mock.Of<ISearchConditionNotificationDispatcher>(),
			tabState,
			uiDispatcher ?? Mock.Of<IUiDispatcher>(),
			Mock.Of<IDatabaseWriteCoordinator>(),
			Mock.Of<IStateStore>(),
			Mock.Of<ISearchConditionSerializer>(),
			new AlbumRenameGate());
		this.AlbumRepository.RootAlbum.Value = new AlbumObject(null, string.Empty, []);
		this.RecentConditions = new RecentSearchConditionHistory(
			new AppStateModel(new DefaultTabStateModel(new SearchStateModel(), new ViewerStateModel())),
			tagsManager);
	}

	/// <summary>
	/// アルバムリポジトリ
	/// </summary>
	public AlbumRepository AlbumRepository {
		get;
	}

	/// <summary>
	/// 検索欄で最近使った条件の履歴
	/// </summary>
	public RecentSearchConditionHistory RecentConditions {
		get;
	}

	/// <inheritdoc />
	public void Dispose() {
		this.RecentConditions.Dispose();
		this.AlbumRepository.Dispose();
	}
}