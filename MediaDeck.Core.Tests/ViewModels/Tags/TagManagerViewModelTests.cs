using MediaDeck.Composition.Interfaces.Tags;
using MediaDeck.ViewModels.Tags;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Tags;

/// <summary>
/// <see cref="TagManagerViewModel"/> の単体テスト。
/// </summary>
public sealed class TagManagerViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	/// <summary>
	/// <see cref="TagManagerViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public TagManagerViewModelTests() {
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
	/// <see cref="TagManagerViewModel.SelectTagCategory(int?)"/> が通常カテゴリ・未分類カテゴリを選択し、
	/// 存在しない ID では現在の選択を変更しないことを検証します。
	/// </summary>
	[Fact]
	public void SelectTagCategory_ById_SelectsMatchingCategoryAndIgnoresUnknownId() {
		using var disposables = new CompositeDisposable();
		var noCategory = CreateCategoryMock(null, "未分類", disposables).Object;
		var peopleCategory = CreateCategoryMock(1, "People", disposables).Object;
		var animalsCategory = CreateCategoryMock(2, "Animals", disposables).Object;
		var categories = new ObservableList<ITagCategoryModel> {
			noCategory,
			peopleCategory,
			animalsCategory,
		};

		var tagsManager = new Mock<ITagsManager>();
		tagsManager.SetupGet(x => x.TagCategories).Returns(categories);
		tagsManager.SetupGet(x => x.NoCategory).Returns(noCategory);
		tagsManager.SetupGet(x => x.TagHierarchyChanged).Returns(new Subject<Unit>().AddTo(disposables));
		tagsManager.SetupGet(x => x.TagChanged).Returns(new Subject<ITagModel>().AddTo(disposables));

		var tagModelFactory = new Mock<ITagModelFactory>().Object;
		var vm = new TagManagerViewModel(tagsManager.Object, tagModelFactory, new StubStringProvider()).AddTo(disposables);

		vm.SelectTagCategory(2);
		vm.SelectedTagCategory.Value.ShouldNotBeNull();
		vm.SelectedTagCategory.Value.TagCategoryId.ShouldBe(2);

		vm.SelectTagCategory((int?)null);
		vm.SelectedTagCategory.Value.ShouldNotBeNull();
		vm.SelectedTagCategory.Value.TagCategoryId.ShouldBeNull();

		vm.SelectTagCategory(1);
		vm.SelectedTagCategory.Value.ShouldNotBeNull();
		vm.SelectedTagCategory.Value.TagCategoryId.ShouldBe(1);

		vm.SelectTagCategory(999);
		vm.SelectedTagCategory.Value.ShouldNotBeNull();
		vm.SelectedTagCategory.Value.TagCategoryId.ShouldBe(1);
	}

	private static Mock<ITagCategoryModel> CreateCategoryMock(int? id, string name, CompositeDisposable disposables) {
		var mock = new Mock<ITagCategoryModel>();
		mock.SetupGet(x => x.TagCategoryId).Returns(id);
		mock.SetupGet(x => x.TagCategoryName).Returns(name);
		mock.SetupGet(x => x.Detail).Returns(string.Empty);
		mock.SetupGet(x => x.Tags).Returns(new ObservableList<ITagModel>());
		mock.SetupGet(x => x.Changed).Returns(new Subject<Unit>().AddTo(disposables));
		return mock;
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