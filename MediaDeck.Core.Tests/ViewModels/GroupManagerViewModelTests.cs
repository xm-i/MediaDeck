using System.Windows.Input;
using MediaDeck.Composition.Interfaces;
using MediaDeck.Composition.Stores.Config.Model;
using MediaDeck.Composition.Stores.State.Model.Objects;
using MediaDeck.Core.Models.Files.Group;
using MediaDeck.Core.Stores.Config;
using MediaDeck.ViewModels.Group;

using Microsoft.Extensions.DependencyInjection;

using Moq;

using R3;

using Shouldly;

namespace MediaDeck.Core.Tests.ViewModels;

/// <summary>
/// <see cref="GroupManagerViewModel"/> の単体テスト。
/// </summary>
public sealed class GroupManagerViewModelTests : IDisposable {
	private readonly SynchronizationContext? _previousSyncContext;
	private readonly InlineSynchronizationContext _syncContext;

	/// <summary>
	/// <see cref="GroupManagerViewModelTests"/> クラスの新しいインスタンスを初期化します。
	/// </summary>
	public GroupManagerViewModelTests() {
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
	/// 初期表示順、上下移動コマンド、直接移動、および境界状態を検証します。
	/// </summary>
	[Fact]
	public void MoveItems_UpdatesOrderNumbersAndBoundaryStates() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();
		var items = (IList<GroupItemOrderViewModel>)vm.GroupItems;

		items.Select(x => x.Key).ShouldBe(SearchDefinitionsConfigModel.DefaultGroupKeyOrder);
		items[0].OrderNumber.Value.ShouldBe(1);
		items[0].CanMoveUp.Value.ShouldBeFalse();
		items[0].CanMoveDown.Value.ShouldBeTrue();
		items[^1].OrderNumber.Value.ShouldBe(items.Count);
		items[^1].CanMoveUp.Value.ShouldBeTrue();
		items[^1].CanMoveDown.Value.ShouldBeFalse();

		((ICommand)items[0].MoveUpCommand).CanExecute(null).ShouldBeFalse();
		((ICommand)items[^1].MoveDownCommand).CanExecute(null).ShouldBeFalse();

		// 2番目の項目を上へ移動 -> 先頭になる
		var secondItem = items[1];
		var firstItem = items[0];
		((ICommand)secondItem.MoveUpCommand).Execute(null);

		items[0].ShouldBeSameAs(secondItem);
		items[1].ShouldBeSameAs(firstItem);
		secondItem.OrderNumber.Value.ShouldBe(1);
		secondItem.CanMoveUp.Value.ShouldBeFalse();
		secondItem.CanMoveDown.Value.ShouldBeTrue();
		firstItem.OrderNumber.Value.ShouldBe(2);
		firstItem.CanMoveUp.Value.ShouldBeTrue();

		// 先頭を下へ移動 -> 元の順に戻る
		((ICommand)secondItem.MoveDownCommand).Execute(null);
		items[0].ShouldBeSameAs(firstItem);
		items[1].ShouldBeSameAs(secondItem);

		// 直接 MoveItem で末尾を先頭へ移動
		var lastItem = items[^1];
		vm.MoveItem(items.Count - 1, 0);
		items[0].ShouldBeSameAs(lastItem);
		lastItem.OrderNumber.Value.ShouldBe(1);
		lastItem.CanMoveUp.Value.ShouldBeFalse();
		items[^1].CanMoveDown.Value.ShouldBeFalse();
		env.SearchDefinitions.GroupKeyOrder[0].ShouldBe(lastItem.Key);
	}

	/// <summary>
	/// 初期順リセット、適用、および保存コマンドの動作を検証します。
	/// </summary>
	[Fact]
	public void ResetOrderApplyAndSave_WorkCorrectly() {
		using var env = new TestEnvironment();
		using var vm = env.CreateViewModel();

		vm.MoveItem(0, 4);
		env.SearchDefinitions.GroupKeyOrder.ShouldNotBe(SearchDefinitionsConfigModel.DefaultGroupKeyOrder);

		// 初期順に戻す
		((ICommand)vm.ResetOrderCommand).Execute(null);
		vm.GroupItems.Select(x => x.Key).ShouldBe(SearchDefinitionsConfigModel.DefaultGroupKeyOrder);
		env.SearchDefinitions.GroupKeyOrder.ShouldBe(SearchDefinitionsConfigModel.DefaultGroupKeyOrder);

		// Apply は保存を呼び出すがウィンドウを閉じない
		var closeCount = 0;
		using var closeSub = vm.RequestClose.Subscribe(_ => closeCount++);

		((ICommand)vm.ApplyCommand).Execute(null);
		env.ConfigStoreMock.Verify(x => x.Save(), Times.Once);
		closeCount.ShouldBe(0);

		// Save は保存を呼び出してウィンドウを閉じる
		((ICommand)vm.SaveCommand).Execute(null);
		env.ConfigStoreMock.Verify(x => x.Save(), Times.Exactly(2));
		closeCount.ShouldBe(1);
	}

	private sealed class TestEnvironment : IDisposable {
		private readonly ServiceProvider _serviceProvider;

		public TestEnvironment() {
			var services = new ServiceCollection();
			services.AddTransient<FilterObject>();
			services.AddTransient<SortObject>(sp => new SortObject(sp));
			services.AddTransient<SortItemObject>();
			services.AddSingleton<IStringProvider, StubStringProvider>();

			this._serviceProvider = services.BuildServiceProvider();
			this.StringProvider = this._serviceProvider.GetRequiredService<IStringProvider>();
			this.SearchDefinitions = new SearchDefinitionsConfigModel(this._serviceProvider, this.StringProvider);
			this.ConfigStoreMock = new Mock<IConfigStore>();
			this.GroupManager = new GroupManager(this.ConfigStoreMock.Object, this.SearchDefinitions);
		}

		public SearchDefinitionsConfigModel SearchDefinitions {
			get;
		}

		public Mock<IConfigStore> ConfigStoreMock {
			get;
		}

		public GroupManager GroupManager {
			get;
		}

		public IStringProvider StringProvider {
			get;
		}

		public GroupManagerViewModel CreateViewModel() {
			return new GroupManagerViewModel(this.GroupManager, this.StringProvider);
		}

		public void Dispose() {
			this.GroupManager.Dispose();
			this._serviceProvider.Dispose();
		}
	}

	private sealed class InlineSynchronizationContext : SynchronizationContext {
		public override void Post(SendOrPostCallback d, object? state) {
			d(state);
		}

		public override void Send(SendOrPostCallback d, object? state) {
			d(state);
		}
	}
}