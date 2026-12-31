using MediaDeck.Composition.Interfaces.Files;
using MediaDeck.Composition.Interfaces.Notifications;
using MediaDeck.Composition.Interfaces.Threading;
using MediaDeck.Composition.Stores.State.Model;
using MediaDeck.Core.Models.Files.SearchConditions;
using MediaDeck.Core.Models.Maps;
using MediaDeck.Core.Models.Repositories;
using MediaDeck.Core.Models.Repositories.Objects;
using MediaDeck.ViewModels.Panes.RepositoryPanes;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using ObservableCollections;
using R3;
using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels.Panes.RepositoryPanes;

/// <summary>
/// <see cref="AddressRepositoryViewModel"/> の単体テスト。
/// </summary>
[Collection(FileNotificationsCollection.Name)]
public sealed class AddressRepositoryViewModelTests : IDisposable {
	private readonly SqliteTestDbFactory _dbFactory = new();
	private readonly Subject<Action<ObservableList<ISearchCondition>>> _updateRequest = new();
	private readonly AddressRepository _repository;
	private readonly AddressRepositoryViewModel _viewModel;

	/// <summary>
	/// テスト用リポジトリと ViewModel を初期化します。
	/// </summary>
	public AddressRepositoryViewModelTests() {
		var dispatcherMock = new Mock<ISearchConditionNotificationDispatcher>();
		dispatcherMock.Setup(x => x.UpdateRequest).Returns(this._updateRequest);
		var services = new ServiceCollection();
		MediaDeck.Composition.DIRegistration.AddGeneratedServices(services);
		var tabState = services.BuildServiceProvider().GetRequiredService<TabStateModel>();
		var stringProvider = new StubStringProvider();
		var uiDispatcher = new Mock<IUiDispatcher>();
		uiDispatcher.Setup(x => x.RunAsync(It.IsAny<Action>())).Returns<Action>(a => {
			a();
			return Task.CompletedTask;
		});
		this._repository = new AddressRepository(this._dbFactory, dispatcherMock.Object, tabState, uiDispatcher.Object, stringProvider);
		this._viewModel = new AddressRepositoryViewModel(this._repository, stringProvider);
	}

	/// <inheritdoc />
	public void Dispose() {
		this._viewModel.Dispose();
		this._repository.Dispose();
		this._updateRequest.Dispose();
		this._dbFactory.Dispose();
	}

	/// <summary>
	/// 種別・アイコン・表示名と、空状態・未取得のみの判定を検証します。
	/// </summary>
	[Fact]
	public void Properties_ExposeAddressTypeIconAndEmptyOrUnacquiredStates() {
		this._viewModel.RepositoryType.ShouldBe(RepositoryType.Address);
		this._viewModel.IconGlyph.ShouldBe("\uE707");
		this._viewModel.Name.ShouldBe("Repository_Tab_Address");
		this._viewModel.IsEmpty.Value.ShouldBeTrue();
		this._viewModel.HasOnlyUnacquiredPositions.Value.ShouldBeFalse();

		var root = new AddressObject(null, "", new Address(), "", 1, [
			new AddressObject(null, AddressObject.UnacquiredNodePath, new Address { IsYet = true }, "Not acquired", 1, []),
		]);
		this._repository.RootAddress.Value = root;
		this._viewModel.IsEmpty.Value.ShouldBeFalse();
		this._viewModel.HasOnlyUnacquiredPositions.Value.ShouldBeTrue();

		var withNormal = new AddressObject(null, "", new Address(), "", 2, [
			new AddressObject(null, "country:JP", new Address { Type = "country", Name = "日本" }, "日本", 1, []),
			new AddressObject(null, AddressObject.UnacquiredNodePath, new Address { IsYet = true }, "Not acquired", 1, []),
		]);
		this._repository.RootAddress.Value = withNormal;
		this._viewModel.HasOnlyUnacquiredPositions.Value.ShouldBeFalse();
	}

	/// <summary>
	/// <see cref="AddressRepositoryViewModel.ApplyAddressCondition"/> で対象ノードの検索条件が発行されることを検証します。
	/// </summary>
	[Fact]
	public void ApplyAddressCondition_DispatchesAddressSearchCondition() {
		var node = new AddressObject(null, "country:日本", new Address { Type = "country", Name = "日本" }, "日本", 3, []);
		var conditions = new ObservableList<ISearchCondition>();
		using var sub = this._updateRequest.Subscribe(action => action(conditions));

		this._viewModel.ApplyAddressCondition(node);

		var applied = conditions.OfType<AddressSearchCondition>().ShouldHaveSingleItem();
		applied.Address.Name.ShouldBe("日本");
		applied.IncludeSubDirectories.ShouldBeTrue();
	}
}