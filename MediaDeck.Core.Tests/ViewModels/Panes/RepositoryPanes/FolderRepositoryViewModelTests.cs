using MediaDeck.Composition.Database;
using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.Filter;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using Microsoft.EntityFrameworkCore;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// <see cref="FolderRepositoryViewModel"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class FolderRepositoryViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	/// <summary>
	/// <see cref="FolderRepositoryViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public FolderRepositoryViewModelTests() {
		this._previousSyncContext = SynchronizationContext.Current;
		this._syncContext = new InlineSynchronizationContext();
		SynchronizationContext.SetSynchronizationContext(this._syncContext);
	}

	/// <summary>
	/// テスト終了時に同期コンテキストを元の状態へ復元します。
	/// </summary>
	public void Dispose() {
		SynchronizationContext.SetSynchronizationContext(this._previousSyncContext);
	}

	/// <summary>
	/// <see cref="FolderRepositoryViewModel.CanOpenInExplorer(FolderObject?)"/> が
	/// 有効パスとドライブ文字のみのパスで <c>true</c>、<c>null</c>・空パス・区切り文字のみのパスで <c>false</c> を返すことを検証します。
	/// </summary>
	[Fact]
	public void CanOpenInExplorer_ReturnsExpectedValue() {
		var validPath = Path.Combine(Path.GetTempPath(), $"MediaDeck_Folder_{Guid.NewGuid():N}");

		FolderRepositoryViewModel.CanOpenInExplorer(CreateFolder(validPath)).ShouldBeTrue();
		FolderRepositoryViewModel.CanOpenInExplorer(CreateFolder("C:")).ShouldBeTrue();

		FolderRepositoryViewModel.CanOpenInExplorer(null).ShouldBeFalse();
		FolderRepositoryViewModel.CanOpenInExplorer(CreateFolder(string.Empty)).ShouldBeFalse();
		FolderRepositoryViewModel.CanOpenInExplorer(CreateFolder("\\")).ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="FolderRepositoryViewModel.OpenInExplorer(FolderObject?)"/> が
	/// <c>null</c> および存在しないパスのフォルダに対して例外を投げずに <c>false</c> を返すことを検証します。
	/// </summary>
	[Fact]
	public void OpenInExplorer_WhenFolderIsNullOrMissing_ReturnsFalseWithoutThrowing() {
		using var disposables = new CompositeDisposable();
		var vm = CreateViewModel(disposables);
		var nonExistentPath = Path.Combine(Path.GetTempPath(), $"MediaDeck_NonExistent_{Guid.NewGuid():N}");

		vm.OpenInExplorer(null).ShouldBeFalse();
		vm.OpenInExplorer(CreateFolder(nonExistentPath)).ShouldBeFalse();
	}

	private static FolderObject CreateFolder(string path) {
		return new FolderObject(null, path, []);
	}

	private static FolderRepositoryViewModel CreateViewModel(CompositeDisposable disposables) {
		var dbFactory = new Mock<IDbContextFactory<MediaDeckDbContext>>();
		var dispatcher = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcher.SetupGet(x => x.UpdateRequest).Returns(new Subject<Action<ObservableList<ISearchCondition>>>().AddTo(disposables));
		dispatcher.SetupGet(x => x.FilterChanged).Returns(new Subject<Unit>().AddTo(disposables));
		var uiDispatcher = new Mock<IUiDispatcher>();
		var tabState = new TabStateModel(new Mock<IServiceProvider>().Object, new SearchStateModel(), new ViewerStateModel());
		var folderRepository = new FolderRepository(dbFactory.Object, dispatcher.Object, tabState, uiDispatcher.Object).AddTo(disposables);
		var folderManagerConfig = new FolderManagerConfigModel();
		var folderGroupContentsSelector = new FolderGroupContentsSelector(tabState, dispatcher.Object).AddTo(disposables);
		return new FolderRepositoryViewModel(folderRepository, folderManagerConfig, folderGroupContentsSelector, new StubStringProvider()).AddTo(disposables);
	}

	/// <summary>
	/// テスト内で UI スレッド同期を即時実行するための同期コンテキスト。
	/// </summary>
	private sealed class InlineSynchronizationContext : SynchronizationContext {
		/// <inheritdoc />
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		/// <inheritdoc />
		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}